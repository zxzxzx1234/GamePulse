using System.Text.Json;
using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace GamePulse.Core;

public record GameEntry(int AppId, string Name, bool Active);

public class GamesConfig
{
    private static readonly JsonSerializerOptions json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static readonly GameEntry[] Defaults =
    {
        new(730, "Counter-Strike 2", true),
        new(570, "Dota 2", true),
        new(1091500, "Cyberpunk 2077", true),
        new(1245620, "ELDEN RING", true),
        new(1086940, "Baldur's Gate 3", true),
        new(1174180, "Red Dead Redemption 2", true),
        new(413150, "Stardew Valley", true),
        new(105600, "Terraria", true),
        new(553850, "HELLDIVERS 2", true),
        new(1145350, "Hades II", true),
    };

    private readonly BlobContainerClient container;

    public GamesConfig(BlobServiceClient svc) => container = svc.GetBlobContainerClient("config");

    public static BlobServiceClient CreateBlobClient(IConfiguration cfg)
    {
        var uri = cfg["Storage:BlobUri"];
        if (!string.IsNullOrEmpty(uri)) return new BlobServiceClient(new Uri(uri), new DefaultAzureCredential());
        return new BlobServiceClient(cfg["Storage:Connection"] ?? "UseDevelopmentStorage=true");
    }

    public async Task<List<GameEntry>?> Read(CancellationToken ct = default)
    {
        try
        {
            var res = await container.GetBlobClient("games.json").DownloadContentAsync(ct);
            return JsonSerializer.Deserialize<List<GameEntry>>(res.Value.Content.ToString(), json);
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }

    public async Task Write(IEnumerable<GameEntry> games, CancellationToken ct = default)
    {
        var data = BinaryData.FromString(JsonSerializer.Serialize(games.OrderBy(g => g.AppId), json));
        var blob = container.GetBlobClient("games.json");
        try
        {
            await blob.UploadAsync(data, overwrite: true, ct);
        }
        catch (RequestFailedException ex) when (ex.ErrorCode == "ContainerNotFound")
        {
            await container.CreateIfNotExistsAsync(cancellationToken: ct);
            await blob.UploadAsync(data, overwrite: true, ct);
        }
    }

    public async Task<int> ImportIfEmpty(AppDb db, CancellationToken ct = default)
    {
        if (await db.Games.AnyAsync(ct)) return 0;
        var games = await Read(ct);
        if (games == null)
        {
            games = Defaults.ToList();
            await Write(games, ct);
        }
        foreach (var g in games.DistinctBy(g => g.AppId))
            db.Games.Add(new Game { AppId = g.AppId, Name = g.Name, Active = g.Active });
        await db.SaveChangesAsync(ct);
        return games.Count;
    }

    public async Task Save(AppDb db, CancellationToken ct = default)
    {
        var games = await db.Games.Select(g => new GameEntry(g.AppId, g.Name, g.Active)).ToListAsync(ct);
        await Write(games, ct);
    }
}
