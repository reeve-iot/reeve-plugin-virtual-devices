using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using VirtualDevices.App.Models;
using VirtualDevices.App.Services;
using Xunit;

namespace Reeve.Plugins.VirtualDevices.Tests;

public sealed class VirtualDeviceHeartbeatSilentTests
{
    private static VirtualDeviceUpsertRequest Outlet(string id, params string[] tags) => new(
        id, id, "Outlet", Online: true, JsonSerializer.SerializeToElement(new { state = "ON" }), null, null, tags, null);

    [Fact]
    public async Task The_heartbeat_republishes_every_online_device_except_a_silent_one()
    {
        var store = new VirtualDeviceStore();
        store.Create(Outlet("quiet", "silent"));
        store.Create(Outlet("loud"));
        store.Create(Outlet("off") with { Online = false });
        var bus = new VirtualDeviceEventBus();
        var reader = bus.Subscribe();
        using var heartbeat = new VirtualDeviceHeartbeatService(store, bus, TimeSpan.FromMilliseconds(20), NullLogger<VirtualDeviceHeartbeatService>.Instance);

        await heartbeat.StartAsync(CancellationToken.None);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var seen = new List<string?>();
        while (seen.Count < 6)
        {
            await reader.WaitToReadAsync(deadline.Token);
            while (reader.TryRead(out var evt)) seen.Add(evt.SourceId);
        }
        await heartbeat.StopAsync(CancellationToken.None);

        seen.Should().NotBeEmpty().And.OnlyContain(id => id == "loud");
    }
}
