using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace GamePulse.Core;

public record SteamPrice(decimal Price, decimal BasePrice, int Discount, string? Currency);

public class SteamClient
{
    private readonly HttpClient http;
    private readonly string cc;

    public SteamClient(HttpClient http, IConfiguration cfg)
    {
        this.http = http;
        cc = cfg["Steam:Country"] ?? "de";
    }

    public async Task<SteamPrice?> GetPrice(int appId, CancellationToken ct = default)
    {
        var json = await http.GetStringAsync($"https://store.steampowered.com/api/appdetails?appids={appId}&cc={cc}&filters=price_overview", ct);
        return ParsePrice(json, appId);
    }

    public async Task<string?> GetName(int appId, CancellationToken ct = default)
    {
        var json = await http.GetStringAsync($"https://store.steampowered.com/api/appdetails?appids={appId}&cc={cc}&filters=basic", ct);
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty(appId.ToString(), out var app)) return null;
        if (!app.GetProperty("success").GetBoolean()) return null;
        return app.GetProperty("data").TryGetProperty("name", out var n) ? n.GetString() : null;
    }

    public async Task<int?> GetPlayers(int appId, CancellationToken ct = default)
    {
        var res = await http.GetAsync($"https://api.steampowered.com/ISteamUserStats/GetNumberOfCurrentPlayers/v1/?appid={appId}", ct);
        if (!res.IsSuccessStatusCode) return null;
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
        var r = doc.RootElement.GetProperty("response");
        if (r.TryGetProperty("result", out var ok) && ok.GetInt32() != 1) return null;
        return r.TryGetProperty("player_count", out var pc) ? pc.GetInt32() : null;
    }

    public static SteamPrice? ParsePrice(string json, int appId)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty(appId.ToString(), out var app)) return null;
        if (!app.GetProperty("success").GetBoolean()) return null;
        var data = app.GetProperty("data");
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("price_overview", out var po))
            return new SteamPrice(0, 0, 0, null);
        return new SteamPrice(
            po.GetProperty("final").GetInt32() / 100m,
            po.GetProperty("initial").GetInt32() / 100m,
            po.GetProperty("discount_percent").GetInt32(),
            po.GetProperty("currency").GetString());
    }
}
