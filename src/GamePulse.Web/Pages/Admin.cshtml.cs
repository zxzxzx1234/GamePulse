using GamePulse.Web.Data;
using GamePulse.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace GamePulse.Web.Pages;

public class AdminModel : PageModel
{
    private readonly AppDb db;
    private readonly SteamClient steam;
    private readonly CollectorJob collector;

    public AdminModel(AppDb db, SteamClient steam, CollectorJob collector)
    {
        this.db = db;
        this.steam = steam;
        this.collector = collector;
    }

    public List<Row> Rows { get; set; } = new();
    public DateTime? LastRun => collector.LastRun;
    public int PointCount { get; set; }

    [TempData]
    public string? Msg { get; set; }

    [BindProperty]
    public int NewAppId { get; set; }

    public record Row(Game Game, DateTime? LastTs, int Points);

    public async Task OnGetAsync()
    {
        Rows = await db.Games.OrderBy(g => g.Name)
            .Select(g => new Row(g, g.Points.Max(p => (DateTime?)p.Ts), g.Points.Count()))
            .ToListAsync();
        PointCount = await db.PricePoints.CountAsync();
    }

    public async Task<IActionResult> OnPostAddAsync()
    {
        if (NewAppId <= 0) { Msg = "Invalid AppId."; return RedirectToPage(); }
        if (await db.Games.AnyAsync(g => g.AppId == NewAppId)) { Msg = $"AppId {NewAppId} is already tracked."; return RedirectToPage(); }
        string? name;
        try { name = await steam.GetName(NewAppId); }
        catch (HttpRequestException) { Msg = "Steam is not reachable right now."; return RedirectToPage(); }
        if (name == null) { Msg = $"AppId {NewAppId} was not found on Steam."; return RedirectToPage(); }
        db.Games.Add(new Game { AppId = NewAppId, Name = name });
        await db.SaveChangesAsync();
        Msg = $"Added {name}.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleAsync(int id)
    {
        var g = await db.Games.FindAsync(id);
        if (g == null) return NotFound();
        g.Active = !g.Active;
        await db.SaveChangesAsync();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostCollectAsync()
    {
        var n = await collector.Collect(HttpContext.RequestAborted);
        Msg = n > 0 ? $"Collected {n} games." : "A collection is already running or nothing was collected.";
        return RedirectToPage();
    }
}
