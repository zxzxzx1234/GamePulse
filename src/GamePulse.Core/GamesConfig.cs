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

    public async Task<int> Sync(AppDb db, CancellationToken ct = default)
    {
        var games = await Read(ct);
        if (games == null)
        {
            if (await db.Games.AnyAsync(ct)) return 0;
            games = Defaults.ToList();
            await Write(games, ct);
        }
        return await Merge(db, games, ct);
    }

    public static async Task<int> Merge(AppDb db, IEnumerable<GameEntry> games, CancellationToken ct = default)
    {
        var known = await db.Games.ToDictionaryAsync(g => g.AppId, ct);
        var n = 0;
        foreach (var e in games.DistinctBy(g => g.AppId))
        {
            if (known.TryGetValue(e.AppId, out var g))
            {
                if (g.Active == e.Active) continue;
                g.Active = e.Active;
            }
            else
            {
                db.Games.Add(new Game { AppId = e.AppId, Name = e.Name, Active = e.Active });
            }
            n++;
        }
        if (n > 0) await db.SaveChangesAsync(ct);
        return n;
    }

    public async Task Save(AppDb db, CancellationToken ct = default)
    {
        var mine = await db.Games.Select(g => new GameEntry(g.AppId, g.Name, g.Active)).ToListAsync(ct);
        await Write(Union(mine, await Read(ct) ?? new()), ct);
    }

    public static List<GameEntry> Union(IEnumerable<GameEntry> mine, IEnumerable<GameEntry> cur)
    {
        var res = mine.DistinctBy(g => g.AppId).ToList();
        var ids = res.Select(g => g.AppId).ToHashSet();
        res.AddRange(cur.Where(g => ids.Add(g.AppId)));
        return res;
    }
}
