using System.Text.Json;
using GamePulse.Core;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace GamePulse.Collector;

public class CollectFunctions
{
    private readonly Collector collector;
    private readonly Discovery discovery;
    private readonly ILogger<CollectFunctions> log;

    public CollectFunctions(Collector collector, Discovery discovery, ILogger<CollectFunctions> log)
    {
        this.collector = collector;
        this.discovery = discovery;
        this.log = log;
    }

    [Function("CollectFn")]
    public async Task CollectFn([TimerTrigger("0 0 * * * *")] TimerInfo timer, CancellationToken ct)
    {
        await collector.Run(ct);
    }

    [Function("DiscoverFn")]
    public async Task DiscoverFn([TimerTrigger("0 30 3 * * *")] TimerInfo timer, CancellationToken ct)
    {
        await discovery.Run(ct);
    }

    [Function("CollectNow")]
    public async Task CollectNow([ServiceBusTrigger("collect-requests", Connection = "ServiceBus")] string msg, CancellationToken ct)
    {
        if (WantsDiscovery(msg))
        {
            try
            {
                await discovery.Run(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Discovery failed, collecting the current list");
            }
        }
        await collector.Run(ct);
    }

    public static bool WantsDiscovery(string msg)
    {
        try
        {
            using var doc = JsonDocument.Parse(msg);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("discover", out var d)
                && d.ValueKind == JsonValueKind.True;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
