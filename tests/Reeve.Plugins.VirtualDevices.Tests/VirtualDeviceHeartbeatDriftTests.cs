using System.Text.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using VirtualDevices.App.Models;
using VirtualDevices.App.Services;
using Xunit;

namespace Reeve.Plugins.VirtualDevices.Tests;

public sealed partial class VirtualDeviceHeartbeatDriftTests
{
    private const string InitialState =
        """{"temperature":21.55,"humidity":"high","power":87.37,"current":0,"illuminance":54321.98,"voltage":300.123,"battery":77.77,"pm25":-3.33,"name":"x","nested":{"temperature":99.99},"flag":true}""";

    private static readonly Dictionary<string, (double Min, double Max)> DriftedKeys = new(StringComparer.Ordinal)
    {
        ["temperature"] = (-10, 40),
        ["power"] = (0, 5000),
        ["current"] = (0, 32),
        ["illuminance"] = (0, 80000),
        ["voltage"] = (210, 245),
        ["pm25"] = (0, 150),
    };

    [Fact]
    public async Task Drift_rewrites_only_the_numeric_rule_keys_rounded_and_clamped_on_every_tick()
    {
        using var initialDoc = JsonDocument.Parse(InitialState);
        var initial = initialDoc.RootElement.Clone();
        var store = new VirtualDeviceStore();
        store.Create(new VirtualDeviceUpsertRequest("drifter", "Drifter", "Sensor", true, initial, null, null, ["drift"], null));
        var bus = new VirtualDeviceEventBus();
        var reader = bus.Subscribe();
        using var heartbeat = new VirtualDeviceHeartbeatService(store, bus, TimeSpan.FromMilliseconds(5), NullLogger<VirtualDeviceHeartbeatService>.Instance);

        await heartbeat.StartAsync(CancellationToken.None);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var states = new List<JsonElement>();
        while (states.Count < 60)
        {
            await reader.WaitToReadAsync(deadline.Token);
            while (reader.TryRead(out var evt)) states.Add(evt.State!.Value);
        }
        await heartbeat.StopAsync(CancellationToken.None);

        var initialKeys = initial.EnumerateObject().Select(p => p.Name).ToArray();
        foreach (var state in states)
        {
            state.EnumerateObject().Select(p => p.Name).Should().Equal(initialKeys, "a drift patch adds no key and keeps the order");
            foreach (var property in state.EnumerateObject())
            {
                if (DriftedKeys.TryGetValue(property.Name, out var range))
                {
                    var rounding = property.Name == "current" ? ThreeDecimals() : OneDecimal();
                    property.Value.GetRawText().Should().MatchRegex(rounding.ToString(), $"{property.Name} is rewritten rounded");
                    property.Value.GetDouble().Should().BeInRange(range.Min, range.Max, $"{property.Name} stays inside its rule");
                }
                else
                {
                    property.Value.GetRawText().Should().Be(initial.GetProperty(property.Name).GetRawText(),
                        $"{property.Name} is not a numeric drift-rule key, so the patch leaves it alone");
                }
            }
        }

        foreach (var state in states)
        {
            var expected = Math.Round(state.GetProperty("power").GetDouble() / state.GetProperty("voltage").GetDouble(), 3);
            state.GetProperty("current").GetDouble().Should().Be(expected, "current follows power over voltage");
        }
    }

    [GeneratedRegex(@"^-?\d+(\.\d)?$")]
    private static partial Regex OneDecimal();

    [GeneratedRegex(@"^-?\d+(\.\d{1,3})?$")]
    private static partial Regex ThreeDecimals();
}
