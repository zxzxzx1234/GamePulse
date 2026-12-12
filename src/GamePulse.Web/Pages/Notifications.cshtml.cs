using GamePulse.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;

namespace GamePulse.Web.Pages;

public class NotificationsModel : PageModel
{
    private readonly AppDb db;

    public NotificationsModel(AppDb db) => this.db = db;

    public List<Notification> Items { get; set; } = new();

    [TempData]
    public string? Msg { get; set; }

    public async Task OnGetAsync()
    {
        var uid = User.GetObjectId();
        Items = await db.Notifications.Where(n => n.UserId == uid).Include(n => n.Game)
            .OrderBy(n => n.Read).ThenByDescending(n => n.CreatedAt).Take(100).ToListAsync();
    }

    public async Task<IActionResult> OnPostReadAsync(int id)
    {
        var uid = User.GetObjectId();
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == uid);
        if (n == null) return NotFound();
        n.Read = true;
        await db.SaveChangesAsync();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostReadAllAsync()
    {
        var uid = User.GetObjectId();
        var n = await db.Notifications.Where(x => x.UserId == uid && !x.Read).ExecuteUpdateAsync(s => s.SetProperty(x => x.Read, true));
        Msg = n > 0 ? $"{n} notifications marked as read." : null;
        return RedirectToPage();
    }
}
