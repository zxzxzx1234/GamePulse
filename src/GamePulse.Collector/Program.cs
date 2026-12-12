using Azure.Identity;
using Azure.Messaging.ServiceBus;
using GamePulse.Collector;
using GamePulse.Core;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = FunctionsApplication.CreateBuilder(args);
var cfg = builder.Configuration;

builder.Logging.AddFilter("Azure", LogLevel.Warning);
builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);

builder.Services.AddHttpClient<SteamClient>(c => c.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddSingleton(GamesConfig.CreateBlobClient(cfg));
builder.Services.AddSingleton<GamesConfig>();
builder.Services.AddSingleton(new ServiceBusClient(cfg["ServiceBus:fullyQualifiedNamespace"], new DefaultAzureCredential()));
builder.Services.AddScoped<Collector>();
builder.Services.AddScoped<Discovery>();

builder.Build().Run();
