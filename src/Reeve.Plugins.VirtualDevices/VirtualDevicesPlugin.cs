using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Reeve.Adapters.Protocol;
using Reeve.Contracts.Devices.Canonical;
using Reeve.PluginAbstractions;
using Reeve.PluginAbstractions.Cameras;

namespace Reeve.Plugins.VirtualDevices;

public sealed class VirtualDevicesPlugin : IInputPlugin, IAdapterTelemetryIngestor, ICameraMediaSource, ICameraWebRtcSource
{
    private const string SimulatorWorkloadId = "simulator";
    private static readonly TimeSpan CommandReplyTimeout = TimeSpan.FromSeconds(10);

    private const int SimulatorPort = 5179;

    private readonly IPluginHostServices hostServices;
    private readonly ILogger logger;

    private readonly ConcurrentDictionary<string, TypedDiscoveredDevice> deviceRegistry = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, VirtualDeviceDto> latestConfiguration = new(StringComparer.Ordinal);

    private static readonly TimeSpan OwnershipRefreshPeriod = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan OwnershipMaxAge = TimeSpan.FromSeconds(30);

    private readonly TimeProvider clock;

    private IWorkloadCommandSender? _commandSender;
    private long _lastIngestTicks;
    private long _ingestCount;
    private volatile bool _started;

    private CancellationTokenSource _stop = new();
    private volatile OwnershipSnapshot? _ownership;
    private int _refreshing;

    public VirtualDevicesPlugin(Guid instanceId, IReadOnlyDictionary<string, string> config, IPluginHostServices hostServices)
        : this(instanceId, config, hostServices, TimeProvider.System)
    {
    }

    internal VirtualDevicesPlugin(
        Guid instanceId, IReadOnlyDictionary<string, string> config, IPluginHostServices hostServices, TimeProvider clock)
    {
        this.hostServices = hostServices;
        this.clock = clock;
        logger = hostServices.Logger;
    }

    internal Task OwnershipRefresh { get; private set; } = Task.CompletedTask;

    private sealed record OwnershipSnapshot(WorkloadSessionOwnership Ownership, DateTimeOffset ReadAt);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (_started)
        {
            return Task.CompletedTask;
        }
        Interlocked.Exchange(ref _stop, new CancellationTokenSource()).Dispose();
        _started = true;

        _commandSender = hostServices.TryGet<IWorkloadCommandSender>();
        if (_commandSender is null)
        {
            logger.LogWarning(
                "VirtualDevices plugin: IWorkloadCommandSender unavailable (missing '{Perm}' grant); commands cannot reach the simulator.",
                PluginPermissions.WorkloadsCommand);
            return Task.CompletedTask;
        }

        StartOwnershipRefresh();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _started = false;
        _stop.Cancel();
        _ownership = null;
        return Task.CompletedTask;
    }

    public Task TriggerResyncAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task IngestDiscoveredDeviceAsync(DiscoveredDeviceMessage message, CancellationToken cancellationToken = default)
    {
        Interlocked.Exchange(ref _lastIngestTicks, clock.GetUtcNow().UtcTicks);
        Interlocked.Increment(ref _ingestCount);

        try
        {
            if (message?.Metadata?.TryGetValue(VirtualDevicesSessionContract.DeletedMetadataKey, out var deleted) == true &&
                (deleted is true || deleted is JsonElement { ValueKind: JsonValueKind.True }) &&
                !string.IsNullOrWhiteSpace(message.ExternalId))
            {
                deviceRegistry.TryRemove(message.ExternalId, out _);
                latestConfiguration.TryRemove(message.ExternalId, out _);
                return;
            }

            if (message?.Metadata is null ||
                !message.Metadata.TryGetValue(VirtualDevicesSessionContract.DiscoveryMetadataKey, out var rawValue) ||
                rawValue is null)
            {
                if (logger.IsEnabled(LogLevel.Debug))
                {
                    logger.LogDebug("VirtualDevices plugin: discovery frame missing '{Key}' metadata; skipping.",
                        VirtualDevicesSessionContract.DiscoveryMetadataKey);
                }
                return;
            }

            var dtoJson = CoerceToJsonString(rawValue);
            if (string.IsNullOrWhiteSpace(dtoJson))
            {
                logger.LogWarning("VirtualDevices plugin: discovery '{Key}' metadata was not a JSON string/object; skipping.",
                    VirtualDevicesSessionContract.DiscoveryMetadataKey);
                return;
            }

            VirtualDeviceDto? dto;
            try
            {
                dto = JsonSerializer.Deserialize(dtoJson, VirtualDevicesJson.Default.VirtualDeviceDto);
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "VirtualDevices plugin: discovery metadata JSON parse failed; skipping.");
                return;
            }

            if (dto is null || string.IsNullOrWhiteSpace(dto.SourceId) || string.IsNullOrWhiteSpace(dto.DeviceType))
            {
                logger.LogWarning("VirtualDevices plugin: discovery metadata missing sourceId/deviceType; skipping.");
                return;
            }

            TypedDiscoveredDevice discovered;
            try
            {
                discovered = VirtualDeviceMapper.Map(dto);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "VirtualDevices plugin: discovery refused for '{SourceId}': {Reason}", dto.SourceId, ex.Message);
                return;
            }

            deviceRegistry[dto.SourceId] = discovered;
            latestConfiguration[dto.SourceId] = dto;
            await hostServices.DeviceEvents.DeviceDiscoveredAsync(discovered, cancellationToken);

            if (dto.Online == false)
            {
                await hostServices.DeviceEvents.DeviceAvailabilityChangedAsync(dto.SourceId, false, cancellationToken);
            }
            else if (dto.State.ValueKind == JsonValueKind.Object)
            {
                await ProcessDeviceStateAsync(dto.SourceId, dto.State.GetRawText(), cancellationToken);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "VirtualDevices plugin: unexpected error handling a discovery frame; skipping.");
        }
    }

    public async Task IngestDeviceStateAsync(DeviceStateMessage message, CancellationToken cancellationToken = default)
    {
        Interlocked.Exchange(ref _lastIngestTicks, clock.GetUtcNow().UtcTicks);
        Interlocked.Increment(ref _ingestCount);

        try
        {
            if (message is null || string.IsNullOrWhiteSpace(message.ExternalId))
            {
                logger.LogWarning("VirtualDevices plugin: device-state frame missing an ExternalId; skipping.");
                return;
            }

            if (ReadOnline(message.Telemetry) == false)
            {
                await hostServices.DeviceEvents.DeviceAvailabilityChangedAsync(message.ExternalId, false, cancellationToken);
                return;
            }

            var stateJson = JsonSerializer.Serialize(message.Telemetry, VirtualDevicesJson.Default.IDictionaryStringObject);
            await ProcessDeviceStateAsync(message.ExternalId, stateJson, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "VirtualDevices plugin: unexpected error handling a device-state frame; skipping.");
        }
    }

    private static bool? ReadOnline(IDictionary<string, object>? telemetry) =>
        telemetry is not null && telemetry.TryGetValue("online", out var value)
            ? value switch
            {
                bool flag => flag,
                JsonElement { ValueKind: JsonValueKind.True } => true,
                JsonElement { ValueKind: JsonValueKind.False } => false,
                _ => null,
            }
            : null;

    private static string? CoerceToJsonString(object value) => value switch
    {
        string s => s,
        JsonElement { ValueKind: JsonValueKind.String } strEl => strEl.GetString(),
        JsonElement { ValueKind: JsonValueKind.Object } objEl => objEl.GetRawText(),
        _ => null,
    };

    public bool SupportsTypedCommands => true;

    public bool SupportsRedescribe => true;

    public async ValueTask<RedescribeResult> RedescribeDeviceAsync(string sourceId, RedescribeOptions options, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (_commandSender is null)
        {
            return new RedescribeResult.NotSupported("Workload command sender is unavailable.");
        }

        var ownership = await _commandSender.GetSessionOwnershipAsync(SimulatorWorkloadId, ct);
        if (ownership == WorkloadSessionOwnership.Remote)
        {
            return new RedescribeResult.NotOwner();
        }

        if (ownership == WorkloadSessionOwnership.NoTarget)
        {
            return new RedescribeResult.NotSupported("Simulator workload is unavailable.");
        }

        if (ownership == WorkloadSessionOwnership.NoSession)
        {
            return new RedescribeResult.Unreachable("Simulator session is unavailable.");
        }

        if (!latestConfiguration.TryGetValue(sourceId, out var configuration))
        {
            return new RedescribeResult.NotSupported("Unknown device.");
        }

        return new RedescribeResult.Described([VirtualDeviceMapper.Map(configuration)]);
    }

    public async Task SendDeviceCommandAsync(string deviceSourceId, DeviceCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var sender = RequireCommandSender();

        var payloadJson = VirtualDevicesCommandTranslator.BuildSetCommandPayload(deviceSourceId, command);
        var cmd = new AdapterCommand("set", Guid.NewGuid(), PayloadJson: payloadJson);
        await SendAdapterSetAsync(sender, cmd, cancellationToken);
    }

    public Task SendDeviceCommandAsync(string deviceSourceId, string commandName, string payloadJson, CancellationToken cancellationToken)
    {
        var sender = RequireCommandSender();

        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            throw new ArgumentException($"The '{commandName}' command for {deviceSourceId} has a blank payload.", nameof(payloadJson));
        }

        JsonElement patch;
        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException($"The '{commandName}' payload for {deviceSourceId} is not a JSON object.", nameof(payloadJson));
            }

            patch = doc.RootElement.Clone();
        }
        catch (JsonException ex)
        {
            throw new ArgumentException($"The '{commandName}' payload for {deviceSourceId} is not valid JSON.", nameof(payloadJson), ex);
        }

        var envelope = VirtualDevicesSessionContract.BuildSetEnvelope(deviceSourceId, patch);
        var cmd = new AdapterCommand("set", Guid.NewGuid(), PayloadJson: envelope);
        return SendAdapterSetAsync(sender, cmd, cancellationToken);
    }

    private IWorkloadCommandSender RequireCommandSender() =>
        _commandSender ?? throw new InvalidOperationException(
            "No workload-command channel (missing 'workloads.command' grant): the command cannot reach the simulator.");

    private static async Task SendAdapterSetAsync(IWorkloadCommandSender sender, AdapterCommand cmd, CancellationToken ct)
    {
        var result = await sender.SendAdapterCommandAndAwaitAsync(SimulatorWorkloadId, cmd, CommandReplyTimeout, ct);

        if (ct.IsCancellationRequested && result.Outcome != WorkloadCommandAwaitOutcome.Completed)
        {
            throw new OperationCanceledException(ct);
        }

        switch (result.Outcome)
        {
            case WorkloadCommandAwaitOutcome.Completed when result.Response is { Success: true }:
                return;
            case WorkloadCommandAwaitOutcome.Completed:
                var message = result.Response?.ErrorMessage ?? "The simulator rejected the command.";
                throw new InvalidOperationException(
                    result.Response?.ErrorCode is { Length: > 0 } code ? $"{code}: {message}" : message);
            case WorkloadCommandAwaitOutcome.Timeout:
                throw new TimeoutException(
                    $"The simulator did not answer the '{cmd.CommandKind}' command within {CommandReplyTimeout.TotalSeconds:0} s.");
            default:
                throw new InvalidOperationException(
                    $"VirtualDevices '{cmd.CommandKind}' command was not delivered to the simulator (outcome={result.Outcome}).");
        }
    }

    private bool IsCamera(string sourceId) => deviceRegistry.TryGetValue(sourceId, out var discovered) && discovered is DiscoveredCameraDevice;

    public async ValueTask<CameraMediaOrigin?> GetMediaOriginAsync(string deviceSourceId, CancellationToken cancellationToken = default)
    {
        if (!IsCamera(deviceSourceId) || hostServices.TryGet<IWorkloadEndpointResolver>() is not { } resolver)
        {
            return null;
        }

        var host = await resolver.TryResolveWorkloadHostAsync(SimulatorWorkloadId, cancellationToken);
        return host is null
            ? null
            : new CameraMediaOrigin(new Uri($"http://{host}:{SimulatorPort}"), $"/media/{Uri.EscapeDataString(deviceSourceId)}/snapshot.jpg", MseStreamPath: null);
    }

    public ValueTask<bool> CanNegotiateAsync(string deviceSourceId, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(IsCamera(deviceSourceId));

    public ValueTask<CameraWebRtcOpening> OpenWebRtcSessionAsync(
        string deviceSourceId, CameraWebRtcSessionOptions options, ICameraSignalSink sink, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(IsCamera(deviceSourceId) ? CameraWebRtcOpening.Open(new SilentCameraSession()) : CameraWebRtcOpening.NotSupported);

    private sealed class SilentCameraSession : ICameraWebRtcSession
    {
        public ValueTask SendAsync(CameraSignal signal, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    public PluginHealthReport GetHealth()
    {
        var now = clock.GetUtcNow();
        if (_commandSender is null)
        {
            return new PluginHealthReport(PluginHealthStatus.Degraded,
                "No workload-command channel (missing 'workloads.command' grant) — commands cannot reach the simulator.", now);
        }

        var snapshot = _ownership;
        if (_started && (snapshot is null || now - snapshot.ReadAt >= OwnershipRefreshPeriod))
        {
            StartOwnershipRefresh();
        }

        var count = Interlocked.Read(ref _ingestCount);
        var lastIngest = new DateTimeOffset(Interlocked.Read(ref _lastIngestTicks), TimeSpan.Zero);
        var ownership = snapshot is null || now - snapshot.ReadAt > OwnershipMaxAge
            ? WorkloadSessionOwnership.Unknown
            : snapshot.Ownership;

        if (count > 0 && snapshot is not null && lastIngest > snapshot.ReadAt)
        {
            ownership = WorkloadSessionOwnership.Local;
        }

        var text = ownership switch
        {
            WorkloadSessionOwnership.Remote =>
                "Ready; the host reports the simulator session on another replica, so this one ingests no telemetry.",
            WorkloadSessionOwnership.NoSession =>
                "Ready; no simulator session is connected on any replica right now.",
            WorkloadSessionOwnership.Unknown when count == 0 =>
                "Ready; which replica holds the simulator session is not known.",
            _ when count > 0 =>
                $"Ready; {count} telemetry frame(s) ingested from the simulator session (last at {lastIngest:O}).",
            _ => "Ready; no telemetry frame has been ingested from the simulator session yet.",
        };
        return new PluginHealthReport(PluginHealthStatus.Healthy, text, now);
    }

    private void StartOwnershipRefresh()
    {
        var sender = _commandSender;
        if (sender is null || Interlocked.CompareExchange(ref _refreshing, 1, 0) != 0)
        {
            return;
        }

        var token = _stop.Token;
        OwnershipRefresh = Task.Run(() => RefreshOwnershipAsync(sender, token));
    }

    private async Task RefreshOwnershipAsync(IWorkloadCommandSender sender, CancellationToken token)
    {
        try
        {
            var readAt = clock.GetUtcNow();
            WorkloadSessionOwnership ownership;
            try
            {
                ownership = await sender.GetSessionOwnershipAsync(SimulatorWorkloadId, token);
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "VirtualDevices plugin: could not read the simulator session ownership.");
                ownership = WorkloadSessionOwnership.Unknown;
            }

            if (!token.IsCancellationRequested)
            {
                _ownership = new OwnershipSnapshot(ownership, readAt);
            }
        }
        finally
        {
            Volatile.Write(ref _refreshing, 0);
        }
    }

    public ValueTask DisposeAsync() => new(StopAsync(CancellationToken.None));

    private async Task ProcessDeviceStateAsync(string sourceId, string stateJson, CancellationToken cancellationToken)
    {
        if (deviceRegistry.TryGetValue(sourceId, out var discovered))
        {
            if (discovered is DiscoveredSceneControllerDevice)
            {
                await ProcessSceneControllerActionAsync(sourceId, stateJson, cancellationToken);
                return;
            }

            var canonical = VirtualDeviceStateParser.Parse(
                discovered,
                id: Guid.Empty,
                sourceId: sourceId,
                friendlyName: discovered.FriendlyName,
                rawPayload: stateJson,
                online: true,
                lastUpdateUtc: null);

            if (canonical is not null)
            {
                await hostServices.DeviceEvents.DeviceStateChangedAsync(sourceId, canonical, stateJson, cancellationToken);
                return;
            }
        }

        await hostServices.DeviceEvents.DeviceStateChangedAsync(sourceId, stateJson, cancellationToken);
    }

    private async Task ProcessSceneControllerActionAsync(string sourceId, string stateJson, CancellationToken cancellationToken)
    {
        string? action = null;
        try
        {
            using var document = JsonDocument.Parse(stateJson);
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("action", out var actionElement) &&
                actionElement.ValueKind == JsonValueKind.String)
            {
                action = actionElement.GetString();
            }
        }
        catch (JsonException)
        {
        }

        if (string.IsNullOrWhiteSpace(action))
        {
            return;
        }

        var (eventType, payload) = MapActionToEvent(action);

        var @event = new Reeve.Contracts.DeviceEventOccurredEvent(
            DeviceId: Guid.Empty,
            EventType: eventType,
            Payload: payload,
            OccurredAtUtc: DateTimeOffset.UtcNow);

        await hostServices.DeviceEvents.DeviceEventOccurredAsync(sourceId, @event, rawPayload: stateJson, cancellationToken: cancellationToken);
    }

    public static (string EventType, Reeve.Contracts.DeviceEventPayload Payload) MapActionToEvent(string action)
    {
        var a = action.Trim();

        if (a.StartsWith("scene_", StringComparison.OrdinalIgnoreCase))
        {
            var sceneId = a["scene_".Length..];
            return (Reeve.Contracts.DeviceEventTypeTokens.SceneControllerScene,
                new Reeve.Contracts.DeviceEventPayload(SceneId: sceneId));
        }

        var parts = a.Split('_');
        if (parts.Length == 2 && int.TryParse(parts[0], out var buttonNum1Based))
        {
            return MapGesture(parts[1], buttonNum1Based - 1, action);
        }

        return a.ToLowerInvariant() switch
        {
            "single" or "on" or "1" => (Reeve.Contracts.DeviceEventTypeTokens.ButtonSingleClick,
                new Reeve.Contracts.DeviceEventPayload(ButtonIndex: 0)),
            "double" => (Reeve.Contracts.DeviceEventTypeTokens.ButtonDoubleClick,
                new Reeve.Contracts.DeviceEventPayload(ButtonIndex: 0)),
            "triple" => (Reeve.Contracts.DeviceEventTypeTokens.ButtonTripleClick,
                new Reeve.Contracts.DeviceEventPayload(ButtonIndex: 0)),
            "hold" => (Reeve.Contracts.DeviceEventTypeTokens.ButtonHold,
                new Reeve.Contracts.DeviceEventPayload(ButtonIndex: 0)),
            "release" => (Reeve.Contracts.DeviceEventTypeTokens.ButtonRelease,
                new Reeve.Contracts.DeviceEventPayload(ButtonIndex: 0)),
            _ => (Reeve.Contracts.DeviceEventTypeTokens.Raw,
                new Reeve.Contracts.DeviceEventPayload(Raw: action))
        };
    }

    private static (string EventType, Reeve.Contracts.DeviceEventPayload Payload) MapGesture(string gesture, int buttonIndex0Based, string rawAction) =>
        gesture.ToLowerInvariant() switch
        {
            "single" => (Reeve.Contracts.DeviceEventTypeTokens.ButtonSingleClick,
                new Reeve.Contracts.DeviceEventPayload(ButtonIndex: buttonIndex0Based)),
            "double" => (Reeve.Contracts.DeviceEventTypeTokens.ButtonDoubleClick,
                new Reeve.Contracts.DeviceEventPayload(ButtonIndex: buttonIndex0Based)),
            "triple" => (Reeve.Contracts.DeviceEventTypeTokens.ButtonTripleClick,
                new Reeve.Contracts.DeviceEventPayload(ButtonIndex: buttonIndex0Based)),
            "hold" => (Reeve.Contracts.DeviceEventTypeTokens.ButtonHold,
                new Reeve.Contracts.DeviceEventPayload(ButtonIndex: buttonIndex0Based)),
            "release" => (Reeve.Contracts.DeviceEventTypeTokens.ButtonRelease,
                new Reeve.Contracts.DeviceEventPayload(ButtonIndex: buttonIndex0Based)),
            _ => (Reeve.Contracts.DeviceEventTypeTokens.Raw,
                new Reeve.Contracts.DeviceEventPayload(Raw: rawAction))
        };
}
