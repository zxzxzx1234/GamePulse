using GamePulse.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace GamePulse.Web.Services;

public class AlertChecker
{
    private readonly AppDb db;

    public AlertChecker(AppDb db) => this.db = db;

    public async Task<int> Run(CancellationToken ct = default)
    {
        var alerts = await db.Alerts.Include(a => a.Game).Where(a => a.Active && a.FiredAt == null).ToListAsync(ct);
        var fired = 0;
        foreach (var a in alerts)
        {
            var last = await db.PricePoints.Where(p => p.GameId == a.GameId && p.Price != null)
                .OrderByDescending(p => p.Ts).FirstOrDefaultAsync(ct);
            if (last == null || last.Price > a.Target) continue;
            a.Active = false;
            a.FiredAt = DateTime.UtcNow;
            db.Notifications.Add(new Notification
            {
                UserId = a.UserId,
                GameId = a.GameId,
                Message = $"{a.Game!.Name} is now {last.Price:0.00} {last.Currency}, at or below your target of {a.Target:0.00}."
            });
            fired++;
        }
        await db.SaveChangesAsync(ct);
        return fired;
    }
}
