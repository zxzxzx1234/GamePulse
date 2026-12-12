using Azure.Messaging.ServiceBus;
using GamePulse.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace GamePulse.Web.Pages;

public class AdminModel : PageModel
{
    private readonly AppDb db;
    private readonly SteamClient steam;
    private readonly GamesConfig gamesCfg;
    private readonly ServiceBusClient sb;
    private readonly ILogger<AdminModel> log;

    public AdminModel(AppDb db, SteamClient steam, GamesConfig gamesCfg, ServiceBusClient sb, ILogger<AdminModel> log)
    {
        this.db = db;
        this.steam = steam;
        this.gamesCfg = gamesCfg;
        this.sb = sb;
        this.log = log;
    }

    public List<Row> Rows { get; set; } = new();
    public DateTime? LastIngest { get; set; }
    public int BlobCount { get; set; }
    public int PointCount { get; set; }
    public DateTime? LatestPoint => Rows.Max(r => r.LastTs);
    public double? AgeMinutes => LatestPoint == null ? null : (DateTime.UtcNow - LatestPoint.Value).TotalMinutes;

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
        BlobCount = await db.IngestedBlobs.CountAsync();
        LastIngest = await db.IngestedBlobs.MaxAsync(b => (DateTime?)b.IngestedAt);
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
        Msg = $"Added {name}." + await SaveConfig();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleAsync(int id)
    {
        var g = await db.Games.FindAsync(id);
        if (g == null) return NotFound();
        g.Active = !g.Active;
        await db.SaveChangesAsync();
        Msg = $"{g.Name} is now {(g.Active ? "active" : "paused")}." + await SaveConfig();
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostCollectAsync(bool discover)
    {
        try
        {
            await using var sender = sb.CreateSender("collect-requests");
            var body = discover ? "{\"source\":\"admin\",\"discover\":true}" : "{\"source\":\"admin\"}";
            await sender.SendMessageAsync(new ServiceBusMessage(body) { ContentType = "application/json" });
            Msg = discover
                ? "Discovery queued. New top games and their prices show up here in a few minutes."
                : "Collection queued. New prices show up here in about a minute.";
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Could not send to collect-requests");
            Msg = "Could not queue the collection, Service Bus is not reachable.";
        }
        return RedirectToPage();
    }

    private async Task<string> SaveConfig()
    {
        try
        {
            await gamesCfg.Save(db);
            return "";
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Could not write games.json");
            return " Warning: games.json in Blob Storage could not be updated.";
        }
    }
}
