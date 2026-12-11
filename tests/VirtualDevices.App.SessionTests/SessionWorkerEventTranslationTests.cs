using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Reeve.Adapters.Protocol;
using Reeve.Adapters.Protocol.Session;
using VirtualDevices.App.Models;
using VirtualDevices.App.Services;

namespace VirtualDevices.App.SessionTests;

public sealed class SessionWorkerEventTranslationTests
{
    private const string SentinelId = "translation-sentinel";

    private static VirtualDeviceUpsertRequest Switch(string id, bool online = true) => new(
        id, id, "Switch", online,
        JsonSerializer.SerializeToElement(new JsonObject { ["state"] = "ON" }, VirtualJsonContext.Default.JsonObject),
        null, null, null, null);

    private static async Task<GatewayHarness> EstablishedAsync()
    {
        var h = await GatewayHarness.StartAsync();
        await AsyncWait.UntilAsync(() => h.Gateway.CurrentSession?.IsEstablished == true, "session established");
        await AsyncWait.UntilAsync(() => h.Gateway.Recorder.Snapshots().Count >= 1, "the connect snapshot must land first");
        return h;
    }

    private static IEnumerable<T> DataPayloads<T>(GatewayHarness h) where T : class =>
        h.Gateway.Recorder.FramesOfType(SessionFrameType.Data)
            .Select(f => SessionProtocol.TryReadPayload<T>(f.Envelope).Payload)
            .Where(p => p is not null)!;

    private static async Task FlushAsync(GatewayHarness h)
    {
        var sentinel = JsonSerializer.SerializeToElement(new JsonObject(), VirtualJsonContext.Default.JsonObject);
        await h.Bus.PublishAsync(VirtualDeviceEvent.ActionFired(SentinelId, sentinel), CancellationToken.None);
        await AsyncWait.UntilAsync(
            () => DataPayloads<DeviceStateMessage>(h).Any(s => s.ExternalId == SentinelId && s.Telemetry is not null),
            "events are translated in order, so the sentinel state proves every earlier event was handled");
    }

    private static bool OnlineOf(DeviceStateMessage state) => ((JsonElement)state.Telemetry["online"]).GetBoolean();

    private static List<DiscoveredDeviceMessage> Discovered(GatewayHarness h, string id) =>
        DataPayloads<DiscoveredDeviceMessage>(h).Where(m => m.ExternalId == id && m.Vendor == "VirtualDevices").ToList();

    private static List<DeviceStateMessage> States(GatewayHarness h, string id) =>
        DataPayloads<DeviceStateMessage>(h).Where(m => m.ExternalId == id && m.Telemetry is not null && m.Telemetry.ContainsKey("online")).ToList();

    [Theory]
    [InlineData("device.created")]
    [InlineData("device.updated")]
    public async Task A_created_or_updated_device_is_published_as_discovery_and_state(string type)
    {
        await using var h = await EstablishedAsync();
        var device = h.Store.Create(Switch("upserted"));

        await h.Bus.PublishAsync(new VirtualDeviceEvent(type, device, device.SourceId, device.State, device.Online, DateTimeOffset.UtcNow), CancellationToken.None);
        await FlushAsync(h);

        Discovered(h, "upserted").Should().ContainSingle()
            .Which.Metadata!.Should().ContainKey(VirtualDeviceSessionContract.DiscoveryMetadataKey);
        States(h, "upserted").Select(OnlineOf).Should().Equal(true);
    }

    [Fact]
    public async Task A_created_event_without_a_device_publishes_nothing()
    {
        await using var h = await EstablishedAsync();

        await h.Bus.PublishAsync(new VirtualDeviceEvent("device.created", null, "ghost", null, null, DateTimeOffset.UtcNow), CancellationToken.None);
        await FlushAsync(h);

        Discovered(h, "ghost").Should().BeEmpty();
        States(h, "ghost").Should().BeEmpty();
    }

    [Fact]
    public async Task A_state_change_reports_the_stored_availability_of_the_device()
    {
        await using var h = await EstablishedAsync();
        var offline = h.Store.Create(Switch("offline-one", online: false));

        await h.Bus.PublishAsync(VirtualDeviceEvent.StateChanged(offline), CancellationToken.None);
        await FlushAsync(h);

        States(h, "offline-one").Select(OnlineOf).Should().Equal(false);
        Discovered(h, "offline-one").Should().BeEmpty();
    }

    [Fact]
    public async Task A_state_change_of_an_unknown_device_is_reported_as_online()
    {
        await using var h = await EstablishedAsync();
        var state = JsonSerializer.SerializeToElement(new JsonObject { ["on"] = true }, VirtualJsonContext.Default.JsonObject);

        await h.Bus.PublishAsync(VirtualDeviceEvent.ActionFired("stranger", state), CancellationToken.None);
        await FlushAsync(h);

        States(h, "stranger").Select(OnlineOf).Should().Equal(true);
    }

    [Fact]
    public async Task A_state_change_without_a_state_publishes_nothing()
    {
        await using var h = await EstablishedAsync();

        await h.Bus.PublishAsync(new VirtualDeviceEvent("device.stateChanged", null, "no-state", null, null, DateTimeOffset.UtcNow), CancellationToken.None);
        await FlushAsync(h);

        States(h, "no-state").Should().BeEmpty();
    }

    [Fact]
    public async Task An_availability_change_publishes_the_current_state_with_the_stored_availability()
    {
        await using var h = await EstablishedAsync();
        var device = h.Store.Create(Switch("flaky", online: false));

        await h.Bus.PublishAsync(VirtualDeviceEvent.AvailabilityChanged(device), CancellationToken.None);
        await FlushAsync(h);

        States(h, "flaky").Select(OnlineOf).Should().Equal(false);
    }

    [Fact]
    public async Task An_availability_change_of_an_unknown_device_publishes_nothing()
    {
        await using var h = await EstablishedAsync();

        await h.Bus.PublishAsync(new VirtualDeviceEvent("device.availabilityChanged", null, "nobody", null, true, DateTimeOffset.UtcNow), CancellationToken.None);
        await FlushAsync(h);

        States(h, "nobody").Should().BeEmpty();
    }

    [Fact]
    public async Task A_deleted_device_is_published_as_a_discovery_marked_deleted()
    {
        await using var h = await EstablishedAsync();

        await h.Bus.PublishAsync(VirtualDeviceEvent.DeviceDeleted("gone"), CancellationToken.None);
        await FlushAsync(h);

        var message = Discovered(h, "gone").Should().ContainSingle().Subject;
        ((JsonElement)message.Metadata![VirtualDeviceSessionContract.DeletedMetadataKey]).GetBoolean().Should().BeTrue();
        States(h, "gone").Should().BeEmpty();
    }

    [Fact]
    public async Task An_event_of_an_unknown_type_publishes_nothing_and_does_not_stop_the_translation()
    {
        await using var h = await EstablishedAsync();

        await h.Bus.PublishAsync(new VirtualDeviceEvent("device.unheard-of", null, "odd", null, null, DateTimeOffset.UtcNow), CancellationToken.None);
        await FlushAsync(h);

        Discovered(h, "odd").Should().BeEmpty();
        States(h, "odd").Should().BeEmpty();
    }
}
