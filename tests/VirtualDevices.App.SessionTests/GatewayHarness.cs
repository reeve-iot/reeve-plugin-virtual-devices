using Reeve.Adapters.Protocol.MockGateway;
using VirtualDevices.App.Services;

namespace VirtualDevices.App.SessionTests;

internal sealed class GatewayHarness : IAsyncDisposable
{
    private readonly EnvScope _env;
    private readonly VirtualDeviceSessionWorker _worker;

    public KestrelMockGateway Gateway { get; }
    public VirtualDeviceStore Store { get; }
    public VirtualDeviceEventBus Bus { get; }
    public string InstanceId { get; }
    public string SpecHash { get; }
    public VirtualDeviceSessionWorker Worker => _worker;

    private GatewayHarness(EnvScope env, KestrelMockGateway gateway, VirtualDeviceStore store,
        VirtualDeviceEventBus bus, VirtualDeviceSessionWorker worker, string instanceId, string specHash)
    {
        _env = env;
        Gateway = gateway;
        Store = store;
        Bus = bus;
        _worker = worker;
        InstanceId = instanceId;
        SpecHash = specHash;
    }

    public static async Task<GatewayHarness> StartAsync(
        Action<VirtualDeviceStore>? seed = null,
        MockGatewayOptions? options = null,
        string? workloadToken = "rwt_vd")
    {
        var instanceId = Guid.NewGuid().ToString();
        var specHash = "sha256:" + new string('v', 64);

        options ??= new MockGatewayOptions { AutoAckHello = true };
        options.ExpectedInstanceId ??= Guid.Parse(instanceId);

        var gateway = await KestrelMockGateway.StartAsync(options, () => DateTimeOffset.UtcNow);

        var env = new EnvScope()
            .Set("REEVE_GATEWAY_URL", gateway.GatewayUrl.ToString())
            .Set("REEVE_WORKLOAD_TOKEN", workloadToken)
            .Set("REEVE_INSTANCE_ID", instanceId)
            .Set("REEVE_SPEC_HASH", specHash)
            .Set("REEVE_APP_VERSION", "session-tests");

        var store = new VirtualDeviceStore();
        seed?.Invoke(store);
        var bus = new VirtualDeviceEventBus();
        var worker = WorkerFactory.Create(store, bus);

        await worker.StartAsync(CancellationToken.None);
        return new GatewayHarness(env, gateway, store, bus, worker, instanceId, specHash);
    }

    public async ValueTask DisposeAsync()
    {
        try { await _worker.StopAsync(CancellationToken.None); } catch { }
        _worker.Dispose();
        await Gateway.DisposeAsync();
        _env.Dispose();
    }
}
