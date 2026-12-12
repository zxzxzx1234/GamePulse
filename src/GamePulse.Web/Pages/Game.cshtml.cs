using GamePulse.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;

namespace GamePulse.Web.Pages;

public class GameModel : PageModel
{
    private readonly AppDb db;

    public GameModel(AppDb db) => this.db = db;

    public Game Game { get; set; } = null!;
    public List<PricePoint> Points { get; set; } = new();
    public PricePoint? Last { get; set; }
    public decimal? AllTimeLow { get; set; }
    public decimal? Low30 { get; set; }
    public int? PeakPlayers { get; set; }
    public bool BestPrice => Last?.Price > 0 && Last.Price <= AllTimeLow && (Last.Discount > 0 || Last.Price < Last.BasePrice);
    public bool InWishlist { get; set; }
    public List<Alert> MyAlerts { get; set; } = new();

    [TempData]
    public string? Msg { get; set; }

    [BindProperty]
    public decimal Target { get; set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var g = await db.Games.FindAsync(id);
        if (g == null) return NotFound();
        Game = g;
        Points = await db.PricePoints.Where(p => p.GameId == id).OrderBy(p => p.Ts).ToListAsync();
        Last = Points.LastOrDefault();
        AllTimeLow = Points.Where(p => p.Price != null).Min(p => p.Price);
        var since = DateTime.UtcNow.AddDays(-30);
        Low30 = Points.Where(p => p.Price != null && p.Ts >= since).Min(p => p.Price);
        PeakPlayers = Points.Max(p => p.Players);
        if (User.Identity?.IsAuthenticated == true)
        {
            var uid = User.GetObjectId();
            InWishlist = await db.WishItems.AnyAsync(w => w.UserId == uid && w.GameId == id);
            MyAlerts = await db.Alerts.Where(a => a.UserId == uid && a.GameId == id).OrderByDescending(a => a.CreatedAt).ToListAsync();
        }
        return Page();
    }

    public async Task<IActionResult> OnPostWishAsync(int id)
    {
        if (User.Identity?.IsAuthenticated != true) return Challenge();
        var g = await db.Games.FindAsync(id);
        if (g == null) return NotFound();
        var uid = User.GetObjectId()!;
        var w = await db.WishItems.FirstOrDefaultAsync(x => x.UserId == uid && x.GameId == id);
        if (w == null)
        {
            db.WishItems.Add(new WishItem { UserId = uid, GameId = id });
            Msg = $"{g.Name} added to your wishlist.";
        }
        else
        {
            db.WishItems.Remove(w);
            Msg = $"{g.Name} removed from your wishlist.";
        }
        await db.SaveChangesAsync();
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostAlertAsync(int id)
    {
        if (User.Identity?.IsAuthenticated != true) return Challenge();
        var g = await db.Games.FindAsync(id);
        if (g == null) return NotFound();
        var target = Math.Round(Target, 2);
        if (target < 0.01m || target > 99999.99m)
        {
            Msg = "Enter a target price between 0.01 and 99999.99.";
            return RedirectToPage(new { id });
        }
        db.Alerts.Add(new Alert { UserId = User.GetObjectId()!, GameId = id, Target = target });
        await db.SaveChangesAsync();
        Msg = $"Alert set: we will notify you when {g.Name} drops to {target:0.00} or less.";
        return RedirectToPage(new { id });
    }
}
