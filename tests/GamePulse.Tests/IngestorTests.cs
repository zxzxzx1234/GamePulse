using Azure.Storage.Blobs;
using GamePulse.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GamePulse.Tests;

public class IngestorTests
{
    private static readonly DateTime ts = new(2026, 12, 8, 21, 0, 0, DateTimeKind.Utc);

    private static Ingestor NewIngestor(AppDb db) =>
        new(db, new BlobServiceClient(new Uri("http://127.0.0.1:10000/devstoreaccount1")), NullLogger<Ingestor>.Instance);

    private static Snapshot Snap() => new(ts, new List<SnapshotItem>
    {
        new(730, 0, 0, 0, null, 800000),
        new(1091500, 17.99m, 59.99m, 70, "EUR", 60000)
    });

    [Fact]
    public async Task SameBlobTwiceKeepsRowCount()
    {
        using var t = new TestDb();
        t.AddGame(730, "Counter-Strike 2");
        t.AddGame(1091500, "Cyberpunk 2077");
        var ing = NewIngestor(t.Db);

        var first = await ing.Ingest("snapshots/2026/12/08/2100.json", Snap());
        var second = await ing.Ingest("snapshots/2026/12/08/2100.json", Snap());

        Assert.Equal(2, first);
        Assert.Equal(0, second);
        Assert.Equal(2, await t.Db.PricePoints.CountAsync());
        Assert.Equal(1, await t.Db.IngestedBlobs.CountAsync());
    }

    [Fact]
    public async Task UnknownGameIsSkipped()
    {
        using var t = new TestDb();
        t.AddGame(730, "Counter-Strike 2");

        var rows = await NewIngestor(t.Db).Ingest("snapshots/2026/12/08/2100.json", Snap());

        Assert.Equal(1, rows);
        var blob = await t.Db.IngestedBlobs.SingleAsync();
        Assert.Equal(1, blob.Rows);
        Assert.Equal(ts, blob.SnapshotTs);
    }

    [Fact]
    public async Task ExistingPointAtSameTsIsNotDuplicated()
    {
        using var t = new TestDb();
        var g = t.AddGame(730, "Counter-Strike 2");
        t.AddGame(1091500, "Cyberpunk 2077");
        t.Db.PricePoints.Add(new PricePoint { GameId = g.Id, Ts = ts, Price = 0, BasePrice = 0 });
        await t.Db.SaveChangesAsync();

        var rows = await NewIngestor(t.Db).Ingest("snapshots/2026/12/08/2100.json", Snap());

        Assert.Equal(1, rows);
        Assert.Equal(2, await t.Db.PricePoints.CountAsync());
    }
}
