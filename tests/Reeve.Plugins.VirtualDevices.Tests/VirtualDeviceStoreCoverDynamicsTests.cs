using System.Text.Json;
using AwesomeAssertions;
using VirtualDevices.App.Models;
using VirtualDevices.App.Services;
using Xunit;

namespace Reeve.Plugins.VirtualDevices.Tests;

public sealed class VirtualDeviceStoreCoverDynamicsTests
{
    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value);

    private static VirtualDeviceStore NewCoverStore(int position, string state, out string sourceId)
    {
        var store = new VirtualDeviceStore();
        var created = store.Create(new VirtualDeviceUpsertRequest(
            SourceId: "cover-1",
            FriendlyName: "Test Cover",
            DeviceType: "Cover",
            Online: true,
            State: Json(new { position, state, moving = false }),
            Features: null, Room: null, Tags: null, Metadata: null));
        sourceId = created.SourceId;
        return store;
    }

    [Fact]
    public void Open_command_drives_position_to_fully_open()
    {
        var store = NewCoverStore(position: 0, state: "STOP", out var id);

        store.RecordCommand(id, new VirtualDeviceCommandRequest("set_cover_state", Json(new { state = "OPEN" }), null), out var device)
            .Should().BeTrue();

        device.State.GetProperty("position").GetInt32().Should().Be(100, "OPEN moves the cover fully open");
        device.State.GetProperty("state").GetString().Should().Be("OPEN");
        device.State.GetProperty("moving").GetBoolean().Should().BeFalse("the command settles motion");
    }

    [Fact]
    public void Close_command_drives_position_to_fully_closed()
    {
        var store = NewCoverStore(position: 100, state: "OPEN", out var id);

        store.RecordCommand(id, new VirtualDeviceCommandRequest("set_cover_state", Json(new { state = "CLOSE" }), null), out var device)
            .Should().BeTrue();

        device.State.GetProperty("position").GetInt32().Should().Be(0);
        device.State.GetProperty("state").GetString().Should().Be("CLOSE");
    }

    [Fact]
    public void Stop_command_holds_the_current_position()
    {
        var store = NewCoverStore(position: 42, state: "OPEN", out var id);

        store.RecordCommand(id, new VirtualDeviceCommandRequest("set_cover_state", Json(new { state = "STOP" }), null), out var device)
            .Should().BeTrue();

        device.State.GetProperty("position").GetInt32().Should().Be(42, "STOP does not move the cover");
        device.State.GetProperty("moving").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public void Position_command_via_state_patch_derives_the_open_state_token()
    {
        var store = NewCoverStore(position: 0, state: "CLOSE", out var id);

        store.PatchState(id, Json(new { position = 60 }), out var device).Should().BeTrue();

        device.State.GetProperty("position").GetInt32().Should().Be(60);
        device.State.GetProperty("state").GetString().Should().Be("OPEN", "a non-zero position means the cover is open");
    }

    [Fact]
    public void Position_command_to_zero_derives_the_closed_state_token()
    {
        var store = NewCoverStore(position: 80, state: "OPEN", out var id);

        store.PatchState(id, Json(new { position = 0 }), out var device).Should().BeTrue();

        device.State.GetProperty("state").GetString().Should().Be("CLOSE");
    }

    [Fact]
    public void Tilt_only_command_does_not_touch_position_or_state()
    {
        var store = NewCoverStore(position: 50, state: "OPEN", out var id);

        store.RecordCommand(id, new VirtualDeviceCommandRequest("set_tilt", Json(new { tilt = 30 }), null), out var device)
            .Should().BeTrue();

        device.State.GetProperty("position").GetInt32().Should().Be(50, "a tilt command must not move the cover");
        device.State.GetProperty("state").GetString().Should().Be("OPEN");
        device.State.GetProperty("tilt").GetInt32().Should().Be(30);
    }

    [Fact]
    public void Non_cover_device_state_is_passed_through_unchanged()
    {
        var store = new VirtualDeviceStore();
        var created = store.Create(new VirtualDeviceUpsertRequest(
            "light-1", "Test Light", "Light", true, Json(new { on = false, brightness = 50 }),
            null, null, null, null));

        store.RecordCommand(created.SourceId, new VirtualDeviceCommandRequest("turn_on", Json(new { on = true }), null), out var device)
            .Should().BeTrue();

        device.State.GetProperty("on").GetBoolean().Should().BeTrue();
        device.State.TryGetProperty("position", out _).Should().BeFalse("cover dynamics must not leak onto a Light");
    }
}
