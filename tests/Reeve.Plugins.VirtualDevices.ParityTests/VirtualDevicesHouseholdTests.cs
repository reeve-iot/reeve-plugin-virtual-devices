using System.Text.Json;
using AwesomeAssertions;
using Reeve.Adapters.Protocol;
using Reeve.Contracts.Devices.Canonical;
using Reeve.PluginAbstractions;
using Reeve.PluginAbstractions.Cameras;
using Reeve.PluginAuthoring.TestKit;
using Reeve.Plugins.VirtualDevices.ParityTests.SessionPlane;
using Xunit;

namespace Reeve.Plugins.VirtualDevices.ParityTests;

public sealed class VirtualDevicesHouseholdTests
{
    private sealed class FixedHost(string? host) : IWorkloadEndpointResolver
    {
        public Task<string?> TryResolveWorkloadHostAsync(string workloadId, CancellationToken cancellationToken = default) =>
            Task.FromResult(workloadId == "simulator" ? host : null);
    }

    private static async Task<(VirtualDevicesPlugin Plugin, RecordingDeviceEventSink Sink)> NewPluginAsync(string? workloadHost = "sim-host")
    {
        var host = new FakePluginHostServices();
        host.With<IWorkloadCommandSender>(new FakeWorkloadCommandSender());
        host.With<IWorkloadEndpointResolver>(new FixedHost(workloadHost));
        var plugin = new VirtualDevicesPlugin(Guid.NewGuid(), new Dictionary<string, string>(), host);
        await plugin.StartAsync(CancellationToken.None);
        return (plugin, host.DeviceEventSink);
    }

    private static string Dto(string sourceId, string deviceType, object state, object? features = null, bool online = true) =>
        JsonSerializer.Serialize(new
        {
            sourceId, friendlyName = sourceId, deviceType, online, state, features, tags = Array.Empty<string>(),
            createdAtUtc = "2026-01-01T00:00:00Z", updatedAtUtc = "2026-01-01T00:00:00Z",
        });

    private static Task Discover(VirtualDevicesPlugin plugin, string sourceId, string deviceType, object state, object? features = null, bool online = true) =>
        plugin.IngestDiscoveredDeviceAsync(SessionWire.Discovery(sourceId, Dto(sourceId, deviceType, state, features, online)));

    [Fact]
    public async Task An_offline_state_frame_reports_the_device_unavailable_and_writes_no_state()
    {
        var (plugin, sink) = await NewPluginAsync();
        await Discover(plugin, "lamp", "light", new { on = true, brightness = 40 });
        sink.CanonicalStateChanges.Should().ContainSingle();

        await plugin.IngestDeviceStateAsync(SessionWire.State("lamp", ("on", true), ("online", false)));

        var change = sink.AvailabilityChanges.Should().ContainSingle().Subject;
        change.DeviceSourceId.Should().Be("lamp");
        change.Online.Should().BeFalse();
        sink.CanonicalStateChanges.Should().ContainSingle("an offline frame must not write state, which would mark the device online again");
    }

    [Fact]
    public async Task A_device_discovered_offline_is_marked_unavailable_and_its_state_is_not_written()
    {
        var (plugin, sink) = await NewPluginAsync();

        await Discover(plugin, "lamp", "light", new { on = false, brightness = 0 }, online: false);

        sink.Discovered.Should().ContainSingle();
        sink.AvailabilityChanges.Should().ContainSingle().Which.Online.Should().BeFalse();
        sink.CanonicalStateChanges.Should().BeEmpty("a state write is buffered and implies online, so it would undo the offline report");
    }

    [Fact]
    public async Task An_online_frame_is_state_and_never_an_availability_call()
    {
        var (plugin, sink) = await NewPluginAsync();
        await Discover(plugin, "lamp", "light", new { on = true });

        await plugin.IngestDeviceStateAsync(SessionWire.State("lamp", ("on", false), ("online", true)));

        sink.AvailabilityChanges.Should().BeEmpty();
        sink.CanonicalStateChanges.Should().HaveCount(2);
    }

    [Fact]
    public async Task A_camera_is_discovered_as_one_and_reports_its_pan_exactly()
    {
        var (plugin, sink) = await NewPluginAsync();

        await Discover(plugin, "door-cam", "Camera", new { stream_state = "idle", motion = false, pan = 274.96062992125985, tilt = -12.5, zoom = 30, ptz_preset = "Door" },
            new { ptz_preset = new { values = new[] { "Door", "Garden" } } });

        var discovered = sink.Discovered.Should().ContainSingle().Which.Should().BeOfType<DiscoveredCameraDevice>().Subject;
        discovered.Pan.Should().NotBeNull();
        discovered.Tilt.Should().NotBeNull();
        discovered.PtzPreset!.AllowedValues.Should().Equal("Door", "Garden");
        var camera = sink.CanonicalStateChanges.Should().ContainSingle().Which.State.Should().BeOfType<CameraDevice>().Subject;
        camera.Pan.Should().Be(274.96062992125985);
        camera.StreamState.Should().Be(CameraStreamStateTokens.Idle);
        camera.Zoom.Should().Be(30);
    }

    [Fact]
    public async Task A_camera_without_ptz_declares_no_ptz_capability()
    {
        var (plugin, sink) = await NewPluginAsync();

        await Discover(plugin, "plain-cam", "camera", new { stream_state = "idle" });

        var discovered = sink.Discovered.Should().ContainSingle().Which.Should().BeOfType<DiscoveredCameraDevice>().Subject;
        discovered.Pan.Should().BeNull();
        discovered.Tilt.Should().BeNull();
    }

    [Fact]
    public async Task A_camera_serves_a_still_from_the_simulator_workload_and_a_negotiation_that_never_answers()
    {
        var (plugin, _) = await NewPluginAsync();
        await Discover(plugin, "door-cam", "Camera", new { stream_state = "idle" });
        await Discover(plugin, "lamp", "Light", new { on = true });

        var origin = await plugin.GetMediaOriginAsync("door-cam");
        origin!.ResolveSnapshotUri()!.AbsoluteUri.Should().Be("http://sim-host:5179/media/door-cam/snapshot.jpg");
        origin.SupportsMse.Should().BeFalse();
        (await plugin.GetMediaOriginAsync("lamp")).Should().BeNull("only a camera has media");

        (await plugin.CanNegotiateAsync("door-cam")).Should().BeTrue();
        (await plugin.CanNegotiateAsync("lamp")).Should().BeFalse();
        var signals = new RecordingSink();
        var opening = await plugin.OpenWebRtcSessionAsync("door-cam", new CameraWebRtcSessionOptions(), signals);
        await opening.Session!.SendAsync(new CameraSignal(CameraSignalKind.Offer, Sdp: "offer"));
        await opening.Session.DisposeAsync();
        signals.Raised.Should().BeEmpty("the session never answers, so a viewer waits for as long as it likes");
        (await plugin.OpenWebRtcSessionAsync("lamp", new CameraWebRtcSessionOptions(), signals)).Session.Should().BeNull();
    }

    [Fact]
    public async Task A_camera_has_no_media_when_the_workload_cannot_be_resolved()
    {
        var (plugin, _) = await NewPluginAsync(workloadHost: null);
        await Discover(plugin, "door-cam", "Camera", new { stream_state = "idle" });

        (await plugin.GetMediaOriginAsync("door-cam")).Should().BeNull();
    }

    private sealed class RecordingSink : ICameraSignalSink
    {
        public List<CameraSignal> Raised { get; } = [];

        public ValueTask RaiseAsync(CameraSignal signal, CancellationToken cancellationToken = default)
        {
            Raised.Add(signal);
            return ValueTask.CompletedTask;
        }
    }

    private static readonly object VacuumFeatures = new { areas = new object[] { new { id = 1, name = "Kitchen" }, new { id = 2, name = "Hall" }, new { id = 11001 } } };

    [Fact]
    public async Task A_vacuum_offers_its_rooms_and_an_unnamed_one_is_addressed_by_its_id()
    {
        var (plugin, sink) = await NewPluginAsync();

        await Discover(plugin, "vac", "Vacuum", new { activity = "docked", selected_areas = new[] { "Kitchen", "Area 11001", "Garage" }, current_area = "Hall" }, VacuumFeatures);

        var vacuum = sink.Discovered.Should().ContainSingle().Which.Should().BeOfType<DiscoveredVacuumDevice>().Subject;
        vacuum.SelectedAreas!.AllowedValues.Should().Equal("Kitchen", "Hall", "Area 11001");
        vacuum.SelectedAreas.Options!.Select(o => o.SourceId).Should().Equal("1", "2", "11001");
        vacuum.CurrentArea!.IsControllable.Should().BeFalse();
        var state = sink.CanonicalStateChanges.Should().ContainSingle().Which.State.Should().BeOfType<VacuumDevice>().Subject;
        state.SelectedAreas.Should().Equal("Kitchen", "Area 11001");
        state.CurrentArea.Should().Be("Hall");
    }

    [Fact]
    public async Task A_vacuum_that_has_not_reported_a_selection_reports_none_rather_than_the_whole_home()
    {
        var (plugin, sink) = await NewPluginAsync();

        await Discover(plugin, "vac", "Vacuum", new { activity = "docked" }, VacuumFeatures);

        sink.CanonicalStateChanges.Single().State.Should().BeOfType<VacuumDevice>().Which.SelectedAreas.Should().BeNull();
    }

    [Fact]
    public async Task A_vacuum_with_no_configured_rooms_offers_no_room_picker()
    {
        var (plugin, sink) = await NewPluginAsync();

        await Discover(plugin, "vac", "Vacuum", new { activity = "docked" });

        var vacuum = sink.Discovered.Single().Should().BeOfType<DiscoveredVacuumDevice>().Subject;
        vacuum.SelectedAreas.Should().BeNull();
        vacuum.CurrentArea.Should().BeNull();
    }

    [Fact]
    public async Task A_vacuum_whose_rooms_repeat_a_name_is_refused_with_no_discovery()
    {
        var (plugin, sink) = await NewPluginAsync();

        await Discover(plugin, "vac", "Vacuum", new { activity = "docked" },
            new { areas = new object[] { new { id = 1, name = "Kitchen" }, new { id = 2, name = "Kitchen" } } });

        sink.Discovered.Should().BeEmpty();
    }

    [Fact]
    public async Task A_vacuum_whose_rooms_repeat_an_id_is_refused_with_no_discovery()
    {
        var (plugin, sink) = await NewPluginAsync();

        await Discover(plugin, "vac", "Vacuum", new { activity = "docked" },
            new { areas = new object[] { new { id = 1, name = "Kitchen" }, new { id = 1, name = "Hall" } } });

        sink.Discovered.Should().BeEmpty();
    }

    [Fact]
    public async Task A_vacuum_with_the_most_rooms_allowed_is_discovered()
    {
        var (plugin, sink) = await NewPluginAsync();
        var areas = Enumerable.Range(1, VirtualDeviceMapper.MaxVacuumAreas).Select(i => new { id = i }).ToArray();

        await Discover(plugin, "vac", "Vacuum", new { activity = "docked" }, new { areas });

        sink.Discovered.Should().ContainSingle().Which.Should().BeOfType<DiscoveredVacuumDevice>();
    }

    [Fact]
    public async Task A_vacuum_with_too_many_rooms_is_refused_quickly()
    {
        var (plugin, sink) = await NewPluginAsync();
        var areas = Enumerable.Range(1, 40_000).Select(i => new { id = i }).ToArray();
        var clock = System.Diagnostics.Stopwatch.StartNew();

        await Discover(plugin, "vac", "Vacuum", new { activity = "docked" }, new { areas });

        sink.Discovered.Should().BeEmpty();
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2), "the plugin runs in the host process and must not spend seconds on one frame");
    }

    [Fact]
    public void Selecting_rooms_sends_their_names_as_the_selection()
    {
        var command = DeviceCommand.Single(DeviceType.Vacuum, DeviceCommandValue.TokenSet("vacuum.selectedAreas", ["Kitchen", "Area 11001"]));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("selected_areas").WhoseValue.Should().BeEquivalentTo(new[] { "Kitchen", "Area 11001" });
    }

    public static TheoryData<string, IReadOnlyList<string>, string> SelectedAreaSets => new()
    {
        { "list", new List<string> { "Kitchen", "Area 11001" }, "[\"Kitchen\",\"Area 11001\"]" },
        { "array", new[] { "Kitchen" }, "[\"Kitchen\"]" },
        { "empty list", new List<string>(), "[]" },
        { "collection expression", [.. new List<string> { "Hall" }.Select(a => a)], "[\"Hall\"]" },
    };

    [Theory]
    [MemberData(nameof(SelectedAreaSets))]
    public void Selecting_rooms_serializes_whatever_list_the_host_supplies(string kind, IReadOnlyList<string> areas, string expected)
    {
        var command = DeviceCommand.Single(DeviceType.Vacuum, DeviceCommandValue.TokenSet("vacuum.selectedAreas", areas));

        var json = VirtualDevicesCommandTranslator.BuildSetCommandPayload("vac", command);

        using var envelope = JsonDocument.Parse(json);
        envelope.RootElement.GetRawText().Should().Contain("\"selected_areas\":" + expected, kind);
    }

    [Fact]
    public void Scalar_commands_serialize_through_the_set_payload()
    {
        var light = DeviceCommand.Single(DeviceType.Light, DeviceCommandValue.Toggle("light.isOn", true));
        var climate = DeviceCommand.Single(DeviceType.Climate, DeviceCommandValue.Number("climate.heatingSetpoint", 21.5));
        var vacuum = DeviceCommand.Single(DeviceType.Vacuum, DeviceCommandValue.OpenEnum("vacuum.fanSpeed", "turbo"));

        VirtualDevicesCommandTranslator.BuildSetCommandPayload("l", light).Should().Contain("true");
        VirtualDevicesCommandTranslator.BuildSetCommandPayload("c", climate).Should().Contain("21.5");
        VirtualDevicesCommandTranslator.BuildSetCommandPayload("v", vacuum).Should().Contain("turbo");
    }

    [Fact]
    public async Task An_outlet_setting_with_no_value_is_offered_as_a_control_and_reads_as_unset()
    {
        var (plugin, sink) = await NewPluginAsync();

        await Discover(plugin, "plug", "Outlet", new { state = "ON", power = 12.5, power_on_behavior = (string?)null, indicator_mode = (string?)null });

        var outlet = sink.Discovered.Single().Should().BeOfType<DiscoveredOutletDevice>().Subject;
        outlet.PowerOnBehavior!.IsControllable.Should().BeTrue();
        outlet.IndicatorMode!.AllowedValues.Should().NotBeEmpty();
        var state = sink.CanonicalStateChanges.Single().State.Should().BeOfType<OutletDevice>().Subject;
        state.PowerOnBehavior.Should().BeNull();
        state.IndicatorMode.Should().BeNull();
    }

    [Fact]
    public void An_outlet_setting_is_written_under_its_vendor_key()
    {
        var command = new DeviceCommand(DeviceType.Outlet,
        [
            DeviceCommandValue.Enum("outlet.powerOnBehavior", PowerOnBehaviorTokens.Previous),
            DeviceCommandValue.OpenEnum("outlet.indicatorMode", "off/on"),
            DeviceCommandValue.Enum("outlet.childLock", ChildLockTokens.Locked),
        ]);

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().Contain("power_on_behavior", "previous").And.Contain("indicator_mode", "off/on").And.Contain("child_lock", "LOCK");
    }

    [Fact]
    public async Task Channels_declared_unlabelled_reach_the_host_with_blank_labels()
    {
        var (plugin, sink) = await NewPluginAsync();

        await Discover(plugin, "wall", "Switch", new { state = "ON", state_l2 = "OFF" }, new { channels = new { labels = new[] { "", "" }, unlabelled = true } });

        sink.Discovered.Single().Should().BeOfType<DiscoveredSwitchDevice>().Which.Channels.Select(c => c.Name).Should().Equal("", "");
    }

    [Fact]
    public async Task A_coordinator_is_typed_at_discovery_and_its_state_takes_the_raw_path()
    {
        var (plugin, sink) = await NewPluginAsync();

        await Discover(plugin, "coordinator", "Coordinator", new { software_build_id = "20240710", network_address = "0x0000" });

        sink.Discovered.Single().Should().BeOfType<DiscoveredCoordinatorDevice>();
        sink.CanonicalStateChanges.Should().BeEmpty();
        sink.StateChanges.Should().ContainSingle();
    }

    [Fact]
    public async Task A_coordinators_features_honour_the_definitions_state_key()
    {
        var (plugin, sink) = await NewPluginAsync();

        await Discover(plugin, "coordinator", "Coordinator", new { build = "20240710" },
            new { software_build_id = new { stateKey = "build" } });

        var coordinator = sink.Discovered.Single().Should().BeOfType<DiscoveredCoordinatorDevice>().Subject;
        coordinator.FirmwareVersion!.StateKey.Should().Be("build");
        coordinator.NetworkAddress.Should().BeNull("a coordinator that reports no address advertises none");
    }

    [Fact]
    public async Task Long_floats_and_a_raw_off_mode_reach_the_canonical_state_untouched()
    {
        var (plugin, sink) = await NewPluginAsync();

        await Discover(plugin, "ac", "Climate", new { local_temperature = 22.607999999999997, target_temperature = 24, mode = "off", current_humidity = 44.30000000000001 },
            new { mode = new { values = new[] { "off", "cool", "heat" } } });

        var ac = sink.CanonicalStateChanges.Single().State.Should().BeOfType<ClimateDevice>().Subject;
        ac.CurrentTemperature.Should().Be(22.607999999999997);
        ac.CurrentHumidity.Should().Be(44.30000000000001);
        ac.Mode.Should().Be(ClimateModeTokens.SystemOff);
    }
}
