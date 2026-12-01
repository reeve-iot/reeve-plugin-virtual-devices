using System.Text.Json;
using AwesomeAssertions;
using Reeve.Adapters.Protocol;
using VirtualDevices.App.Models;
using VirtualDevices.App.Services;

namespace VirtualDevices.App.SessionTests;

public sealed class HandleCommandTests
{
    private static VirtualDeviceSessionWorker Seeded(out VirtualDeviceStore store) =>
        Seeded(out store, out _);

    private static VirtualDeviceSessionWorker Seeded(out VirtualDeviceStore store, out VirtualDeviceEventBus bus)
    {
        store = new VirtualDeviceStore();
        store.Import(VirtualDeviceSeeds.Create());
        bus = new VirtualDeviceEventBus();
        return WorkerFactory.Create(store, bus);
    }

    private static IReadOnlyList<VirtualDeviceEvent> Drain(System.Threading.Channels.ChannelReader<VirtualDeviceEvent> reader)
    {
        var events = new List<VirtualDeviceEvent>();
        while (reader.TryRead(out var evt))
        {
            events.Add(evt);
        }

        return events;
    }

    private static AdapterCommand SetCommand(string sourceId, string patchJson)
    {
        using var patch = JsonDocument.Parse(patchJson);
        var payload = VirtualDeviceSessionContract.BuildSetEnvelope(sourceId, patch.RootElement);
        return new AdapterCommand("set", Guid.NewGuid(), payload);
    }

    [Fact]
    public async Task A_set_that_would_make_the_device_too_large_fails_and_leaves_it_alone()
    {
        var worker = Seeded(out var store);
        store.TryGet("living-room-floor-lamp", out var before);
        var big = JsonSerializer.Serialize(new string('x', VirtualDeviceLimits.MaxDeviceBytes));

        var response = await worker.HandleCommandAsync(SetCommand("living-room-floor-lamp", $$"""{"note":{{big}}}"""), CancellationToken.None);

        response.Success.Should().BeFalse();
        response.ErrorCode.Should().Be("handler_error");
        store.TryGet("living-room-floor-lamp", out var after);
        after.Should().BeSameAs(before);
    }

    [Fact]
    public async Task Set_KnownDevice_Succeeds_AndAppliesOnlyThePatch()
    {
        var worker = Seeded(out var store);
        var command = SetCommand("living-room-floor-lamp", """{ "on": true }""");

        var response = await worker.HandleCommandAsync(command, CancellationToken.None);

        response.Success.Should().BeTrue();
        response.CorrelationId.Should().Be(command.CorrelationId);

        store.TryGet("living-room-floor-lamp", out var device).Should().BeTrue();
        device.State.GetProperty("on").GetBoolean().Should().BeTrue("the patch is applied");
        device.State.GetProperty("brightness").GetInt32().Should().Be(30, "unpatched keys are preserved by the merge");
        device.State.TryGetProperty("sourceId", out _).Should().BeFalse();
        device.State.TryGetProperty("patch", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Set_ReportsTheStateItJustApplied_WithoutWaitingForTheHeartbeat()
    {
        var worker = Seeded(out var store, out var bus);
        var reader = bus.Subscribe();

        var response = await worker.HandleCommandAsync(SetCommand("living-room-floor-lamp", """{ "on": true }"""), CancellationToken.None);

        response.Success.Should().BeTrue();
        var published = Drain(reader);
        published.Should().ContainSingle("one applied command is one state report — no more, no less")
            .Which.Type.Should().Be("device.stateChanged");
        var reported = published[0];
        reported.SourceId.Should().Be("living-room-floor-lamp");
        reported.State!.Value.GetProperty("on").GetBoolean().Should().BeTrue();
        store.TryGet("living-room-floor-lamp", out var device).Should().BeTrue();
        device.State.GetProperty("on").GetBoolean().Should().BeTrue("the report agrees with the store");
    }

    [Fact]
    public async Task Set_OnAnUnknownDevice_ReportsNothing()
    {
        var worker = Seeded(out _, out var bus);
        var reader = bus.Subscribe();

        var response = await worker.HandleCommandAsync(SetCommand("no-such-device", """{ "on": true }"""), CancellationToken.None);

        response.Success.Should().BeFalse();
        Drain(reader).Should().BeEmpty("nothing was applied, so there is nothing to report");
    }

    [Fact]
    public async Task Seed_AnnouncesEveryImportedDevice()
    {
        var store = new VirtualDeviceStore();
        var bus = new VirtualDeviceEventBus();
        var worker = WorkerFactory.Create(store, bus);
        var reader = bus.Subscribe();

        (await worker.HandleCommandAsync(new AdapterCommand("seed", Guid.NewGuid(), "{}"), CancellationToken.None))
            .Success.Should().BeTrue();

        var published = Drain(reader);
        published.Should().NotBeEmpty().And.OnlyContain(e => e.Type == "device.created");
        published.Select(e => e.SourceId).Should().BeEquivalentTo(store.GetAll().Select(d => d.SourceId));
    }

    [Fact]
    public async Task Set_UnknownDevice_Fails_WithUnknownDevice()
    {
        var worker = Seeded(out _);

        var response = await worker.HandleCommandAsync(SetCommand("no-such-device", """{ "on": true }"""), CancellationToken.None);

        response.Success.Should().BeFalse();
        response.ErrorCode.Should().Be("unknown_device");
    }

    [Fact]
    public async Task Set_BadPayload_Fails_WithBadPayload()
    {
        var worker = Seeded(out _);

        var response = await worker.HandleCommandAsync(new AdapterCommand("set", Guid.NewGuid(), "not-an-envelope"), CancellationToken.None);

        response.Success.Should().BeFalse();
        response.ErrorCode.Should().Be("bad_payload");
    }

    [Fact]
    public async Task Seed_Succeeds_AndPopulatesTheStore()
    {
        var store = new VirtualDeviceStore();
        var worker = WorkerFactory.Create(store, new VirtualDeviceEventBus());
        store.GetAll().Should().BeEmpty("the store starts empty");

        var response = await worker.HandleCommandAsync(new AdapterCommand("seed", Guid.NewGuid(), "{}"), CancellationToken.None);

        response.Success.Should().BeTrue();
        store.GetAll().Should().HaveCount(VirtualDeviceSeeds.Create().Count, "the seed command imports the full demo catalog");
    }

    [Fact]
    public async Task UnknownKind_Fails_WithUnsupportedCommand_NeverThrows()
    {
        var worker = Seeded(out _);
        var command = new AdapterCommand("no-such-command", Guid.NewGuid(), "{}");

        var act = async () => await worker.HandleCommandAsync(command, CancellationToken.None);

        var response = (await act.Should().NotThrowAsync()).Subject;
        response.Success.Should().BeFalse();
        response.ErrorCode.Should().Be("unsupported_command");
    }

    [Fact]
    public async Task AlreadyCancelledToken_DoesNotSpuriouslyThrow_ForANormalCommand()
    {
        var worker = Seeded(out _);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await worker.HandleCommandAsync(SetCommand("living-room-floor-lamp", """{ "on": true }"""), cts.Token);

        var response = (await act.Should().NotThrowAsync()).Subject;
        response.Success.Should().BeTrue();
    }
}
