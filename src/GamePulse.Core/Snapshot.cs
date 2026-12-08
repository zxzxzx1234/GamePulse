using System.Globalization;
using System.Text.Json;

namespace GamePulse.Core;

public record SnapshotItem(int AppId, decimal? Price, decimal? BasePrice, int Discount, string? Currency, int? Players);

public record Snapshot(DateTime Ts, List<SnapshotItem> Items)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string BlobName(DateTime ts) =>
        "snapshots/" + ts.ToString("yyyy'/'MM'/'dd'/'HHmm", CultureInfo.InvariantCulture) + ".json";
}
