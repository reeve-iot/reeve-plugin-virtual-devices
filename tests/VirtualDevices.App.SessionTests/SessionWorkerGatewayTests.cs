using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Reeve.Adapters.Protocol;
using Reeve.Adapters.Protocol.Session;
using VirtualDevices.App.Models;
using VirtualDevices.App.Services;

namespace VirtualDevices.App.SessionTests;

public sealed class SessionWorkerGatewayTests
{
    private static IEnumerable<T> DataPayloads<T>(GatewayHarness h) where T : class =>
        h.Gateway.Recorder.FramesOfType(SessionFrameType.Data)
            .Select(f => SessionProtocol.TryReadPayload<T>(f.Envelope).Payload)
            .Where(p => p is not null)!;

    [Fact]
    public async Task Handshake_Succeeds_AndSnapshotIsReceivedOnConnect()
    {
        await using var h = await GatewayHarness.StartAsync(store => store.Import(VirtualDeviceSeeds.Create()));

        await AsyncWait.UntilAsync(() => h.Gateway.CurrentSession?.IsEstablished == true, "the session must be established");

        h.Gateway.Recorder.LastHello!.InstanceId.Should().Be(h.InstanceId);
        h.Gateway.Recorder.LastHello!.SpecHash.Should().Be(h.SpecHash);

        await AsyncWait.UntilAsync(() => h.Gateway.Recorder.Snapshots().Count >= 1, "a snapshot must be pushed on connect");
        var snapshots = h.Gateway.Recorder.Snapshots();
        var snapshot = snapshots[^1];
        var expectedIds = h.Store.GetAll().Select(d => d.SourceId).ToHashSet(StringComparer.Ordinal);
        snapshot.Devices.Select(d => d.ExternalId).Should().BeEquivalentTo(expectedIds);
        snapshot.States.Select(s => s.ExternalId).Should().BeEquivalentTo(expectedIds);
    }

    [Fact]
    public async Task Health_IsPublished_AsAdapterHealth_ForVirtualDevices()
    {
        await using var h = await GatewayHarness.StartAsync();
        await AsyncWait.UntilAsync(() => h.Gateway.CurrentSession?.IsEstablished == true, "session established");

        var found = await AsyncWait.HoldsWithinAsync(
            () => DataPayloads<AdapterHealthMessage>(h).Any(m => m.AdapterType == "virtual-devices" && m.Status == AdapterStatus.Online),
            timeoutMs: 40000);

        if (!found)
        {
            var byType = string.Join(", ", h.Gateway.Recorder.Frames.GroupBy(f => f.Type).Select(g => $"{g.Key}={g.Count()}"));
            throw new Xunit.Sdk.XunitException($"no virtual-devices health DATA frame within the cadence window; frames seen: [{byType}]");
        }
    }

    [Fact]
    public async Task ACommandedChange_ReachesTheGatewayAsAStateFrame_NotOnlyTheStore()
    {
        await using var h = await GatewayHarness.StartAsync(store => store.Import(VirtualDeviceSeeds.Create()));
        await AsyncWait.UntilAsync(() => h.Gateway.CurrentSession?.IsEstablished == true, "session established");
        await AsyncWait.UntilAsync(() => h.Gateway.Recorder.Snapshots().Count >= 1, "the connect snapshot must land first");

        var before = DataPayloads<DeviceStateMessage>(h).Count(s => s.ExternalId == "living-room-floor-lamp");

        using var patch = JsonDocument.Parse("""{ "on": true }""");
        var command = new AdapterCommand("set", Guid.NewGuid(),
            VirtualDeviceSessionContract.BuildSetEnvelope("living-room-floor-lamp", patch.RootElement));
        (await h.Worker.HandleCommandAsync(command, CancellationToken.None)).Success.Should().BeTrue();

        await AsyncWait.UntilAsync(
            () => DataPayloads<DeviceStateMessage>(h)
                .Skip(before)
                .Any(s => s.ExternalId == "living-room-floor-lamp"
                    && s.Telemetry.TryGetValue("on", out var on)
                    && on is JsonElement { ValueKind: JsonValueKind.True }),
            "the applied state must be reported as a device-state DATA frame");
    }

    [Fact]
    public async Task SingleStateChangedEvent_YieldsExactlyOneDeviceStateFrame()
    {
        await using var h = await GatewayHarness.StartAsync();
        await AsyncWait.UntilAsync(() => h.Gateway.CurrentSession?.IsEstablished == true, "session established");

        var created = h.Store.Create(new VirtualDeviceUpsertRequest(
            SourceId: "dup-probe-1",
            FriendlyName: "Dup Probe",
            DeviceType: "Switch",
            Online: true,
            State: JsonSerializer.SerializeToElement(new JsonObject { ["state"] = "ON" }, VirtualJsonContext.Default.JsonObject),
            Features: null,
            Room: null,
            Tags: null,
            Metadata: null));

        await h.Bus.PublishAsync(VirtualDeviceEvent.StateChanged(created), CancellationToken.None);

        await AsyncWait.UntilAsync(
            () => DataPayloads<DeviceStateMessage>(h).Any(s => s.ExternalId == "dup-probe-1"),
            "the state change must be published as a device-state DATA frame");

        await Task.Delay(200);
        DataPayloads<DeviceStateMessage>(h).Count(s => s.ExternalId == "dup-probe-1")
            .Should().Be(1, "a single StateChanged event must yield exactly one device-state frame");
    }
}
