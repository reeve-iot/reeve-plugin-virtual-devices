using System.Text.Json;
using AwesomeAssertions;
using Reeve.Adapters.Protocol;
using Reeve.Contracts.Devices.Canonical;
using Reeve.PluginAbstractions;
using Reeve.PluginAuthoring.TestKit;
using Reeve.Plugins.VirtualDevices;
using Xunit;

namespace Reeve.Plugins.VirtualDevices.ParityTests.SessionPlane;

public sealed class VirtualDevicesSessionCommandTests
{
    private const string SourceId = "virtual-light-9";

    private static async Task<(VirtualDevicesPlugin Plugin, FakeWorkloadCommandSender Sender)> NewPluginWithSenderAsync()
    {
        var host = new FakePluginHostServices();
        var sender = new FakeWorkloadCommandSender();
        host.With<IWorkloadCommandSender>(sender);
        var plugin = new VirtualDevicesPlugin(Guid.NewGuid(), new Dictionary<string, string>(), host);
        await plugin.StartAsync(CancellationToken.None);
        return (plugin, sender);
    }

    private static async Task<VirtualDevicesPlugin> NewPluginNoSenderAsync()
    {
        var host = new FakePluginHostServices();
        var plugin = new VirtualDevicesPlugin(Guid.NewGuid(), new Dictionary<string, string>(), host);
        await plugin.StartAsync(CancellationToken.None);
        return plugin;
    }

    [Fact]
    public async Task SendDeviceCommand_DispatchesOneSetEnvelope_ToTheSimulatorWorkload_TargetOnlyInSourceId()
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();
        var command = DeviceCommand.Single(DeviceType.Light, DeviceCommandValue.Toggle("light.isOn", true));

        await plugin.SendDeviceCommandAsync(SourceId, command, CancellationToken.None);

        var sent = sender.Sent.Should().ContainSingle().Subject;
        sent.WorkloadId.Should().Be("simulator", "the plugin passes ONLY the simulator's logical workload id");
        sent.Command.CommandKind.Should().Be("set");

        sent.Command.PayloadJson.Should().NotBeNullOrWhiteSpace();
        using var doc = JsonDocument.Parse(sent.Command.PayloadJson!);
        var root = doc.RootElement;

        root.GetProperty("sourceId").GetString().Should().Be(SourceId,
            "the command target rides ONLY as the envelope sourceId");

        var patch = root.GetProperty("patch");
        patch.ValueKind.Should().Be(JsonValueKind.Object);
        patch.GetProperty("on").GetBoolean().Should().BeTrue("light.isOn → the vendor `on` bool inside patch");
        patch.TryGetProperty("sourceId", out _).Should().BeFalse("the patch must carry NO target key — only vendor state keys");
        patch.TryGetProperty(SourceId, out _).Should().BeFalse();
    }

    private static readonly DeviceCommand LightOn = DeviceCommand.Single(DeviceType.Light, DeviceCommandValue.Toggle("light.isOn", true));
    private const string RawPayload = """{"on":true}""";

    private static WorkloadCommandAwaitResult Rejected(string? code, string message) =>
        WorkloadCommandAwaitResult.Completed(new AdapterCommandResponse(Guid.NewGuid(), false, ErrorCode: code, ErrorMessage: message));

    public static TheoryData<WorkloadCommandAwaitResult> UndeliveredAwaits => new()
    {
        WorkloadCommandAwaitResult.NoSession,
        WorkloadCommandAwaitResult.NoTarget,
        WorkloadCommandAwaitResult.SendFailed,
    };

    [Fact]
    public async Task SendDeviceCommand_WhenSimulatorAcknowledges_Succeeds()
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, LightOn, CancellationToken.None);

        await act.Should().NotThrowAsync();
        sender.Sent.Should().ContainSingle();
        sender.LastAwaitTimeout.Should().BePositive("the reply is awaited with a bound");
    }

    [Fact]
    public async Task SendDeviceCommand_WhenSimulatorRejects_ThrowsWithCodeAndMessage()
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();
        sender.NextAwaitResult = Rejected("unknown_device", "No virtual device 'virtual-light-9'");

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, LightOn, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("unknown_device: No virtual device 'virtual-light-9'");
    }

    [Fact]
    public async Task SendDeviceCommand_WhenNoReplyInTime_ThrowsTimeoutException()
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();
        sender.NextAwaitResult = WorkloadCommandAwaitResult.Timeout;

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, LightOn, CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutException>();
    }

    [Theory]
    [MemberData(nameof(UndeliveredAwaits))]
    public async Task SendDeviceCommand_WhenAwaitReachesNoSession_Throws(WorkloadCommandAwaitResult result)
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();
        sender.NextAwaitResult = result;

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, LightOn, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage($"*outcome={result.Outcome}*");
    }

    [Fact]
    public async Task SendDeviceCommand_WhenCallerCancels_ThrowsOperationCanceled_NotNoSession()
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();
        using var cts = new CancellationTokenSource();
        sender.NextAwaitResult = WorkloadCommandAwaitResult.NoSession;
        sender.OnAwait = cts.Cancel;

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, LightOn, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task SendDeviceCommand_WhenReplyWithoutErrorCode_ThrowsTheMessageAlone()
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();
        sender.NextAwaitResult = Rejected(null, "No virtual device 'virtual-light-9'");

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, LightOn, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("No virtual device 'virtual-light-9'");
    }

    [Fact]
    public async Task SendDeviceCommand_WhenCancelArrivesAfterAcknowledgement_Succeeds()
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();
        using var cts = new CancellationTokenSource();
        sender.OnAwait = cts.Cancel;

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, LightOn, cts.Token);

        await act.Should().NotThrowAsync("the simulator already acknowledged, so the real reply wins over the cancel");
    }

    [Fact]
    public async Task SendDeviceCommand_WhenCancelArrivesAfterRejection_ThrowsTheRejection()
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();
        using var cts = new CancellationTokenSource();
        sender.NextAwaitResult = Rejected("unknown_device", "gone");
        sender.OnAwait = cts.Cancel;

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, LightOn, cts.Token);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("unknown_device: gone");
    }

    [Fact]
    public async Task RawSendDeviceCommand_WhenSimulatorAcknowledges_Succeeds()
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, "set", RawPayload, CancellationToken.None);

        await act.Should().NotThrowAsync();
        sender.Sent.Should().ContainSingle();
    }

    [Fact]
    public async Task RawSendDeviceCommand_WhenSimulatorRejects_ThrowsWithCodeAndMessage()
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();
        sender.NextAwaitResult = Rejected("handler_error", "boom");

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, "set", RawPayload, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("handler_error: boom");
    }

    [Fact]
    public async Task RawSendDeviceCommand_WhenNoReplyInTime_ThrowsTimeoutException()
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();
        sender.NextAwaitResult = WorkloadCommandAwaitResult.Timeout;

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, "set", RawPayload, CancellationToken.None);

        await act.Should().ThrowAsync<TimeoutException>();
    }

    [Theory]
    [MemberData(nameof(UndeliveredAwaits))]
    public async Task RawSendDeviceCommand_WhenAwaitReachesNoSession_Throws(WorkloadCommandAwaitResult result)
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();
        sender.NextAwaitResult = result;

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, "set", RawPayload, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage($"*outcome={result.Outcome}*");
    }

    [Fact]
    public async Task RawSendDeviceCommand_WhenCallerCancels_ThrowsOperationCanceled_NotNoSession()
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();
        using var cts = new CancellationTokenSource();
        sender.NextAwaitResult = WorkloadCommandAwaitResult.NoSession;
        sender.OnAwait = cts.Cancel;

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, "set", RawPayload, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task SendDeviceCommand_WhenNoCommandChannel_Throws()
    {
        var plugin = await NewPluginNoSenderAsync();
        var command = DeviceCommand.Single(DeviceType.Light, DeviceCommandValue.Toggle("light.isOn", true));

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, command, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>("a command that cannot go out must not be recorded as accepted");
    }

    [Fact]
    public async Task RawSendDeviceCommand_ObjectPayload_DispatchesOneSetEnvelope_PatchIsCallerObjectVerbatim()
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();
        const string payload = """{"on":true,"brightness":55}""";

        await plugin.SendDeviceCommandAsync(SourceId, "set", payload, CancellationToken.None);

        var sent = sender.Sent.Should().ContainSingle().Subject;
        sent.WorkloadId.Should().Be("simulator", "the raw path passes ONLY the simulator's logical workload id");
        sent.Command.CommandKind.Should().Be("set");

        sent.Command.PayloadJson.Should().NotBeNullOrWhiteSpace();
        using var doc = JsonDocument.Parse(sent.Command.PayloadJson!);
        var root = doc.RootElement;

        root.GetProperty("sourceId").GetString().Should().Be(SourceId,
            "the command target rides ONLY as the envelope sourceId");

        var patch = root.GetProperty("patch");
        patch.ValueKind.Should().Be(JsonValueKind.Object);
        patch.GetProperty("on").GetBoolean().Should().BeTrue();
        patch.GetProperty("brightness").GetInt32().Should().Be(55);
        patch.TryGetProperty("sourceId", out _).Should().BeFalse("the patch carries NO target key — only the caller's verbatim object");
        patch.TryGetProperty(SourceId, out _).Should().BeFalse();
        patch.EnumerateObject().Should().HaveCount(2, "exactly the two caller keys, nothing injected");
    }

    [Fact]
    public async Task RawSendDeviceCommand_WhenNoCommandChannel_Throws()
    {
        var plugin = await NewPluginNoSenderAsync();

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, "set", """{"on":true}""", CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>("a command that cannot go out must not be recorded as accepted");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RawSendDeviceCommand_BlankPayload_Throws_SendsNothing(string payload)
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, "set", payload, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>("a blank payload resolves to nothing the simulator can do");
        sender.Sent.Should().BeEmpty("a blank payload sends nothing");
    }

    [Theory]
    [InlineData("[1,2,3]")]
    [InlineData("42")]
    [InlineData("\"hello\"")]
    [InlineData("true")]
    public async Task RawSendDeviceCommand_NonObjectPayload_Throws_SendsNothing(string payload)
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, "set", payload, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>("only a JSON object is a patch the simulator can apply");
        sender.Sent.Should().BeEmpty("only a JSON object is a valid patch — a non-object sends nothing");
    }

    [Fact]
    public async Task RawSendDeviceCommand_MalformedJson_Throws_SendsNothing()
    {
        var (plugin, sender) = await NewPluginWithSenderAsync();

        var act = async () => await plugin.SendDeviceCommandAsync(SourceId, "set", "{ not valid json", CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>("invalid JSON resolves to nothing the simulator can do");
        sender.Sent.Should().BeEmpty("invalid JSON sends nothing");
    }

    [Fact]
    public async Task GetHealth_WhenSenderPresent_IsHealthy()
    {
        var (plugin, _) = await NewPluginWithSenderAsync();

        plugin.GetHealth().Status.Should().Be(PluginHealthStatus.Healthy,
            "with a workload-command channel the plugin can reach the simulator");
    }

    [Fact]
    public async Task GetHealth_WhenNoCommandChannel_IsDegraded()
    {
        var plugin = await NewPluginNoSenderAsync();

        plugin.GetHealth().Status.Should().Be(PluginHealthStatus.Degraded,
            "no workload-command channel (missing 'workloads.command' grant) — commands cannot reach the simulator");
    }
}
