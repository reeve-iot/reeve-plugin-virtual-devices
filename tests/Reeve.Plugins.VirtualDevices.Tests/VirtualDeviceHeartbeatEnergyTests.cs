using System.Text.Json;
using System.Threading.Channels;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using VirtualDevices.App.Models;
using VirtualDevices.App.Services;
using Xunit;

namespace Reeve.Plugins.VirtualDevices.Tests;

public sealed class VirtualDeviceHeartbeatEnergyTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private const double EnergyTolerance = 1e-6;

    private static VirtualDeviceUpsertRequest Meter(string id, string type, object state, params string[] tags) => new(
        id, id, type, Online: true, JsonSerializer.SerializeToElement(state), null, null, tags, null);

    private static VirtualDeviceUpsertRequest Plug(string id, double watts, double kilowattHours, string power = "ON") =>
        Meter(id, "Outlet", new { state = power, power = watts, voltage = 230.0, current = 0.0, energy = kilowattHours }, "drift");

    private static VirtualDeviceUpsertRequest Mains(double watts, double kilowattHours) =>
        Meter("mains", "Sensor", new { power = watts, energy = kilowattHours, voltage = 230.0, current = 0.0 }, "drift", "mains");

    private static double KilowattHours(double watts, TimeSpan elapsed) => watts * elapsed.TotalHours / 1000;

    [Fact]
    public async Task Each_beat_adds_the_published_power_times_the_elapsed_interval_to_the_energy_counter()
    {
        await using var sim = Simulation.Start(Plug("tv", 1000, 12.45));
        var previous = 12.45;

        for (var beat = 0; beat < 30; beat++)
        {
            var state = (await sim.BeatAsync())["tv"];
            var energy = state.GetProperty("energy").GetDouble();
            energy.Should().BeApproximately(previous + KilowattHours(state.GetProperty("power").GetDouble(), Interval), EnergyTolerance);
            energy.Should().BeGreaterThan(previous);
            previous = energy;
        }
    }

    [Fact]
    public async Task A_late_beat_integrates_the_time_that_actually_elapsed()
    {
        await using var sim = Simulation.Start(Plug("tv", 600, 0));
        var first = (await sim.BeatAsync())["tv"];

        sim.Clock.Advance(TimeSpan.FromSeconds(30));
        var late = (await sim.BeatAsync())["tv"];

        late.GetProperty("energy").GetDouble().Should().BeApproximately(
            first.GetProperty("energy").GetDouble() + KilowattHours(late.GetProperty("power").GetDouble(), Interval + TimeSpan.FromSeconds(30)),
            EnergyTolerance);
    }

    [Fact]
    public async Task Power_reverts_to_its_level_instead_of_decaying_over_a_long_run()
    {
        await using var sim = Simulation.Start(Plug("coffee", 3.4, 4.2), Plug("tv", 87.3, 12.45));

        JsonElement coffee = default, tv = default;
        for (var beat = 0; beat < 3000; beat++)
        {
            var states = await sim.BeatAsync();
            coffee = states["coffee"];
            tv = states["tv"];
            tv.GetProperty("power").GetDouble().Should().BeInRange(87.3 * 0.6, 87.3 * 1.4);
        }

        coffee.GetProperty("power").GetDouble().Should().BeInRange(3.4 * 0.6, 3.4 * 1.4);
        coffee.GetProperty("current").GetDouble().Should().BeGreaterThan(0, "a small plug draws a small but non-zero current");
        tv.GetProperty("energy").GetDouble().Should().BeGreaterThan(12.45 + KilowattHours(87.3 * 0.6, Interval * 3000));
    }

    [Fact]
    public async Task A_switched_off_outlet_reports_no_power_and_its_counter_holds_until_it_is_back_on()
    {
        await using var sim = Simulation.Start(Plug("heater", 2000, 50, power: "OFF"));

        var off = (await sim.BeatAsync())["heater"];
        off.GetProperty("power").GetDouble().Should().Be(0);
        off.GetProperty("current").GetDouble().Should().Be(0);
        (await sim.BeatAsync())["heater"].GetProperty("energy").GetDouble().Should().Be(50);

        sim.Store.PatchState("heater", JsonSerializer.SerializeToElement(new { state = "ON" }), out _).Should().BeTrue();
        var on = (await sim.BeatAsync())["heater"];

        on.GetProperty("power").GetDouble().Should().BeInRange(2000 * 0.9, 2000 * 1.1, "it resumes at its level, not from zero");
        on.GetProperty("energy").GetDouble().Should().BeApproximately(50 + KilowattHours(on.GetProperty("power").GetDouble(), Interval), EnergyTolerance);
    }

    [Fact]
    public async Task The_mains_meter_draws_and_counts_at_least_what_the_meters_behind_it_do()
    {
        await using var sim = Simulation.Start(Mains(3, 284.5), Plug("tv", 500, 10), Plug("oven", 1800, 20), Plug("lamp", 40, 1, power: "OFF"));
        var before = new Dictionary<string, double> { ["mains"] = 284.5, ["tv"] = 10, ["oven"] = 20, ["lamp"] = 1 };

        for (var beat = 0; beat < 50; beat++)
        {
            var states = await sim.BeatAsync();
            var behind = new[] { "tv", "oven", "lamp" };

            var behindWatts = behind.Sum(id => states[id].GetProperty("power").GetDouble());
            states["mains"].GetProperty("power").GetDouble().Should().BeGreaterThanOrEqualTo(behindWatts + VirtualDeviceHeartbeatService.MainsBaseLoadWatts - 0.05);

            var behindGrowth = behind.Sum(id => states[id].GetProperty("energy").GetDouble() - before[id]);
            var mainsGrowth = states["mains"].GetProperty("energy").GetDouble() - before["mains"];
            mainsGrowth.Should().BeGreaterThan(behindGrowth);

            foreach (var (id, state) in states)
            {
                before[id] = state.GetProperty("energy").GetDouble();
            }
        }
    }

    [Fact]
    public async Task A_restarted_heartbeat_continues_the_stored_counter_and_counts_only_time_since_it_started()
    {
        var store = new VirtualDeviceStore();
        store.Create(Plug("tv", 1000, 0));

        double stopped;
        await using (var first = Simulation.Start(store))
        {
            await first.BeatAsync();
            stopped = (await first.BeatAsync())["tv"].GetProperty("energy").GetDouble();
        }

        stopped.Should().BeGreaterThan(0);
        await using var second = Simulation.Start(store);
        var resumed = (await second.BeatAsync())["tv"];

        resumed.GetProperty("energy").GetDouble().Should().BeApproximately(
            stopped + KilowattHours(resumed.GetProperty("power").GetDouble(), Interval), EnergyTolerance);
    }

    [Fact]
    public async Task An_outlet_switched_off_across_a_restart_resumes_at_its_level()
    {
        var path = Path.Combine(Path.GetTempPath(), "vd-heartbeat-" + Guid.NewGuid().ToString("N"), "devices.json");
        var persistence = new VirtualDeviceFilePersistence(path, NullLogger<VirtualDeviceFilePersistence>.Instance);
        try
        {
            var before = new VirtualDeviceStore();
            before.Create(Plug("heater", 2000, 50));
            await using (var first = Simulation.Start(before))
            {
                await first.BeatAsync();
                SwitchTo(before, "OFF");
                (await first.BeatAsync())["heater"].GetProperty("power").GetDouble().Should().Be(0);
            }

            await persistence.SaveAsync(before, CancellationToken.None);
            var restored = new VirtualDeviceStore();
            persistence.LoadInto(restored);

            await using var second = Simulation.Start(restored);
            (await second.BeatAsync())["heater"].GetProperty("power").GetDouble().Should().Be(0);
            SwitchTo(restored, "ON");

            (await second.BeatAsync())["heater"].GetProperty("power").GetDouble().Should().BeInRange(2000 * 0.9, 2000 * 1.1);
        }
        finally
        {
            if (Directory.Exists(Path.GetDirectoryName(path)))
            {
                Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Importing_a_scenario_saved_while_an_outlet_was_off_keeps_its_level()
    {
        await using var sim = Simulation.Start(Plug("heater", 2000, 50));
        await sim.BeatAsync();
        SwitchTo(sim.Store, "OFF");
        await sim.BeatAsync();
        var exported = sim.Store.GetAll();

        SwitchTo(sim.Store, "ON");
        await sim.BeatAsync();
        sim.Store.Reset();
        sim.Store.Import(exported);
        await sim.BeatAsync();
        SwitchTo(sim.Store, "ON");

        (await sim.BeatAsync())["heater"].GetProperty("power").GetDouble().Should().BeInRange(2000 * 0.9, 2000 * 1.1);
    }

    [Fact]
    public async Task Zero_power_written_together_with_off_is_not_a_new_level()
    {
        await using var sim = Simulation.Start(Plug("heater", 2000, 50));
        await sim.BeatAsync();

        sim.Store.PatchState("heater", JsonSerializer.SerializeToElement(new { state = "OFF", power = 0.0 }), out _).Should().BeTrue();
        await sim.BeatAsync();
        SwitchTo(sim.Store, "ON");

        (await sim.BeatAsync())["heater"].GetProperty("power").GetDouble().Should().BeInRange(2000 * 0.9, 2000 * 1.1);
    }

    private static void SwitchTo(VirtualDeviceStore store, string switchState) =>
        store.PatchState("heater", JsonSerializer.SerializeToElement(new { state = switchState }), out _).Should().BeTrue();

    [Fact]
    public async Task A_power_written_after_a_restart_before_the_first_beat_becomes_the_new_level()
    {
        var store = new VirtualDeviceStore();
        store.Create(Plug("tv", 2000, 0));
        await using (var first = Simulation.Start(store))
        {
            await first.BeatAsync();
        }

        await using var second = Simulation.Start(store);
        store.PatchState("tv", JsonSerializer.SerializeToElement(new { power = 500.0 }), out _).Should().BeTrue();

        for (var beat = 0; beat < 50; beat++)
        {
            (await second.BeatAsync())["tv"].GetProperty("power").GetDouble().Should().BeInRange(500 * 0.6, 500 * 1.4);
        }
    }

    [Fact]
    public async Task The_mains_meter_returns_to_its_own_level_once_the_load_behind_it_goes()
    {
        await using var sim = Simulation.Start(Mains(1000, 0), Plug("oven", 3000, 0));
        (await sim.BeatAsync())["mains"].GetProperty("power").GetDouble().Should().BeGreaterThan(2800);

        sim.Store.PatchState("oven", JsonSerializer.SerializeToElement(new { state = "OFF" }), out _).Should().BeTrue();
        JsonElement mains = default;
        for (var beat = 0; beat < 60; beat++)
        {
            mains = (await sim.BeatAsync())["mains"];
        }

        mains.GetProperty("power").GetDouble().Should().BeInRange(1000 * 0.6, 1000 * 1.4, "the floor is a hold, not a new level");
    }

    [Fact]
    public async Task A_power_written_from_outside_becomes_the_new_level()
    {
        await using var sim = Simulation.Start(Plug("tv", 2000, 0));
        await sim.BeatAsync();

        sim.Store.PatchState("tv", JsonSerializer.SerializeToElement(new { power = 500.0 }), out _).Should().BeTrue();

        for (var beat = 0; beat < 100; beat++)
        {
            (await sim.BeatAsync())["tv"].GetProperty("power").GetDouble().Should().BeInRange(500 * 0.6, 500 * 1.4);
        }
    }

    [Fact]
    public async Task A_meter_without_the_drift_tag_keeps_its_state_exactly()
    {
        var fixture = Meter("fixture", "Outlet", new { state = "ON", power = 87.3, voltage = 231.2, current = 0.38, energy = 12.45 });
        await using var sim = Simulation.Start(fixture);
        var original = sim.Store.GetAll().Single().State.GetRawText();

        for (var beat = 0; beat < 5; beat++)
        {
            (await sim.BeatAsync())["fixture"].GetRawText().Should().Be(original);
        }
    }

    [Fact]
    public async Task A_drift_device_without_a_numeric_rule_key_is_republished_unchanged()
    {
        var bare = new { battery = 80, label = "x", nested = new { temperature = 20.0 } };
        await using var sim = Simulation.Start(Meter("bare", "Sensor", bare, "drift"));

        var beat = await sim.BeatAsync();

        beat["bare"].GetRawText().Should().Be(JsonSerializer.Serialize(bare));
        sim.Store.TryGet("bare", out var stored).Should().BeTrue();
        stored!.Metadata.Should().BeNull();
    }

    [Fact]
    public async Task A_drift_device_whose_state_is_not_an_object_is_republished_unchanged()
    {
        await using var sim = Simulation.Start(Meter("list", "Sensor", new[] { 1.0, 2.0 }, "drift"));

        var beat = await sim.BeatAsync();

        beat["list"].GetRawText().Should().Be("[1,2]");
    }

    [Fact]
    public async Task A_device_with_metadata_that_is_not_an_object_drifts_without_storing_levels()
    {
        var store = new VirtualDeviceStore();
        store.Create(Plug("tv", 1000, 1) with { Metadata = JsonSerializer.SerializeToElement(new[] { "keep", "me" }) });
        await using var sim = Simulation.Start(store);

        await sim.BeatAsync();
        await sim.BeatAsync();

        store.TryGet("tv", out var tv).Should().BeTrue();
        tv!.Metadata!.Value.GetRawText().Should().Be("""["keep","me"]""");
    }

    [Fact]
    public async Task A_drift_device_keeps_its_other_metadata_when_it_stores_its_levels()
    {
        var store = new VirtualDeviceStore();
        store.Create(Plug("tv", 1000, 1) with { Metadata = JsonSerializer.SerializeToElement(new { owner = "demo" }) });
        await using var sim = Simulation.Start(store);

        await sim.BeatAsync();

        store.TryGet("tv", out var tv).Should().BeTrue();
        tv!.Metadata!.Value.GetProperty("owner").GetString().Should().Be("demo");
        var levels = tv.Metadata.Value.GetProperty(VirtualDeviceHeartbeatService.DriftLevelsMetadataKey);
        levels.GetProperty("power").GetProperty("level").GetDouble().Should().Be(1000);
        levels.GetProperty("power").GetProperty("written").GetDouble().Should().NotBe(0);
        levels.TryGetProperty("current", out _).Should().BeFalse("current is derived from power and voltage, so it has no level");
    }

    private sealed class Simulation : IAsyncDisposable
    {
        private readonly VirtualDeviceEventBus bus = new();
        private readonly ChannelReader<VirtualDeviceEvent> reader;
        private readonly VirtualDeviceHeartbeatService heartbeat;
        private readonly int liveDevices;

        private Simulation(VirtualDeviceStore store)
        {
            Store = store;
            liveDevices = store.GetAll().Count;
            reader = bus.Subscribe();
            heartbeat = new VirtualDeviceHeartbeatService(store, bus, Interval, NullLogger<VirtualDeviceHeartbeatService>.Instance, Clock);
        }

        public FakeTimeProvider Clock { get; } = new();

        public VirtualDeviceStore Store { get; }

        public static Simulation Start(params VirtualDeviceUpsertRequest[] devices)
        {
            var store = new VirtualDeviceStore();
            foreach (var device in devices)
            {
                store.Create(device);
            }

            return Start(store);
        }

        public static Simulation Start(VirtualDeviceStore store)
        {
            var simulation = new Simulation(store);
            simulation.heartbeat.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
            return simulation;
        }

        public async Task<Dictionary<string, JsonElement>> BeatAsync()
        {
            Clock.Advance(Interval);
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var states = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            while (states.Count < liveDevices)
            {
                await reader.WaitToReadAsync(deadline.Token);
                while (reader.TryRead(out var evt))
                {
                    states[evt.SourceId!] = evt.State!.Value;
                }
            }

            return states;
        }

        public async ValueTask DisposeAsync()
        {
            await heartbeat.StopAsync(CancellationToken.None);
            heartbeat.Dispose();
            bus.Unsubscribe(reader);
        }
    }
}
