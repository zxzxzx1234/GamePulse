using GamePulse.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;

namespace GamePulse.Web.Pages;

public class AlertsModel : PageModel
{
    private readonly AppDb db;

    public AlertsModel(AppDb db) => this.db = db;

    public List<Row> Items { get; set; } = new();

    [TempData]
    public string? Msg { get; set; }

    public record Row(Alert Alert, PricePoint? Last)
    {
        public decimal? Gap => Last?.Price - Alert.Target;
    }

    public async Task OnGetAsync()
    {
        var uid = User.GetObjectId();
        Items = await db.Alerts.Where(a => a.UserId == uid).Include(a => a.Game)
            .OrderByDescending(a => a.Active).ThenByDescending(a => a.CreatedAt)
            .Select(a => new Row(a, a.Game!.Points.OrderByDescending(p => p.Ts).FirstOrDefault()))
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostToggleAsync(int id)
    {
        var a = await Find(id);
        if (a == null) return NotFound();
        a.Active = !a.Active;
        if (a.Active) a.FiredAt = null;
        await db.SaveChangesAsync();
        Msg = a.Active ? $"Alert for {a.Game?.Name} is watching again." : $"Alert for {a.Game?.Name} paused.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var a = await Find(id);
        if (a == null) return NotFound();
        db.Alerts.Remove(a);
        await db.SaveChangesAsync();
        Msg = $"Alert for {a.Game?.Name} deleted.";
        return RedirectToPage();
    }

    private Task<Alert?> Find(int id)
    {
        var uid = User.GetObjectId();
        return db.Alerts.Include(a => a.Game).FirstOrDefaultAsync(a => a.Id == id && a.UserId == uid);
    }
}
