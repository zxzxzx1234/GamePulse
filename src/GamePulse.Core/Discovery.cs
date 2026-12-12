using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GamePulse.Core;

public class Discovery
{
    private readonly GamesConfig games;
    private readonly SteamClient steam;
    private readonly ILogger<Discovery> log;
    private readonly int top;

    public Discovery(GamesConfig games, SteamClient steam, IConfiguration cfg, ILogger<Discovery> log)
    {
        this.games = games;
        this.steam = steam;
        this.log = log;
        top = int.TryParse(cfg["Discovery:Top"], out var t) && t > 0 ? t : 50;
    }

    public static List<int> Candidates(IEnumerable<GameEntry> list, IEnumerable<int> ranked, int top)
    {
        var known = list.Select(g => g.AppId).ToHashSet();
        return ranked.Take(top).Where(id => !known.Contains(id)).ToList();
    }

    public async Task<int> Run(CancellationToken ct = default)
    {
        var list = await games.Read(ct) ?? GamesConfig.Defaults.ToList();
        var ranked = await steam.GetTopPlayed(ct);
        var added = 0;
        foreach (var id in Candidates(list, ranked, top))
        {
            try
            {
                var app = await steam.GetApp(id, ct);
                await Task.Delay(300, ct);
                if (app == null || app.Type != "game" || app.Name.Length == 0)
                {
                    log.LogInformation("AppId {AppId} skipped, not a game", id);
                    continue;
                }
                list.Add(new GameEntry(id, app.Name.Length > 200 ? app.Name[..200] : app.Name, true));
                added++;
            }
            catch (HttpRequestException ex)
            {
                log.LogWarning(ex, "Steam request failed for {AppId}", id);
            }
        }
        if (added > 0) await games.Write(list, ct);
        log.LogInformation("Discovery added {Count} games from the Steam top {Top}", added, top);
        return added;
    }
}
