using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Reeve.Adapters.Protocol.Session.Client;
using VirtualDevices.App.Endpoints;
using VirtualDevices.App.Middleware;
using VirtualDevices.App.Models;
using VirtualDevices.App.Services;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(builder.Configuration["Urls"] ?? "http://localhost:5179");
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = VirtualDeviceLimits.MaxRequestBodyBytes);

builder.Services.AddSingleton<VirtualDeviceStore>();
builder.Services.AddSingleton<VirtualDeviceEventBus>();

var dataPath = builder.Configuration["VIRTUAL_DEVICES_DATA_PATH"];
builder.Services.AddSingleton(sp => new VirtualDeviceFilePersistence(
    dataPath, sp.GetRequiredService<ILogger<VirtualDeviceFilePersistence>>()));
if (!string.IsNullOrWhiteSpace(dataPath))
{
    builder.Services.AddHostedService<VirtualDevicePersistenceService>();
}

var heartbeatSeconds = int.TryParse(builder.Configuration["VIRTUAL_DEVICES_HEARTBEAT_SECONDS"], out var parsedHeartbeat)
    ? parsedHeartbeat
    : 60;
if (heartbeatSeconds > 0)
{
    builder.Services.AddHostedService(sp => new VirtualDeviceHeartbeatService(
        sp.GetRequiredService<VirtualDeviceStore>(),
        sp.GetRequiredService<VirtualDeviceEventBus>(),
        TimeSpan.FromSeconds(heartbeatSeconds),
        sp.GetRequiredService<ILogger<VirtualDeviceHeartbeatService>>()));
}
if (!string.IsNullOrWhiteSpace(builder.Configuration[WorkloadSessionOptions.EnvVars.GatewayUrl]))
{
    builder.Services.AddHostedService<VirtualDeviceSessionWorker>();
}

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.TypeInfoResolver = VirtualJsonContext.Default);

var allowedOrigins = CrossSiteRequestGuard.ReadAllowedOrigins(builder.Configuration);
builder.Services.AddAllowedOriginsCors(allowedOrigins);

var app = builder.Build();

app.UseVirtualDeviceSecurityHeaders();
app.UseCrossSiteRequestGuard(allowedOrigins);
app.UseVirtualDeviceApiKey();
app.UseVirtualDeviceTooLargeResponse();
app.MapVirtualDeviceEndpoints();

var store = app.Services.GetRequiredService<VirtualDeviceStore>();
app.Services.GetRequiredService<VirtualDeviceFilePersistence>().LoadInto(store);

if (IsTruthy(builder.Configuration["VIRTUAL_DEVICES_SEED_ON_START"]))
{
    store.Import(VirtualDeviceSeeds.Create(), replaceExisting: false);
}

await app.RunAsync();

static bool IsTruthy(string? value) =>
    bool.TryParse(value, out var parsed) ? parsed : value is "1";

public partial class Program
{
    protected Program()
    {
    }
}
