using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Reeve.Adapters.Protocol;
using Reeve.Adapters.Protocol.Session;
using Reeve.Adapters.Protocol.Session.Client;
using VirtualDevices.App.Models;

namespace VirtualDevices.App.Services;

public sealed class VirtualDeviceSessionWorker : BackgroundService, IWorkloadSessionOwner, IWorkloadSessionObserver
{
    private const string AdapterType = "virtual-devices";
    private const string Vendor = "VirtualDevices";
    private static readonly string[] HealthCapabilities = ["virtual-devices"];
    private static readonly TimeSpan HealthInterval = TimeSpan.FromSeconds(30);

    private readonly VirtualDeviceStore _store;
    private readonly VirtualDeviceEventBus _bus;
    private readonly IConfiguration _configuration;
    private readonly ILogger<VirtualDeviceSessionWorker> _logger;

    private readonly string _instanceId;
    private readonly string _appVersion;

    public VirtualDeviceSessionWorker(
        VirtualDeviceStore store,
        VirtualDeviceEventBus bus,
        IConfiguration configuration,
        ILogger<VirtualDeviceSessionWorker> logger)
    {
        _store = store;
        _bus = bus;
        _configuration = configuration;
        _logger = logger;

        _instanceId = ReadEnv(WorkloadSessionOptions.EnvVars.InstanceId)
            ?? Environment.MachineName.ToLowerInvariant();
        _appVersion = ReadEnv(WorkloadSessionOptions.EnvVars.AppVersion) ?? ProtocolConstants.Version;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var gatewayUrl = ReadEnv(WorkloadSessionOptions.EnvVars.GatewayUrl);
        if (string.IsNullOrWhiteSpace(gatewayUrl) || !Uri.TryCreate(gatewayUrl, UriKind.Absolute, out var gatewayUri))
        {
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "No {EnvVar} configured; virtual-devices session worker is dormant (HTTP+SSE only).",
                    WorkloadSessionOptions.EnvVars.GatewayUrl);
            }
            return;
        }

        var startupToken = ReadEnv(WorkloadSessionOptions.EnvVars.WorkloadToken) ?? string.Empty;

        string ReadWorkloadToken()
        {
            var live = Environment.GetEnvironmentVariable(WorkloadSessionOptions.EnvVars.WorkloadToken);
            return string.IsNullOrWhiteSpace(live) ? startupToken : live;
        }

        var options = new WorkloadSessionOptions
        {
            GatewayUrl = gatewayUri,
            WorkloadToken = startupToken,
            InstanceId = _instanceId,
            AppVersion = _appVersion,
            SpecHash = ReadEnv(WorkloadSessionOptions.EnvVars.SpecHash) ?? string.Empty,
            ApiSchema = ReadEnv(WorkloadSessionOptions.EnvVars.ApiSchema) ?? string.Empty,
            Protocol = new ProtocolRange(ProtocolConstants.Version, ProtocolConstants.Version)
        };

        var transportFactory = new ClientWebSocketTransportFactory(options.GatewayUrl, ReadWorkloadToken);
        await using var client = new WorkloadSessionClient(options, transportFactory, this, this);

        var reader = _bus.Subscribe();
        try
        {
            var session = client.RunAsync(stoppingToken);
            var translator = TranslateEventsAsync(client, reader, stoppingToken);
            var health = PublishHealthAsync(client, stoppingToken);
            await Task.WhenAll(session, translator, health);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Virtual-devices session worker faulted; the HTTP+SSE surface is unaffected.");
        }
        finally
        {
            _bus.Unsubscribe(reader);
        }
    }

    public ValueTask<SnapshotPayload> BuildSnapshotAsync(CancellationToken cancellationToken)
    {
        var devices = _store.GetAll();
        var discovered = new DiscoveredDeviceMessage[devices.Count];
        var states = new DeviceStateMessage[devices.Count];

        var i = 0;
        foreach (var device in devices)
        {
            discovered[i] = ToDiscovered(device);
            states[i] = ToState(device);
            i++;
        }

        return ValueTask.FromResult(new SnapshotPayload(discovered, states));
    }

    public async ValueTask<AdapterCommandResponse> HandleCommandAsync(AdapterCommand command, CancellationToken cancellationToken)
    {
        try
        {
            return command.CommandKind switch
            {
                "set" => await HandleSetAsync(command),
                "seed" => await HandleSeedAsync(command),
                _ => new AdapterCommandResponse(command.CorrelationId, false, ErrorCode: "unsupported_command",
                        ErrorMessage: $"Unknown command kind '{command.CommandKind}'")
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling command {Kind}", command.CommandKind);
            return new AdapterCommandResponse(command.CorrelationId, false, ErrorCode: "handler_error", ErrorMessage: ex.Message);
        }
    }

    private async ValueTask<AdapterCommandResponse> HandleSetAsync(AdapterCommand command)
    {
        if (!VirtualDeviceSessionContract.TryParseSetEnvelope(command.PayloadJson, out var sourceId, out var patch))
        {
            return new AdapterCommandResponse(command.CorrelationId, false, ErrorCode: "bad_payload",
                ErrorMessage: "set requires a {\"sourceId\":...,\"patch\":{...}} envelope");
        }

        var request = new VirtualDeviceCommandRequest("set", patch, "session");
        if (!_store.RecordCommand(sourceId, request, out var device))
        {
            return new AdapterCommandResponse(command.CorrelationId, false, ErrorCode: "unknown_device",
                ErrorMessage: $"No virtual device '{sourceId}'");
        }

        await _bus.PublishAsync(VirtualDeviceEvent.StateChanged(device), CancellationToken.None);
        return new AdapterCommandResponse(command.CorrelationId, true);
    }

    private async ValueTask<AdapterCommandResponse> HandleSeedAsync(AdapterCommand command)
    {
        foreach (var device in _store.Import(VirtualDeviceSeeds.Create()))
        {
            await _bus.PublishAsync(VirtualDeviceEvent.DeviceCreated(device), CancellationToken.None);
        }

        return new AdapterCommandResponse(command.CorrelationId, true);
    }

    private async Task TranslateEventsAsync(WorkloadSessionClient client, System.Threading.Channels.ChannelReader<VirtualDeviceEvent> reader, CancellationToken ct)
    {
        try
        {
            await foreach (var evt in reader.ReadAllAsync(ct))
            {
                try
                {
                    switch (evt.Type)
                    {
                        case "device.created":
                        case "device.updated":
                            if (evt.Device is { } upserted)
                            {
                                client.PublishAsync(ToDiscovered(upserted), ct);
                                client.PublishAsync(ToState(upserted), ct);
                            }
                            break;

                        case "device.stateChanged":
                            if (evt.SourceId is { } stateSourceId && evt.State is { } stateEl)
                            {
                                client.PublishAsync(StateFromPayload(stateSourceId, stateEl, evt.OccurredAtUtc), ct);
                            }
                            break;

                        case "device.availabilityChanged":
                            if (evt.SourceId is { } availSourceId && _store.TryGet(availSourceId, out var availDevice))
                            {
                                client.PublishAsync(ToState(availDevice), ct);
                            }
                            break;

                        case "device.deleted":
                            if (evt.SourceId is { } deletedId)
                            {
                                client.PublishAsync(new DiscoveredDeviceMessage(deletedId, Vendor: "VirtualDevices",
                                    Metadata: new Dictionary<string, object> { [VirtualDeviceSessionContract.DeletedMetadataKey] = true }), ct);
                            }
                            break;
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    if (_logger.IsEnabled(LogLevel.Debug))
                    {
                        _logger.LogDebug(ex, "Error translating event {Type} for {SourceId}", evt.Type, evt.SourceId);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task PublishHealthAsync(WorkloadSessionClient client, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                client.PublishAsync(
                    new AdapterHealthMessage(
                        AdapterType,
                        _instanceId,
                        AdapterStatus.Online,
                        _appVersion,
                        HealthCapabilities,
                        Timestamp: DateTimeOffset.UtcNow),
                    ct);

                await Task.Delay(HealthInterval, ct);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static DiscoveredDeviceMessage ToDiscovered(VirtualDeviceDto device) =>
        new(
            device.SourceId,
            Vendor,
            FriendlyName: device.FriendlyName,
            Metadata: new Dictionary<string, object>
            {
                [VirtualDeviceSessionContract.DiscoveryMetadataKey] = JsonSerializer.Serialize(device, VirtualJsonContext.Default.VirtualDeviceDto)
            });

    private static DeviceStateMessage ToState(VirtualDeviceDto device) =>
        new(
            device.SourceId,
            BuildTelemetry(device.State, device.Online),
            Timestamp: device.UpdatedAtUtc);

    private DeviceStateMessage StateFromPayload(string sourceId, JsonElement state, DateTimeOffset timestamp)
    {
        var online = _store.TryGet(sourceId, out var device) ? device.Online : true;
        return new DeviceStateMessage(sourceId, BuildTelemetry(state, online), Timestamp: timestamp);
    }

    private static Dictionary<string, object> BuildTelemetry(JsonElement state, bool online)
    {
        var telemetry = new Dictionary<string, object>(StringComparer.Ordinal);
        if (state.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in state.EnumerateObject())
            {
                telemetry[property.Name] = property.Value;
            }
        }

        telemetry["online"] = online;
        return telemetry;
    }

    private string? ReadEnv(string key)
    {
        var value = Environment.GetEnvironmentVariable(key);
        return string.IsNullOrWhiteSpace(value) ? _configuration[key] : value;
    }

    public void OnSessionEstablished()
    {
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Workload session established with the gateway (instance {InstanceId}).", _instanceId);
        }
    }

    public void OnSnapshotSent(SnapshotPayload snapshot)
    {
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Pushed snapshot: {Devices} device(s), {States} state(s).", snapshot.Devices.Count, snapshot.States.Count);
        }
    }

    public void OnConnectFailed(Exception exception) =>
        _logger.LogWarning(exception, "Gateway connect attempt failed; will retry with backoff.");

    public void OnSessionFaulted(Exception exception) =>
        _logger.LogWarning(exception, "Workload session ended; will reconnect.");

    public void OnReconnectScheduled(int attempt, TimeSpan delay)
    {
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Reconnect scheduled (attempt {Attempt}) in {DelayMs} ms.", attempt, (int)delay.TotalMilliseconds);
        }
    }

    public void OnReauthRequested(string? reason)
    {
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Gateway requested reauth ({Reason}); reconnecting with a freshly-read token.", reason ?? "no reason");
        }
    }

    public void OnServerClose(string? reason)
    {
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Gateway closed the session ({Reason}).", reason ?? "no reason");
        }
    }
}
