using GamePulse.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;

namespace GamePulse.Web.Pages;

public class WishlistModel : PageModel
{
    private readonly AppDb db;

    public WishlistModel(AppDb db) => this.db = db;

    public List<Row> Rows { get; set; } = new();

    public record Row(WishItem Item, PricePoint? Last);

    public async Task OnGetAsync()
    {
        var uid = User.GetObjectId();
        Rows = await db.WishItems.Where(w => w.UserId == uid).Include(w => w.Game).OrderBy(w => w.Game!.Name)
            .Select(w => new Row(w, w.Game!.Points.OrderByDescending(p => p.Ts).FirstOrDefault()))
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostRemoveAsync(int id)
    {
        var uid = User.GetObjectId();
        var w = await db.WishItems.FirstOrDefaultAsync(x => x.Id == id && x.UserId == uid);
        if (w == null) return NotFound();
        db.WishItems.Remove(w);
        await db.SaveChangesAsync();
        return RedirectToPage();
    }
}
