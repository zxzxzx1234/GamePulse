using System.Text.Json;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GamePulse.Core;

public class Ingestor
{
    private readonly AppDb db;
    private readonly BlobContainerClient raw;
    private readonly ILogger<Ingestor> log;

    public Ingestor(AppDb db, BlobServiceClient blobs, ILogger<Ingestor> log)
    {
        this.db = db;
        raw = blobs.GetBlobContainerClient("raw");
        this.log = log;
    }

    public async Task<int> Run(CancellationToken ct = default)
    {
        var done = (await db.IngestedBlobs.Select(b => b.BlobName).ToListAsync(ct)).ToHashSet();
        var names = new List<string>();
        await foreach (var b in raw.GetBlobsAsync(BlobTraits.None, BlobStates.None, "snapshots/", ct))
            if (!done.Contains(b.Name)) names.Add(b.Name);

        var total = 0;
        foreach (var name in names.Order())
        {
            try
            {
                var res = await raw.GetBlobClient(name).DownloadContentAsync(ct);
                var snap = JsonSerializer.Deserialize<Snapshot>(res.Value.Content.ToString(), Snapshot.Json);
                if (snap == null) continue;
                total += await Ingest(name, snap, ct);
            }
            catch (Exception ex) when (ex is JsonException or DbUpdateException)
            {
                log.LogError(ex, "Could not ingest {Blob}", name);
            }
        }
        log.LogInformation("Ingested {Blobs} blobs, {Rows} rows", names.Count, total);
        return total;
    }

    public async Task<int> Ingest(string name, Snapshot snap, CancellationToken ct = default)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            if (await db.IngestedBlobs.AnyAsync(b => b.BlobName == name, ct)) return 0;

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var games = await db.Games.ToDictionaryAsync(g => g.AppId, g => g.Id, ct);
            var existing = (await db.PricePoints.Where(p => p.Ts == snap.Ts).Select(p => p.GameId).ToListAsync(ct)).ToHashSet();
            var rows = 0;
            foreach (var it in snap.Items)
            {
                if (!games.TryGetValue(it.AppId, out var gameId))
                {
                    log.LogWarning("AppId {AppId} in {Blob} is not in Games, skipped", it.AppId, name);
                    continue;
                }
                if (!existing.Add(gameId)) continue;
                db.PricePoints.Add(new PricePoint
                {
                    GameId = gameId,
                    Ts = snap.Ts,
                    Price = it.Price,
                    BasePrice = it.BasePrice,
                    Discount = it.Discount,
                    Currency = it.Currency,
                    Players = it.Players
                });
                rows++;
            }
            db.IngestedBlobs.Add(new IngestedBlob { BlobName = name, SnapshotTs = snap.Ts, Rows = rows });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return rows;
        });
    }
}
