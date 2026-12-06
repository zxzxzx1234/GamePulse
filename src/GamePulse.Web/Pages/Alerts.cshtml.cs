using GamePulse.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;

namespace GamePulse.Web.Pages;

public class AlertsModel : PageModel
{
    private readonly AppDb db;

    public AlertsModel(AppDb db) => this.db = db;

    public List<Alert> Items { get; set; } = new();

    public async Task OnGetAsync()
    {
        var uid = User.GetObjectId();
        Items = await db.Alerts.Where(a => a.UserId == uid).Include(a => a.Game)
            .OrderByDescending(a => a.Active).ThenByDescending(a => a.CreatedAt).ToListAsync();
    }

    public async Task<IActionResult> OnPostToggleAsync(int id)
    {
        var a = await Find(id);
        if (a == null) return NotFound();
        a.Active = !a.Active;
        if (a.Active) a.FiredAt = null;
        await db.SaveChangesAsync();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var a = await Find(id);
        if (a == null) return NotFound();
        db.Alerts.Remove(a);
        await db.SaveChangesAsync();
        return RedirectToPage();
    }

    private Task<Alert?> Find(int id)
    {
        var uid = User.GetObjectId();
        return db.Alerts.FirstOrDefaultAsync(a => a.Id == id && a.UserId == uid);
    }
}
