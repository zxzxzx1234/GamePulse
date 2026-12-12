using GamePulse.Core;
using Microsoft.EntityFrameworkCore;

namespace GamePulse.Tests;

public class DiscoveryTests
{
    [Fact]
    public void TopListSortedByRank()
    {
        var json = """{"response":{"rollup_date":1,"ranks":[{"rank":2,"appid":570},{"rank":1,"appid":730},{"rank":3,"appid":578080}]}}""";
        Assert.Equal(new[] { 730, 570, 578080 }, SteamClient.ParseTop(json));
    }

    [Fact]
    public void TopListEmptyOnBadShape()
    {
        Assert.Empty(SteamClient.ParseTop("""{"response":{}}"""));
    }

    [Fact]
    public void AppTypeParsed()
    {
        var json = """{"431960":{"success":true,"data":{"type":"application","name":"Wallpaper Engine"}}}""";
        var a = SteamClient.ParseApp(json, 431960);
        Assert.NotNull(a);
        Assert.Equal("Wallpaper Engine", a.Name);
        Assert.Equal("application", a.Type);
        Assert.Null(SteamClient.ParseApp("""{"1":{"success":false}}""", 1));
    }

    [Fact]
    public void CandidatesSkipKnownAndRespectTop()
    {
        var list = new List<GameEntry> { new(730, "Counter-Strike 2", true), new(578080, "PUBG", false) };
        var res = Discovery.Candidates(list, new[] { 730, 570, 578080, 1172470, 252490 }, 4);
        Assert.Equal(new[] { 570, 1172470 }, res);
    }

    [Fact]
    public async Task MergeAddsNewGamesAndKeepsHistory()
    {
        using var t = new TestDb();
        var cs = t.AddGame(730, "Counter-Strike 2");
        var apex = t.AddGame(1172470, "Apex Legends");
        t.Db.PricePoints.Add(new PricePoint { GameId = apex.Id, Ts = DateTime.UtcNow, Price = 0, Players = 100 });
        t.Db.SaveChanges();

        var n = await GamesConfig.Merge(t.Db, new[]
        {
            new GameEntry(730, "Counter-Strike 2", false),
            new GameEntry(570, "Dota 2", true),
            new GameEntry(570, "Dota 2", true)
        });

        Assert.Equal(2, n);
        var games = await t.Db.Games.OrderBy(g => g.AppId).ToListAsync();
        Assert.Equal(new[] { 570, 730, 1172470 }, games.Select(g => g.AppId));
        Assert.False(games.Single(g => g.AppId == 730).Active);
        Assert.True(games.Single(g => g.AppId == 1172470).Active);
        Assert.Equal(1, await t.Db.PricePoints.CountAsync());
    }

    [Fact]
    public void SaveKeepsDiscoveredGames()
    {
        var mine = new[] { new GameEntry(730, "Counter-Strike 2", false), new GameEntry(1172470, "Apex Legends", true) };
        var cur = new[] { new GameEntry(730, "Counter-Strike 2", true), new GameEntry(578080, "PUBG", true) };
        var res = GamesConfig.Union(mine, cur);
        Assert.Equal(new[] { 730, 1172470, 578080 }, res.Select(g => g.AppId));
        Assert.False(res[0].Active);
    }

    [Fact]
    public async Task MergeNoChangesReturnsZero()
    {
        using var t = new TestDb();
        t.AddGame(730, "Counter-Strike 2");
        Assert.Equal(0, await GamesConfig.Merge(t.Db, new[] { new GameEntry(730, "Counter-Strike 2", true) }));
    }
}
