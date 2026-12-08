using Microsoft.Azure.Functions.Worker;

namespace GamePulse.Collector;

public class CollectFunctions
{
    private readonly Collector collector;

    public CollectFunctions(Collector collector) => this.collector = collector;

    [Function("CollectFn")]
    public async Task CollectFn([TimerTrigger("0 0 * * * *")] TimerInfo timer, CancellationToken ct)
    {
        await collector.Run(ct);
    }

    [Function("CollectNow")]
    public async Task CollectNow([ServiceBusTrigger("collect-requests", Connection = "ServiceBus")] string msg, CancellationToken ct)
    {
        await collector.Run(ct);
    }
}
