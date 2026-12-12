using Azure.Identity;
using Azure.Messaging.ServiceBus;
using GamePulse.Core;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = FunctionsApplication.CreateBuilder(args);
var cfg = builder.Configuration;

builder.Logging.AddFilter("Azure", LogLevel.Warning);
builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);

builder.Services.AddDbContext<AppDb>(o => o.UseSqlServer(cfg.GetConnectionString("Db"), sql => sql.EnableRetryOnFailure()));
builder.Services.AddSingleton(GamesConfig.CreateBlobClient(cfg));
builder.Services.AddSingleton<GamesConfig>();
builder.Services.AddSingleton(new ServiceBusClient(cfg["ServiceBus:fullyQualifiedNamespace"], new DefaultAzureCredential()));
builder.Services.AddScoped<Ingestor>();
builder.Services.AddScoped<AlertChecker>();

builder.Build().Run();
