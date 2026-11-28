using System.Collections.Concurrent;
using System.Text.Json;
using Reeve.Adapters.Protocol;
using Reeve.PluginAbstractions;

namespace Reeve.Plugins.VirtualDevices.ParityTests.SessionPlane;

internal sealed class FakeWorkloadCommandSender : IWorkloadCommandSender
{
    public sealed record SentCommand(string WorkloadId, AdapterCommand Command);

    private readonly ConcurrentQueue<SentCommand> _sent = new();
    public IReadOnlyList<SentCommand> Sent => _sent.ToArray();

    public WorkloadCommandAwaitResult? NextAwaitResult { get; set; }

    public TimeSpan? LastAwaitTimeout { get; private set; }

    public Action? OnAwait { get; set; }
    public WorkloadSessionOwnership Ownership { get; set; } = WorkloadSessionOwnership.Unknown;


    private int _ownershipCalls;
    public int OwnershipCalls => Volatile.Read(ref _ownershipCalls);

    public Exception? OwnershipFault { get; set; }

    public TaskCompletionSource? OwnershipGate { get; set; }

    public async ValueTask<WorkloadSessionOwnership> GetSessionOwnershipAsync(string workloadId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _ownershipCalls);
        if (OwnershipFault is not null)
        {
            throw OwnershipFault;
        }

        if (OwnershipGate is not null)
        {
            await OwnershipGate.Task.WaitAsync(cancellationToken);
        }

        return Ownership;
    }

    public ValueTask<WorkloadCommandDispatch> SendAdapterCommandAsync(string workloadId, AdapterCommand command, CancellationToken cancellationToken)
    {
        _sent.Enqueue(new SentCommand(workloadId, command));
        return ValueTask.FromResult(new WorkloadCommandDispatch(WorkloadCommandDispatchOutcome.Delivered, Matched: 1, Delivered: 1, Failed: 0));
    }

    public Task<WorkloadCommandAwaitResult> SendAdapterCommandAndAwaitAsync(string workloadId, AdapterCommand command, TimeSpan timeout, CancellationToken cancellationToken)
    {
        _sent.Enqueue(new SentCommand(workloadId, command));
        LastAwaitTimeout = timeout;
        OnAwait?.Invoke();
        return Task.FromResult(NextAwaitResult ?? WorkloadCommandAwaitResult.Completed(new AdapterCommandResponse(command.CorrelationId, true)));
    }
}

internal static class SessionWire
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static DiscoveredDeviceMessage Discovery(string externalId, string dtoJson) =>
        new(externalId, Vendor: "VirtualDevices",
            Metadata: new Dictionary<string, object> { [VirtualDevicesSessionContract.DiscoveryMetadataKey] = dtoJson });

    public static DiscoveredDeviceMessage DiscoveryWithMetadata(string externalId, IDictionary<string, object>? metadata) =>
        new(externalId, Vendor: "VirtualDevices", Metadata: metadata);

    public static DeviceStateMessage State(string externalId, params (string Key, object Value)[] telemetry)
    {
        var dict = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var (k, v) in telemetry)
        {
            dict[k] = v;
        }

        return new DeviceStateMessage(externalId, dict, Timestamp: DateTimeOffset.UtcNow);
    }

    public static string FullDtoJson(string sourceId, string friendlyName, string deviceType, object state, bool online = true)
    {
        var dto = new
        {
            sourceId,
            friendlyName,
            deviceType,
            online,
            state,
            features = (object?)null,
            room = (string?)null,
            tags = Array.Empty<string>(),
            metadata = (object?)null,
            createdAtUtc = "2026-01-01T00:00:00Z",
            updatedAtUtc = "2026-01-01T00:00:00Z",
            recentCommands = Array.Empty<object>(),
        };

        return JsonSerializer.Serialize(dto, Web);
    }
}
