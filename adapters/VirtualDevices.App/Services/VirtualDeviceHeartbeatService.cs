using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using VirtualDevices.App.Models;

namespace VirtualDevices.App.Services;

public sealed class VirtualDeviceHeartbeatService(
    VirtualDeviceStore store,
    VirtualDeviceEventBus events,
    TimeSpan interval,
    ILogger<VirtualDeviceHeartbeatService> logger,
    TimeProvider? timeProvider = null) : BackgroundService
{
    private const string DriftTag = "drift";
    public const string SilentTag = "silent";
    public const string MainsTag = "mains";
    public const string DriftLevelsMetadataKey = "driftLevels";
    public const double MainsBaseLoadWatts = 50;

    private const string PowerKey = "power";
    private const string EnergyKey = "energy";
    private const string VoltageKey = "voltage";
    private const string CurrentKey = "current";
    private const string SwitchKey = "state";
    private const string LevelField = "level";
    private const string WrittenField = "written";
    private const double ReversionRate = 0.1;
    private const int CurrentDecimals = 3;
    private const int EnergyDecimals = 9;
    private const double WattHoursPerKilowattHour = 1000;

    private sealed record DriftRule(double Step, double Min, double Max, bool Relative = false, int Decimals = 1);

    private sealed class Anchor(double level, double written)
    {
        public double Level { get; set; } = level;
        public double Written { get; set; } = written;
    }

    private sealed class Levels(Dictionary<string, Anchor> anchors, bool persistable)
    {
        public Dictionary<string, Anchor> Anchors { get; } = anchors;
        public bool Persistable { get; } = persistable;
        public bool Changed { get; set; }
    }

    private static readonly IReadOnlyDictionary<string, DriftRule> DriftRules = new Dictionary<string, DriftRule>(StringComparer.Ordinal)
    {
        ["temperature"] = new(0.2, -10, 40),
        ["local_temperature"] = new(0.2, 5, 35),
        ["humidity"] = new(1, 20, 85),
        ["current_humidity"] = new(1, 20, 85),
        ["pressure"] = new(0.3, 980, 1040),
        ["co2"] = new(20, 400, 1600),
        ["voc"] = new(5, 0, 500),
        ["pm1"] = new(0.5, 0, 100),
        ["pm25"] = new(1, 0, 150),
        ["pm10"] = new(1, 0, 200),
        ["noise"] = new(2, 20, 85),
        ["illuminance"] = new(0.1, 0, 80000, Relative: true),
        ["uv_index"] = new(0.2, 0, 12),
        ["soil_moisture"] = new(1, 0, 100),
        [PowerKey] = new(0.05, 0, 5000, Relative: true),
        [VoltageKey] = new(0.5, 210, 245),
        [CurrentKey] = new(0.05, 0, 32, Relative: true, Decimals: CurrentDecimals),
    };

    private readonly TimeProvider time = timeProvider ?? TimeProvider.System;
    private readonly Random random = new();
    private PeriodicTimer? timer;
    private long lastBeat;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        timer = new PeriodicTimer(interval, time);
        lastBeat = time.GetTimestamp();
        return base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Virtual device heartbeat every {Seconds}s.", interval.TotalSeconds);
        }
        using var beats = timer ?? throw new InvalidOperationException("The heartbeat runs only through StartAsync.");
        while (await beats.WaitForNextTickAsync(stoppingToken))
        {
            var elapsed = time.GetElapsedTime(lastBeat);
            lastBeat = time.GetTimestamp();
            await BeatAsync(elapsed, stoppingToken);
        }
    }

    private async Task BeatAsync(TimeSpan elapsed, CancellationToken stoppingToken)
    {
        var all = store.GetAll();
        var meteredWattsBehindMains = 0.0;
        foreach (var listed in all.Where(IsLive).OrderBy(IsMains))
        {
            var mainsFloor = IsMains(listed) ? meteredWattsBehindMains + MainsBaseLoadWatts : (double?)null;
            var meteredWatts = 0.0;
            if (!store.TryEvolve(listed.SourceId, device => Live(device, elapsed, mainsFloor, out meteredWatts), out var current) ||
                !IsLive(current))
            {
                continue;
            }

            if (mainsFloor is null)
            {
                meteredWattsBehindMains += meteredWatts;
            }

            await events.PublishAsync(VirtualDeviceEvent.StateChanged(current), stoppingToken);
        }
    }

    private static bool IsLive(VirtualDeviceDto device) => device.Online && !HasTag(device, SilentTag);

    private static bool IsMains(VirtualDeviceDto device) => HasTag(device, MainsTag);

    private static bool HasTag(VirtualDeviceDto device, string tag) =>
        device.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase);

    private VirtualDeviceDto? Live(VirtualDeviceDto device, TimeSpan elapsed, double? mainsFloor, out double meteredWatts)
    {
        meteredWatts = 0;
        var state = device.State;
        if (!IsLive(device) || !HasTag(device, DriftTag) || state.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var levels = PersistedLevels(device.Metadata);
        var derivesCurrent = IsNumber(state, PowerKey) && IsNumber(state, VoltageKey);
        levels.Changed |= derivesCurrent && levels.Anchors.Remove(CurrentKey);

        var next = Drift(state, levels, derivesCurrent);
        HoldAtMainsFloor(next, levels, mainsFloor);
        if (derivesCurrent)
        {
            DeriveCurrent(state, next);
        }

        meteredWatts = CountEnergy(state, next, elapsed);
        return next.Count == 0 ? null : Rewritten(device, next, levels);
    }

    private Dictionary<string, double> Drift(JsonElement state, Levels levels, bool derivesCurrent)
    {
        var switchedOff = state.TryGetProperty(SwitchKey, out var switchState) &&
            switchState.ValueKind == JsonValueKind.String &&
            string.Equals(switchState.GetString(), "OFF", StringComparison.OrdinalIgnoreCase);
        var next = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var property in state.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.Number ||
                !DriftRules.TryGetValue(property.Name, out var rule) ||
                (property.Name == CurrentKey && derivesCurrent))
            {
                continue;
            }

            var value = property.Value.GetDouble();
            var heldOff = property.Name == PowerKey && switchedOff;
            next[property.Name] = !rule.Relative
                ? Walk(value, rule)
                : heldOff
                    ? Hold(levels, AnchorFor(levels, property.Name, value, relevel: false), 0)
                    : Revert(levels, AnchorFor(levels, property.Name, value, relevel: true), value, rule);
        }

        return next;
    }

    private static void HoldAtMainsFloor(Dictionary<string, double> next, Levels levels, double? mainsFloor)
    {
        if (next.TryGetValue(PowerKey, out var watts) && mainsFloor is { } floor && watts < floor)
        {
            next[PowerKey] = Hold(levels, levels.Anchors[PowerKey], Math.Round(floor, 1, MidpointRounding.AwayFromZero));
        }
    }

    private static void DeriveCurrent(JsonElement state, Dictionary<string, double> next)
    {
        if (IsNumber(state, CurrentKey) &&
            next.TryGetValue(PowerKey, out var watts) &&
            next.TryGetValue(VoltageKey, out var volts) && volts > 0)
        {
            next[CurrentKey] = Math.Round(watts / volts, CurrentDecimals);
        }
    }

    private static double CountEnergy(JsonElement state, Dictionary<string, double> next, TimeSpan elapsed)
    {
        if (!next.TryGetValue(PowerKey, out var watts) || !IsNumber(state, EnergyKey))
        {
            return 0;
        }

        var counter = state.GetProperty(EnergyKey).GetDouble();
        var kilowattHours = watts * elapsed.TotalHours / WattHoursPerKilowattHour;
        next[EnergyKey] = Math.Max(counter, Math.Round(counter + kilowattHours, EnergyDecimals));
        return watts;
    }

    private static VirtualDeviceDto Rewritten(VirtualDeviceDto device, Dictionary<string, double> next, Levels levels)
    {
        var stateNode = JsonNode.Parse(device.State.GetRawText())!.AsObject();
        foreach (var (key, value) in next)
        {
            stateNode[key] = value;
        }

        return device with
        {
            State = JsonSerializer.SerializeToElement(stateNode, VirtualJsonContext.Default.JsonObject),
            Metadata = WithLevels(device.Metadata, levels),
        };
    }

    private static bool IsNumber(JsonElement state, string key) =>
        state.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number;

    private double Walk(double value, DriftRule rule)
    {
        var step = (random.NextDouble() * 2 - 1) * rule.Step;
        return Math.Round(Math.Clamp(value + step, rule.Min, rule.Max), rule.Decimals);
    }

    private double Revert(Levels levels, Anchor anchor, double value, DriftRule rule)
    {
        var from = value == 0 && anchor.Level > 0 ? anchor.Level : value;
        var noise = (random.NextDouble() * 2 - 1) * rule.Step * anchor.Level;
        var reverted = from + ReversionRate * (anchor.Level - from) + noise;
        return Hold(levels, anchor, Math.Round(Math.Clamp(reverted, rule.Min, rule.Max), rule.Decimals));
    }

    private static double Hold(Levels levels, Anchor anchor, double written)
    {
        levels.Changed |= anchor.Written != written;
        anchor.Written = written;
        return written;
    }

    private static Anchor AnchorFor(Levels levels, string key, double value, bool relevel)
    {
        if (!levels.Anchors.TryGetValue(key, out var anchor))
        {
            levels.Anchors[key] = anchor = new Anchor(value, value);
            levels.Changed = true;
        }
        else if (relevel && anchor.Written != value)
        {
            anchor.Level = value;
            anchor.Written = value;
            levels.Changed = true;
        }

        return anchor;
    }

    private static Levels PersistedLevels(JsonElement? metadata)
    {
        var anchors = new Dictionary<string, Anchor>(StringComparer.Ordinal);
        var persistable = metadata is null or { ValueKind: JsonValueKind.Object or JsonValueKind.Null or JsonValueKind.Undefined };
        if (metadata is { ValueKind: JsonValueKind.Object } meta &&
            meta.TryGetProperty(DriftLevelsMetadataKey, out var stored) &&
            stored.ValueKind == JsonValueKind.Object)
        {
            foreach (var entry in stored.EnumerateObject())
            {
                if (entry.Value.ValueKind == JsonValueKind.Object &&
                    IsNumber(entry.Value, LevelField) && IsNumber(entry.Value, WrittenField))
                {
                    anchors[entry.Name] = new Anchor(entry.Value.GetProperty(LevelField).GetDouble(), entry.Value.GetProperty(WrittenField).GetDouble());
                }
            }
        }

        return new Levels(anchors, persistable);
    }

    private static JsonElement? WithLevels(JsonElement? metadata, Levels levels)
    {
        if (!levels.Persistable || !levels.Changed)
        {
            return metadata;
        }

        var root = metadata is { ValueKind: JsonValueKind.Object } meta
            ? JsonNode.Parse(meta.GetRawText())!.AsObject()
            : new JsonObject();
        var stored = new JsonObject();
        foreach (var (key, anchor) in levels.Anchors)
        {
            stored[key] = new JsonObject { [LevelField] = anchor.Level, [WrittenField] = anchor.Written };
        }

        root[DriftLevelsMetadataKey] = stored;
        return JsonSerializer.SerializeToElement(root, VirtualJsonContext.Default.JsonObject);
    }
}
