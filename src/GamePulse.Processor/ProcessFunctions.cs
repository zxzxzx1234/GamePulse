using Azure.Messaging.ServiceBus;
using GamePulse.Core;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace GamePulse.Processor;

public class ProcessFunctions
{
    private readonly AppDb db;
    private readonly GamesConfig gamesCfg;
    private readonly Ingestor ingestor;
    private readonly AlertChecker alerts;
    private readonly ServiceBusSender sender;
    private readonly ILogger<ProcessFunctions> log;

    public ProcessFunctions(AppDb db, GamesConfig gamesCfg, Ingestor ingestor, AlertChecker alerts, ServiceBusClient sb, ILogger<ProcessFunctions> log)
    {
        this.db = db;
        this.gamesCfg = gamesCfg;
        this.ingestor = ingestor;
        this.alerts = alerts;
        sender = sb.CreateSender("alert-checks");
        this.log = log;
    }

    [Function("IngestFn")]
    public async Task IngestFn([ServiceBusTrigger("snapshots", Connection = "ServiceBus")] string msg, CancellationToken ct)
    {
        var imported = await gamesCfg.ImportIfEmpty(db, ct);
        if (imported > 0) log.LogInformation("Imported {Count} games from games.json", imported);
        var rows = await ingestor.Run(ct);
        if (rows > 0) await sender.SendMessageAsync(new ServiceBusMessage("{}") { ContentType = "application/json" }, ct);
    }

    [Function("AlertsFn")]
    public async Task AlertsFn([ServiceBusTrigger("alert-checks", Connection = "ServiceBus")] string msg, CancellationToken ct)
    {
        var fired = await alerts.Run(ct);
        log.LogInformation("{Fired} alerts fired", fired);
    }
}
