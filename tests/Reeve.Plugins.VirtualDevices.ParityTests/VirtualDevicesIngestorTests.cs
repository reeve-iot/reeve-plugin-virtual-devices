using AwesomeAssertions;
using Reeve.Adapters.Protocol;
using Reeve.PluginAbstractions;
using Reeve.PluginAuthoring.TestKit;
using Reeve.Plugins.VirtualDevices;
using Xunit;

using CanonicalNs = Reeve.Contracts.Devices.Canonical;

namespace Reeve.Plugins.VirtualDevices.ParityTests.SessionPlane;

public sealed class VirtualDevicesIngestorTests
{
    private static async Task<(VirtualDevicesPlugin Plugin, RecordingDeviceEventSink Sink, FakeWorkloadCommandSender Sender)> NewPluginAsync()
    {
        var host = new FakePluginHostServices();
        var sender = new FakeWorkloadCommandSender();
        host.With<IWorkloadCommandSender>(sender);
        var plugin = new VirtualDevicesPlugin(Guid.NewGuid(), new Dictionary<string, string>(), host);
        await plugin.StartAsync(CancellationToken.None);
        return (plugin, host.DeviceEventSink, sender);
    }

    [Fact]
    public async Task IngestDiscoveredDevice_FullDto_EmitsMappedTypedDevice_AndPushesEmbeddedState()
    {
        var (plugin, sink, _) = await NewPluginAsync();
        var dtoJson = SessionWire.FullDtoJson("virtual-light-1", "Living Room Lamp", "light", new { on = true, brightness = 70 });

        await plugin.IngestDiscoveredDeviceAsync(SessionWire.Discovery("virtual-light-1", dtoJson));

        var discovered = sink.Discovered.Should().ContainSingle().Subject
            .Should().BeOfType<DiscoveredLightDevice>().Subject;
        discovered.SourceId.Should().Be("virtual-light-1", "ExternalId == dto.sourceId");

        var stateChange = sink.CanonicalStateChanges.Should().ContainSingle().Subject;
        stateChange.DeviceSourceId.Should().Be("virtual-light-1");
        var light = stateChange.State.Should().BeOfType<CanonicalNs.LightDevice>().Subject;
        light.IsOn.Should().BeTrue("the embedded state {{on:true}} drove the pushed canonical light");
        light.Brightness.Should().Be(70);

        sink.AvailabilityChanges.Should().BeEmpty("a discovery frame without online:false reports no availability");
    }

    [Fact]
    public async Task Redescribe_UsesLatestConfigurationAndIgnoresStateChannelCount()
    {
        var (plugin, _, _) = await NewPluginAsync();
        await plugin.IngestDiscoveredDeviceAsync(SessionWire.Discovery("virtual-switch-1", SwitchDto(["Desk", "Shelf"], new { state = "ON" })));
        await plugin.IngestDiscoveredDeviceAsync(SessionWire.Discovery("virtual-switch-1", SwitchDto(["Desk", "Shelf", "Lamp"], new { state = "ON" })));

        plugin.SupportsRedescribe.Should().BeTrue();
        var result = await plugin.RedescribeDeviceAsync("virtual-switch-1", new RedescribeOptions(), CancellationToken.None);
        var described = result.Should().BeOfType<RedescribeResult.Described>().Subject;
        var mapped = described.Devices.Should().ContainSingle().Subject.Should().BeOfType<DiscoveredSwitchDevice>().Subject;
        mapped.Channels.Select(c => c.Index).Should().Equal(0, 1, 2);
        mapped.Channels.Select(c => c.StateKey).Should().Equal("state", "state_l2", "state_l3");
    }

    [Fact]
    public async Task Blank_channel_label_keeps_its_configured_slot()
    {
        var (plugin, sink, _) = await NewPluginAsync();
        await plugin.IngestDiscoveredDeviceAsync(SessionWire.Discovery("virtual-switch-1", SwitchDto(["Desk", "", "Lamp"], new { state = "ON" })));

        var mapped = sink.Discovered.Should().ContainSingle().Subject.Should().BeOfType<DiscoveredSwitchDevice>().Subject;
        mapped.Channels.Select(c => c.Index).Should().Equal(0, 1, 2);
        mapped.Channels.Select(c => c.StateKey).Should().Equal("state", "state_l2", "state_l3");
        mapped.Channels.Select(c => c.Name).Should().Equal("Desk", "Channel 2", "Lamp");
    }

    [Fact]
    public async Task Redescribe_returns_NotOwner_on_remote_replica()
    {
        var (plugin, _, sender) = await NewPluginAsync();
        sender.Ownership = WorkloadSessionOwnership.Remote;
        var result = await plugin.RedescribeDeviceAsync("virtual-switch-1", new RedescribeOptions(), CancellationToken.None);
        result.Should().BeOfType<RedescribeResult.NotOwner>();
    }

    [Fact]
    public async Task Redescribe_unknown_source_returns_NotSupported()
    {
        var (plugin, _, sender) = await NewPluginAsync();
        sender.Ownership = WorkloadSessionOwnership.Local;
        var result = await plugin.RedescribeDeviceAsync("missing", new RedescribeOptions(), CancellationToken.None);
        result.Should().BeOfType<RedescribeResult.NotSupported>();
    }

    [Fact]
    public async Task Deleted_device_is_removed_from_redescribe_cache()
    {
        var (plugin, _, sender) = await NewPluginAsync();
        sender.Ownership = WorkloadSessionOwnership.Local;
        await plugin.IngestDiscoveredDeviceAsync(SessionWire.Discovery("virtual-switch-1", SwitchDto(["Desk"], new { state = "ON" })));
        await plugin.IngestDiscoveredDeviceAsync(new DiscoveredDeviceMessage("virtual-switch-1", Vendor: "VirtualDevices",
            Metadata: new Dictionary<string, object> { [VirtualDevicesSessionContract.DeletedMetadataKey] = System.Text.Json.JsonSerializer.SerializeToElement(true) }));

        var result = await plugin.RedescribeDeviceAsync("virtual-switch-1", new RedescribeOptions(), CancellationToken.None);
        result.Should().BeOfType<RedescribeResult.NotSupported>();
    }

    [Fact]
    public async Task Configuration_change_emits_a_second_host_discovery()
    {
        var (plugin, sink, _) = await NewPluginAsync();
        await plugin.IngestDiscoveredDeviceAsync(SessionWire.Discovery("virtual-switch-1", SwitchDto(["Desk"], new { state = "ON" })));
        await plugin.IngestDiscoveredDeviceAsync(SessionWire.Discovery("virtual-switch-1", SwitchDto(["Desk", "Lamp"], new { state = "ON" })));

        sink.Discovered.Should().HaveCount(2);
        sink.Discovered.Last().Should().BeOfType<DiscoveredSwitchDevice>().Which.Channels.Should().HaveCount(2);
    }

    [Fact]
    public async Task Extra_state_channel_key_does_not_add_a_configured_channel()
    {
        var (plugin, sink, _) = await NewPluginAsync();
        await plugin.IngestDiscoveredDeviceAsync(SessionWire.Discovery("virtual-switch-1", SwitchDto(["Desk", "Lamp"], new { state = "ON" })));
        await plugin.IngestDeviceStateAsync(SessionWire.State("virtual-switch-1", ("state", "ON"), ("state_l2", "OFF"), ("state_l3", "ON")));

        sink.Discovered.Should().ContainSingle().Which.Should().BeOfType<DiscoveredSwitchDevice>().Which.Channels.Should().HaveCount(2);
        sink.CanonicalStateChanges.Last().State.Should().BeOfType<CanonicalNs.SwitchDevice>().Which.Channels.Should().HaveCount(2);
    }

    [Fact]
    public async Task Outlet_configuration_maps_configured_channels()
    {
        var (plugin, sink, _) = await NewPluginAsync();
        var dto = System.Text.Json.JsonSerializer.Serialize(new
        {
            sourceId = "outlet-1", friendlyName = "Outlet", deviceType = "outlet", online = true,
            state = new { state = "ON" }, features = new { channels = new { labels = new[] { "Desk", "Lamp" } } },
            room = (string?)null, tags = Array.Empty<string>(), metadata = (object?)null,
            createdAtUtc = "2026-01-01T00:00:00Z", updatedAtUtc = "2026-01-01T00:00:00Z", recentCommands = Array.Empty<object>()
        });
        await plugin.IngestDiscoveredDeviceAsync(SessionWire.Discovery("outlet-1", dto));

        sink.Discovered.Should().ContainSingle().Which.Should().BeOfType<DiscoveredOutletDevice>().Which.Channels.Should().HaveCount(2);
    }

    private static string SwitchDto(string[] labels, object state) => System.Text.Json.JsonSerializer.Serialize(new
    {
        sourceId = "virtual-switch-1", friendlyName = "Switch", deviceType = "switch", online = true,
        state, features = new { channels = new { labels } }, room = (string?)null, tags = Array.Empty<string>(),
        metadata = (object?)null, createdAtUtc = "2026-01-01T00:00:00Z", updatedAtUtc = "2026-01-01T00:00:00Z",
        recentCommands = Array.Empty<object>()
    });

    public static IEnumerable<object[]> MalformedDiscoveries()
    {
        yield return new object[] { SessionWire.DiscoveryWithMetadata("m1", null) };
        yield return new object[] { SessionWire.DiscoveryWithMetadata("m2", new Dictionary<string, object> { ["other"] = "x" }) };
        yield return new object[] { SessionWire.Discovery("m3", "{ this is not json") };
        yield return new object[] { SessionWire.Discovery("m4", """{"sourceId":"only-source","state":{"on":true}}""") };
        yield return new object[] { SessionWire.Discovery("m5", """{"deviceType":"light","state":{"on":true}}""") };
    }

    [Theory]
    [MemberData(nameof(MalformedDiscoveries))]
    public async Task IngestDiscoveredDevice_Malformed_NeverThrows_AndEmitsNothing(DiscoveredDeviceMessage message)
    {
        var (plugin, sink, _) = await NewPluginAsync();

        var act = async () => await plugin.IngestDiscoveredDeviceAsync(message);

        await act.Should().NotThrowAsync("a single malformed discovery frame must never tear down the session");
        sink.Discovered.Should().BeEmpty("a malformed discovery frame is skipped — no device is emitted");
        sink.CanonicalStateChanges.Should().BeEmpty();
        sink.StateChanges.Should().BeEmpty();
        sink.AvailabilityChanges.Should().BeEmpty();
    }

    [Fact]
    public async Task IngestDiscoveredDevice_UnmappableDeviceType_NeverThrows_YieldsNoTypedDevice()
    {
        var (plugin, sink, _) = await NewPluginAsync();
        var dtoJson = SessionWire.FullDtoJson("virtual-mystery-1", "Mystery", "teleporter", new { foo = 1 });

        var act = async () => await plugin.IngestDiscoveredDeviceAsync(SessionWire.Discovery("virtual-mystery-1", dtoJson));

        await act.Should().NotThrowAsync("an unmappable device type must never throw");
        sink.Discovered.Should().NotBeEmpty().And.OnlyContain(d => d is DiscoveredUnknownDevice,
            "an unmappable type is never surfaced as a fabricated typed device — only the honest Unknown");
        sink.CanonicalStateChanges.Should().BeEmpty("an Unknown device produces no canonical typed state");
    }

    public static IEnumerable<object[]> MappableDiscoveriesWithNoStateObject()
    {
        yield return new object[] { "virtual-light-3", """{"sourceId":"virtual-light-3","friendlyName":"Hall Lamp","deviceType":"light"}""" };
        yield return new object[] { "virtual-light-4", """{"sourceId":"virtual-light-4","friendlyName":"Nook Lamp","deviceType":"light","state":null}""" };
    }

    [Theory]
    [MemberData(nameof(MappableDiscoveriesWithNoStateObject))]
    public async Task IngestDiscoveredDevice_MappableType_NoStateObject_EmitsDiscovery_WithoutStatePush_NeverThrows(
        string sourceId, string dtoJson)
    {
        var (plugin, sink, _) = await NewPluginAsync();

        var act = async () => await plugin.IngestDiscoveredDeviceAsync(SessionWire.Discovery(sourceId, dtoJson));

        await act.Should().NotThrowAsync("a discovery frame with no `state` object must never throw");

        sink.Discovered.Should().ContainSingle()
            .Which.Should().BeOfType<DiscoveredLightDevice>("a no-state frame is still classified + discovered");

        sink.CanonicalStateChanges.Should().BeEmpty("no `state` object ⇒ the embedded-state push is cleanly skipped");
        sink.StateChanges.Should().BeEmpty("a non-object state is not routed through the raw fallback either");
        sink.AvailabilityChanges.Should().BeEmpty("a frame without a state reports no availability");
    }

    [Fact]
    public async Task IngestDeviceState_WithOnlineKey_ParsesCanonically_WithoutTreatingOnlineAsCapability()
    {
        var (plugin, sink, _) = await NewPluginAsync();
        var dtoJson = SessionWire.FullDtoJson("virtual-light-1", "Living Room Lamp", "light", new { on = true, brightness = 70 });
        await plugin.IngestDiscoveredDeviceAsync(SessionWire.Discovery("virtual-light-1", dtoJson));

        var canonicalBefore = sink.CanonicalStateChanges.Count;

        await plugin.IngestDeviceStateAsync(SessionWire.State("virtual-light-1", ("on", false), ("brightness", 40), ("online", true)));

        sink.CanonicalStateChanges.Should().HaveCount(canonicalBefore + 1, "the state frame produced one more canonical push");
        var change = sink.CanonicalStateChanges.Last();
        change.DeviceSourceId.Should().Be("virtual-light-1");
        var light = change.State.Should().BeOfType<CanonicalNs.LightDevice>().Subject;
        light.IsOn.Should().BeFalse("the `online` key did not break parsing — on:false was read correctly");
        light.Brightness.Should().Be(40);

        change.RawVendorPayload.Should().Contain("online", "the online bool rides in the raw JSON unchanged");

                sink.AvailabilityChanges.Should().BeEmpty("an online frame is state, never an availability call");
    }

    [Fact]
    public async Task IngestDeviceState_RegistryMiss_TakesRawPath_NeverThrows()
    {
        var (plugin, sink, _) = await NewPluginAsync();

        var act = async () => await plugin.IngestDeviceStateAsync(SessionWire.State("never-seen", ("on", true)));

        await act.Should().NotThrowAsync("an unknown-source state frame must never throw");
        sink.StateChanges.Should().ContainSingle(s => s.DeviceSourceId == "never-seen",
            "a registry miss routes through the raw fallback — the message is never dropped");
        sink.CanonicalStateChanges.Should().BeEmpty("no discovery, so no typed canonical state");
    }

    [Fact]
    public async Task IngestDeviceState_BlankExternalId_Skips_NeverThrows()
    {
        var (plugin, sink, _) = await NewPluginAsync();

        var act = async () => await plugin.IngestDeviceStateAsync(SessionWire.State("", ("on", true)));

        await act.Should().NotThrowAsync("a state frame with no ExternalId must never throw");
        sink.StateChanges.Should().BeEmpty("a blank ExternalId frame is skipped");
        sink.CanonicalStateChanges.Should().BeEmpty();
    }

    [Fact]
    public async Task FullDtoShape_WithDeviceType_IsMappedToTypedDevice()
    {
        var (plugin, sink, _) = await NewPluginAsync();
        var dtoJson = SessionWire.FullDtoJson("virtual-switch-1", "Kitchen Switch", "switch", new { state = "ON" });

        await plugin.IngestDiscoveredDeviceAsync(SessionWire.Discovery("virtual-switch-1", dtoJson));

        sink.Discovered.Should().ContainSingle()
            .Which.Should().BeOfType<DiscoveredSwitchDevice>("the plugin keys discovery on `deviceType`");
    }

    [Fact]
    public async Task TypeAndCapabilitiesWithoutDeviceType_YieldsNoTypedDevice()
    {
        var (plugin, sink, _) = await NewPluginAsync();
        const string untypedShape = """{"sourceId":"virtual-x-1","type":"light","capabilities":["light.isOn"],"state":{"on":true}}""";

        await plugin.IngestDiscoveredDeviceAsync(SessionWire.Discovery("virtual-x-1", untypedShape));

        sink.Discovered.Should().BeEmpty("without `deviceType` the plugin cannot classify the device — it is skipped");
        sink.CanonicalStateChanges.Should().BeEmpty();
    }

}
