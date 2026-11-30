using AwesomeAssertions;
using Reeve.PluginAbstractions;
using Reeve.PluginAuthoring.TestKit;
using Reeve.Plugins.VirtualDevices;
using Xunit;

namespace Reeve.Plugins.VirtualDevices.ParityTests.SessionPlane;

public sealed class VirtualDevicesHealthTests
{
    private sealed class ManualClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private static async Task<(VirtualDevicesPlugin Plugin, FakeWorkloadCommandSender Sender, ManualClock Clock)> StartAsync(
        WorkloadSessionOwnership ownership)
    {
        var host = new FakePluginHostServices();
        var sender = new FakeWorkloadCommandSender { Ownership = ownership };
        host.With<IWorkloadCommandSender>(sender);
        var clock = new ManualClock(new DateTimeOffset(2026, 11, 5, 12, 0, 0, TimeSpan.Zero));
        var plugin = new VirtualDevicesPlugin(Guid.NewGuid(), new Dictionary<string, string>(), host, clock);
        await plugin.StartAsync(CancellationToken.None);
        await plugin.OwnershipRefresh;
        return (plugin, sender, clock);
    }

    private static Task IngestFrameAsync(VirtualDevicesPlugin plugin) =>
        plugin.IngestDeviceStateAsync(SessionWire.State("virtual-light-1", ("on", true)));

    private static void ShouldBeHealthyWith(PluginHealthReport report, string textPart)
    {
        report.Status.Should().Be(PluginHealthStatus.Healthy, "the reload dialog waits for Healthy on every replica");
        report.Message.Should().Contain(textPart);
    }

    [Fact]
    public async Task Remote_IsHealthy_AndSaysAnotherReplicaHoldsTheSession()
    {
        var (plugin, _, _) = await StartAsync(WorkloadSessionOwnership.Remote);

        ShouldBeHealthyWith(plugin.GetHealth(), "on another replica");
    }

    [Fact]
    public async Task Local_WithoutFrames_KeepsTheOwnerText()
    {
        var (plugin, _, _) = await StartAsync(WorkloadSessionOwnership.Local);

        ShouldBeHealthyWith(plugin.GetHealth(), "no telemetry frame has been ingested");
    }

    [Fact]
    public async Task Local_WithFrames_KeepsTheOwnerText()
    {
        var (plugin, _, _) = await StartAsync(WorkloadSessionOwnership.Local);
        await IngestFrameAsync(plugin);

        ShouldBeHealthyWith(plugin.GetHealth(), "1 telemetry frame(s) ingested");
    }

    [Theory]
    [InlineData(WorkloadSessionOwnership.NoSession)]
    [InlineData(WorkloadSessionOwnership.Unknown)]
    public async Task NoReplicaHoldsTheSession_NeverClaimsAnotherReplicaDoes(WorkloadSessionOwnership ownership)
    {
        var (plugin, _, _) = await StartAsync(ownership);

        var report = plugin.GetHealth();

        ShouldBeHealthyWith(report, "Ready;");
        report.Message.Should().NotContain("another replica").And.NotContain("no telemetry frame");
    }

    [Fact]
    public async Task NoSession_SaysNoSessionIsConnected()
    {
        var (plugin, _, _) = await StartAsync(WorkloadSessionOwnership.NoSession);

        plugin.GetHealth().Message.Should().Contain("no simulator session is connected");
    }

    [Fact]
    public async Task FrameIngestedAfterANoSessionSnapshot_ReportsTheOwnerText()
    {
        var (plugin, _, clock) = await StartAsync(WorkloadSessionOwnership.NoSession);
        clock.Advance(TimeSpan.FromSeconds(1));
        await IngestFrameAsync(plugin);

        ShouldBeHealthyWith(plugin.GetHealth(), "1 telemetry frame(s) ingested");
    }

    [Fact]
    public async Task FrameIngestedAfterARemoteSnapshot_ReportsTheOwnerText()
    {
        var (plugin, _, clock) = await StartAsync(WorkloadSessionOwnership.Remote);
        clock.Advance(TimeSpan.FromSeconds(1));
        await IngestFrameAsync(plugin);

        ShouldBeHealthyWith(plugin.GetHealth(), "1 telemetry frame(s) ingested");
    }

    [Fact]
    public async Task FrameOlderThanTheSnapshot_DoesNotOverrideIt()
    {
        var (plugin, sender, clock) = await StartAsync(WorkloadSessionOwnership.Unknown);
        await IngestFrameAsync(plugin);
        clock.Advance(TimeSpan.FromSeconds(11));
        sender.Ownership = WorkloadSessionOwnership.Remote;
        plugin.GetHealth();
        await plugin.OwnershipRefresh;

        ShouldBeHealthyWith(plugin.GetHealth(), "on another replica");
    }

    [Fact]
    public async Task WithinThePeriod_TheSenderIsAskedOnce_HoweverOftenHealthIsRead()
    {
        var (plugin, sender, clock) = await StartAsync(WorkloadSessionOwnership.Remote);

        for (var i = 0; i < 5; i++)
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            plugin.GetHealth();
        }
        await plugin.OwnershipRefresh;

        sender.OwnershipCalls.Should().Be(1);
    }

    [Fact]
    public async Task AfterThePeriod_ARead_RefreshesTheAnswerAgain()
    {
        var (plugin, sender, clock) = await StartAsync(WorkloadSessionOwnership.Remote);
        plugin.GetHealth().Message.Should().Contain("on another replica");

        sender.Ownership = WorkloadSessionOwnership.Local;
        clock.Advance(TimeSpan.FromSeconds(11));
        plugin.GetHealth().Message.Should().Contain("on another replica", "the refresh runs off the read path");
        await plugin.OwnershipRefresh;
        plugin.GetHealth().Message.Should().Contain("no telemetry frame has been ingested");

        sender.Ownership = WorkloadSessionOwnership.Remote;
        clock.Advance(TimeSpan.FromSeconds(11));
        plugin.GetHealth();
        await plugin.OwnershipRefresh;
        plugin.GetHealth().Message.Should().Contain("on another replica");
        sender.OwnershipCalls.Should().Be(3);
    }

    [Fact]
    public async Task AFaultedRead_ClearsAnEarlierRemote()
    {
        var (plugin, sender, clock) = await StartAsync(WorkloadSessionOwnership.Remote);
        sender.OwnershipFault = new InvalidOperationException("database down");
        clock.Advance(TimeSpan.FromSeconds(11));
        plugin.GetHealth();
        await plugin.OwnershipRefresh;

        var report = plugin.GetHealth();

        ShouldBeHealthyWith(report, "is not known");
        report.Message.Should().NotContain("another replica");
    }

    [Fact]
    public async Task ASnapshotTooOldToTrust_ReadsAsUnknown()
    {
        var (plugin, sender, clock) = await StartAsync(WorkloadSessionOwnership.Remote);
        sender.OwnershipGate = new TaskCompletionSource();
        clock.Advance(TimeSpan.FromSeconds(31));

        var report = plugin.GetHealth();

        ShouldBeHealthyWith(report, "is not known");
        sender.OwnershipGate.SetResult();
    }

    [Fact]
    public async Task ASenderThatNeverAnswers_DoesNotBlockHealth_NorStartASecondRead()
    {
        var (plugin, sender, clock) = await StartAsync(WorkloadSessionOwnership.Remote);
        sender.OwnershipGate = new TaskCompletionSource();
        clock.Advance(TimeSpan.FromSeconds(11));

        plugin.GetHealth();
        var inFlight = plugin.OwnershipRefresh;
        clock.Advance(TimeSpan.FromSeconds(11));
        var report = plugin.GetHealth();

        ShouldBeHealthyWith(report, "on another replica");
        plugin.OwnershipRefresh.Should().BeSameAs(inFlight, "only one read is in flight at a time");
        sender.OwnershipGate.SetResult();
    }

    [Fact]
    public async Task WithoutACommandChannel_NoOwnershipIsRead_AndHealthIsDegraded()
    {
        var host = new FakePluginHostServices();
        var plugin = new VirtualDevicesPlugin(Guid.NewGuid(), new Dictionary<string, string>(), host, TimeProvider.System);
        await plugin.StartAsync(CancellationToken.None);
        await plugin.OwnershipRefresh;

        plugin.GetHealth().Status.Should().Be(PluginHealthStatus.Degraded);
    }

    [Fact]
    public async Task AfterStop_NoRead_AndAnInFlightReadStoresNothing()
    {
        var (plugin, sender, clock) = await StartAsync(WorkloadSessionOwnership.Remote);
        sender.OwnershipGate = new TaskCompletionSource();
        clock.Advance(TimeSpan.FromSeconds(11));
        plugin.GetHealth();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (sender.OwnershipCalls < 2)
        {
            await Task.Delay(1, deadline.Token);
        }

        var calls = sender.OwnershipCalls;
        await plugin.StopAsync(CancellationToken.None);
        sender.OwnershipGate.SetResult();
        await plugin.OwnershipRefresh;
        clock.Advance(TimeSpan.FromSeconds(11));
        var report = plugin.GetHealth();
        await plugin.OwnershipRefresh;

        report.Message.Should().NotContain("another replica");
        sender.OwnershipCalls.Should().Be(calls, "a stopped plugin asks nothing");
    }
}
