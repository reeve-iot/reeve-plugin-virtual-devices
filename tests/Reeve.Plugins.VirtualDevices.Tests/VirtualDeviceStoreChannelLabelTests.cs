using System.Text.Json;
using AwesomeAssertions;
using VirtualDevices.App.Models;
using VirtualDevices.App.Services;
using Xunit;

namespace Reeve.Plugins.VirtualDevices.Tests;

public sealed class VirtualDeviceStoreChannelLabelTests
{
    [Fact]
    public void Import_labels_multi_gang_state_keys_without_replacing_user_labels()
    {
        var store = new VirtualDeviceStore();
        var state = JsonSerializer.SerializeToElement(new { state = "ON", state_l2 = "OFF", state_l3 = "ON" });
        var unlabelled = new VirtualDeviceDto("multi-gang", "Multi-gang", "Switch", true, state, null, null, [], null,
            DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, []);

        var labelled = store.Import([unlabelled]).Single();
        labelled.Features!.Value.GetProperty("channels").GetProperty("labels").GetArrayLength().Should().Be(3);
        var importedAgain = store.Import([labelled]).Single();
        importedAgain.Features!.Value.GetProperty("channels").GetProperty("labels").GetArrayLength().Should().Be(3);

        var userLabels = JsonSerializer.SerializeToElement(new { channels = new { labels = new[] { "Desk", "", "Lamp" } } });
        var customized = store.Import([unlabelled with { Features = userLabels }]).Single();
        customized.Features!.Value.GetProperty("channels").GetProperty("labels")[0].GetString().Should().Be("Desk");

        var partialLabels = JsonSerializer.SerializeToElement(new { channels = new { labels = new[] { "Desk" } } });
        var padded = store.Import([unlabelled with { Features = partialLabels }]).Single();
        var paddedLabels = padded.Features!.Value.GetProperty("channels").GetProperty("labels");
        paddedLabels.GetArrayLength().Should().Be(3);
        paddedLabels[0].GetString().Should().Be("Desk");
        paddedLabels[1].GetString().Should().Be("Channel 2");
        paddedLabels[2].GetString().Should().Be("Channel 3");
    }

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value);
}
