using System.Text.Json;
using Azure.Messaging.ServiceBus;
using Azure.Storage.Blobs;
using GamePulse.Core;
using Microsoft.Extensions.Logging;

namespace GamePulse.Collector;

public class Collector
{
    private readonly GamesConfig games;
    private readonly SteamClient steam;
    private readonly BlobContainerClient raw;
    private readonly ServiceBusSender sender;
    private readonly ILogger<Collector> log;

    public Collector(GamesConfig games, SteamClient steam, BlobServiceClient blobs, ServiceBusClient sb, ILogger<Collector> log)
    {
        this.games = games;
        this.steam = steam;
        raw = blobs.GetBlobContainerClient("raw");
        sender = sb.CreateSender("snapshots");
        this.log = log;
    }

    public async Task Run(CancellationToken ct)
    {
        var list = await games.Read(ct);
        if (list == null)
        {
            log.LogWarning("config/games.json not found, nothing to collect");
            return;
        }

        var now = DateTime.UtcNow;
        var ts = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Utc);
        var items = new List<SnapshotItem>();
        foreach (var g in list.Where(g => g.Active))
        {
            try
            {
                var price = await steam.GetPrice(g.AppId, ct);
                await Task.Delay(300, ct);
                var players = await steam.GetPlayers(g.AppId, ct);
                await Task.Delay(300, ct);
                items.Add(new SnapshotItem(g.AppId, price?.Price, price?.BasePrice, price?.Discount ?? 0, price?.Currency, players));
            }
            catch (HttpRequestException ex)
            {
                log.LogWarning(ex, "Steam request failed for {AppId}", g.AppId);
            }
        }

        if (items.Count == 0)
        {
            log.LogWarning("No games collected, snapshot skipped");
            return;
        }

        var name = Snapshot.BlobName(ts);
        var data = BinaryData.FromString(JsonSerializer.Serialize(new Snapshot(ts, items), Snapshot.Json));
        await raw.GetBlobClient(name).UploadAsync(data, overwrite: true, ct);
        await sender.SendMessageAsync(new ServiceBusMessage(JsonSerializer.Serialize(new { blobName = name }))
        {
            ContentType = "application/json"
        }, ct);
        log.LogInformation("Snapshot {Blob} written with {Count} games", name, items.Count);
    }
}
