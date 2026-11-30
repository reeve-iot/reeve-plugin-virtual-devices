using System.Text.Json;
using AwesomeAssertions;
using VirtualDevices.App.Services;

namespace VirtualDevices.App.SessionTests;

public sealed class SnapshotTests
{
    [Fact]
    public async Task BuildSnapshot_EmitsOneDiscoveryAndOneStatePerDevice()
    {
        var store = new VirtualDeviceStore();
        store.Import(VirtualDeviceSeeds.Create());
        var worker = WorkerFactory.Create(store, new VirtualDeviceEventBus());
        var expectedCount = store.GetAll().Count;

        var snapshot = await worker.BuildSnapshotAsync(CancellationToken.None);

        snapshot.Devices.Should().HaveCount(expectedCount);
        snapshot.States.Should().HaveCount(expectedCount);

        var discoveredIds = snapshot.Devices.Select(d => d.ExternalId).ToHashSet(StringComparer.Ordinal);
        var stateIds = snapshot.States.Select(s => s.ExternalId).ToHashSet(StringComparer.Ordinal);
        var storeIds = store.GetAll().Select(d => d.SourceId).ToHashSet(StringComparer.Ordinal);
        discoveredIds.Should().BeEquivalentTo(storeIds, "every device is announced");
        stateIds.Should().BeEquivalentTo(storeIds, "every device carries a state");
    }

    [Fact]
    public async Task Discovery_CarriesFullDeviceJson_UnderTheReservedMetadataKey()
    {
        var store = new VirtualDeviceStore();
        store.Import(VirtualDeviceSeeds.Create());
        var worker = WorkerFactory.Create(store, new VirtualDeviceEventBus());

        var snapshot = await worker.BuildSnapshotAsync(CancellationToken.None);

        var lamp = snapshot.Devices.Single(d => d.ExternalId == "living-room-floor-lamp");
        lamp.Vendor.Should().Be("VirtualDevices");
        lamp.Metadata.Should().ContainKey(VirtualDeviceSessionContract.DiscoveryMetadataKey);

        var raw = lamp.Metadata![VirtualDeviceSessionContract.DiscoveryMetadataKey].Should().BeOfType<string>().Subject;
        using var doc = JsonDocument.Parse(raw);
        doc.RootElement.GetProperty("sourceId").GetString().Should().Be("living-room-floor-lamp");
        doc.RootElement.GetProperty("deviceType").GetString().Should().Be("Light");
        doc.RootElement.GetProperty("state").GetProperty("brightness").GetInt32().Should().Be(30);
    }

    [Fact]
    public async Task Discovery_PayloadMatchesDocumentedFullDtoShape_NotTypeOrCapabilities()
    {
        var store = new VirtualDeviceStore();
        store.Import(VirtualDeviceSeeds.Create());
        var worker = WorkerFactory.Create(store, new VirtualDeviceEventBus());

        var snapshot = await worker.BuildSnapshotAsync(CancellationToken.None);

        var lamp = snapshot.Devices.Single(d => d.ExternalId == "living-room-floor-lamp");
        var raw = lamp.Metadata![VirtualDeviceSessionContract.DiscoveryMetadataKey].Should().BeOfType<string>().Subject;
        using var doc = JsonDocument.Parse(raw);
        var root = doc.RootElement;

        var keys = root.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        keys.Should().BeEquivalentTo(new[]
        {
            "sourceId", "friendlyName", "deviceType", "online", "state", "features", "room",
            "tags", "metadata", "createdAtUtc", "updatedAtUtc", "recentCommands"
        }, "the payload is the full VirtualDeviceDto serialized camelCase");

        root.TryGetProperty("type", out _).Should().BeFalse("the documented key is `deviceType`, not `type`");
        root.TryGetProperty("capabilities", out _).Should().BeFalse("there is no `capabilities` field in the payload");
    }

    [Fact]
    public async Task State_CarriesOnlineTelemetryKey()
    {
        var store = new VirtualDeviceStore();
        store.Import(VirtualDeviceSeeds.Create());
        var worker = WorkerFactory.Create(store, new VirtualDeviceEventBus());

        var snapshot = await worker.BuildSnapshotAsync(CancellationToken.None);

        snapshot.States.Should().NotBeEmpty().And.OnlyContain(s => s.Telemetry.ContainsKey("online"),
            "availability is encoded as the reserved `online` telemetry key");

        var lamp = snapshot.States.Single(s => s.ExternalId == "living-room-floor-lamp");
        lamp.Telemetry["online"].Should().Be(true);
    }
}
