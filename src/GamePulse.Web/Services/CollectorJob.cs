using GamePulse.Core;
using Microsoft.EntityFrameworkCore;

namespace GamePulse.Web.Services;

public class CollectorJob : BackgroundService
{
    private readonly IServiceScopeFactory scopes;
    private readonly ILogger<CollectorJob> log;
    private readonly SemaphoreSlim gate = new(1, 1);

    public DateTime? LastRun { get; private set; }

    public CollectorJob(IServiceScopeFactory scopes, ILogger<CollectorJob> log)
    {
        this.scopes = scopes;
        this.log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try { await Collect(ct); }
            catch (Exception ex) when (!ct.IsCancellationRequested) { log.LogError(ex, "Collection failed"); }
        } while (await timer.WaitForNextTickAsync(ct));
    }

    public async Task<int> Collect(CancellationToken ct = default)
    {
        if (!await gate.WaitAsync(0, ct)) return 0;
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDb>();
            var steam = scope.ServiceProvider.GetRequiredService<SteamClient>();
            var ts = DateTime.UtcNow;
            ts = new DateTime(ts.Year, ts.Month, ts.Day, ts.Hour, ts.Minute, 0, DateTimeKind.Utc);
            var done = await db.PricePoints.Where(p => p.Ts == ts).Select(p => p.GameId).ToListAsync(ct);
            var games = await db.Games.Where(g => g.Active && !done.Contains(g.Id)).ToListAsync(ct);
            var n = 0;
            foreach (var g in games)
            {
                try
                {
                    var price = await steam.GetPrice(g.AppId, ct);
                    await Task.Delay(300, ct);
                    var players = await steam.GetPlayers(g.AppId, ct);
                    await Task.Delay(300, ct);
                    db.PricePoints.Add(new PricePoint
                    {
                        GameId = g.Id,
                        Ts = ts,
                        Price = price?.Price,
                        BasePrice = price?.BasePrice,
                        Discount = price?.Discount ?? 0,
                        Currency = price?.Currency,
                        Players = players
                    });
                    n++;
                }
                catch (HttpRequestException ex)
                {
                    log.LogWarning(ex, "Steam request failed for {AppId}", g.AppId);
                }
            }
            await db.SaveChangesAsync(ct);
            var fired = await scope.ServiceProvider.GetRequiredService<AlertChecker>().Run(ct);
            LastRun = DateTime.UtcNow;
            log.LogInformation("Collected {Count} games, {Fired} alerts fired", n, fired);
            return n;
        }
        finally
        {
            gate.Release();
        }
    }
}
