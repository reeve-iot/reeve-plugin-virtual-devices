using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using VirtualDevices.App.Models;

namespace VirtualDevices.App.Services;

public sealed class VirtualDeviceStore
{
    private const string StateKey = "state";
    private const string PositionKey = "position";
    private const string BatteryKey = "battery";

    private readonly ConcurrentDictionary<string, VirtualDeviceDto> devices = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock gate = new();

    public IReadOnlyCollection<VirtualDeviceDto> GetAll() =>
        devices.Values.OrderBy(d => d.SourceId, StringComparer.OrdinalIgnoreCase).ToArray();

    public bool TryGet(string sourceId, out VirtualDeviceDto device) =>
        devices.TryGetValue(sourceId, out device!);

    public VirtualDeviceDto Create(VirtualDeviceUpsertRequest request) =>
        TryCreate(request, out var device)
            ? device
            : throw new InvalidOperationException($"Virtual device '{device.SourceId}' already exists.");

    public bool TryCreate(VirtualDeviceUpsertRequest request, out VirtualDeviceDto device)
    {
        lock (gate)
        {
            var now = DateTimeOffset.UtcNow;
            var sourceId = NormalizeSourceId(request.SourceId) ?? NextSourceId(request.DeviceType);
            if (devices.TryGetValue(sourceId, out var existing))
            {
                device = existing;
                return false;
            }

            device = VirtualDeviceLimits.EnsureFits(Build(sourceId, request, now, now, []));
            devices[sourceId] = device;
            return true;
        }
    }

    public bool Update(string sourceId, VirtualDeviceUpsertRequest request, out VirtualDeviceDto device)
    {
        lock (gate)
        {
            if (!devices.TryGetValue(sourceId, out var current))
            {
                device = default!;
                return false;
            }

            device = VirtualDeviceLimits.EnsureFits(Build(sourceId, request, current.CreatedAtUtc, DateTimeOffset.UtcNow, current.RecentCommands));
            devices[sourceId] = device;
            return true;
        }
    }

    public bool Delete(string sourceId) => devices.TryRemove(sourceId, out _);

    public IReadOnlyCollection<string> Reset()
    {
        lock (gate)
        {
            var sourceIds = devices.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
            devices.Clear();
            return sourceIds;
        }
    }

    public IReadOnlyCollection<VirtualDeviceDto> Import(IEnumerable<VirtualDeviceDto> imported, bool replaceExisting = true)
    {
        lock (gate)
        {
            var result = Prepare(imported).Where(d => replaceExisting || !devices.ContainsKey(d.SourceId)).ToList();
            foreach (var device in result)
            {
                devices[device.SourceId] = device;
            }

            return result;
        }
    }

    /// <summary>
    /// Replaces the whole store with <paramref name="imported"/>. Nothing changes when a device is invalid or too large.
    /// </summary>
    public (IReadOnlyCollection<string> Removed, IReadOnlyCollection<VirtualDeviceDto> Imported) ReplaceAll(IEnumerable<VirtualDeviceDto> imported)
    {
        lock (gate)
        {
            var prepared = Prepare(imported);
            var removed = Reset();
            foreach (var device in prepared)
            {
                devices[device.SourceId] = device;
            }

            return (removed, prepared);
        }
    }

    private static List<VirtualDeviceDto> Prepare(IEnumerable<VirtualDeviceDto> imported)
    {
        var result = new List<VirtualDeviceDto>();
        foreach (var item in imported)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.DeviceType))
            {
                throw new InvalidOperationException("Every device needs a deviceType.");
            }

            var device = item with
            {
                SourceId = NormalizeSourceId(item.SourceId) ?? throw new InvalidOperationException("sourceId is required."),
                State = item.State.Clone(),
                Features = WithChannelLabelsFromState(item.Features, item.State),
                Metadata = item.Metadata?.Clone(),
                Tags = item.Tags?.ToArray() ?? [],
                RecentCommands = item.RecentCommands?.Take(25).ToArray() ?? [],
                UpdatedAtUtc = DateTimeOffset.UtcNow
            };
            result.Add(VirtualDeviceLimits.EnsureFits(device));
        }

        return result;
    }

    public bool PatchState(string sourceId, JsonElement statePatch, out VirtualDeviceDto device)
    {
        lock (gate)
        {
            if (!devices.TryGetValue(sourceId, out var current))
            {
                device = default!;
                return false;
            }

            device = VirtualDeviceLimits.EnsureFits(current with
            {
                State = ApplyDeviceDynamics(current.DeviceType, Merge(current.State, statePatch), statePatch),
                UpdatedAtUtc = DateTimeOffset.UtcNow
            });
            devices[sourceId] = device;
            return true;
        }
    }

    public bool TryEvolve(string sourceId, Func<VirtualDeviceDto, VirtualDeviceDto?> evolve, out VirtualDeviceDto device)
    {
        lock (gate)
        {
            if (!devices.TryGetValue(sourceId, out device!))
            {
                return false;
            }

            if (evolve(device) is not { } next)
            {
                return true;
            }

            var evolved = next with { SourceId = device.SourceId, UpdatedAtUtc = DateTimeOffset.UtcNow };
            if (!devices.TryUpdate(sourceId, evolved, device))
            {
                return false;
            }

            device = evolved;
            return true;
        }
    }

    public bool TrySynthesizeAction(string sourceId, string action, out JsonElement synthesizedState)
    {
        lock (gate)
        {
            if (!devices.TryGetValue(sourceId, out var current))
            {
                synthesizedState = default;
                return false;
            }

            var node = current.State.ValueKind == JsonValueKind.Object
                ? JsonNode.Parse(current.State.GetRawText())!.AsObject()
                : new JsonObject();
            node["action"] = action;
            synthesizedState = JsonSerializer.SerializeToElement(node, VirtualJsonContext.Default.JsonObject);
            VirtualDeviceLimits.EnsureFits(current with { State = synthesizedState });
            return true;
        }
    }

    public bool SetAvailability(string sourceId, bool online, out VirtualDeviceDto device)
    {
        lock (gate)
        {
            if (!devices.TryGetValue(sourceId, out var current))
            {
                device = default!;
                return false;
            }

            device = current with { Online = online, UpdatedAtUtc = DateTimeOffset.UtcNow };
            devices[sourceId] = device;
            return true;
        }
    }

    public bool RecordCommand(string sourceId, VirtualDeviceCommandRequest request, out VirtualDeviceDto device)
    {
        lock (gate)
        {
            if (!devices.TryGetValue(sourceId, out var current))
            {
                device = default!;
                return false;
            }

            var command = new VirtualDeviceCommandLog(request.CommandName, request.PayloadJson?.Clone(), request.ClientId, DateTimeOffset.UtcNow);
            var commands = new[] { command }.Concat(current.RecentCommands).Take(25).ToArray();
            var payload = request.PayloadJson is { ValueKind: JsonValueKind.Object } json ? json : default;

            device = VirtualDeviceLimits.EnsureFits(current with
            {
                State = payload.ValueKind == JsonValueKind.Object ? ApplyDeviceDynamics(current.DeviceType, Merge(current.State, payload), payload) : current.State.Clone(),
                RecentCommands = commands,
                UpdatedAtUtc = DateTimeOffset.UtcNow
            });
            devices[sourceId] = device;
            return true;
        }
    }

    private static VirtualDeviceDto Build(
        string sourceId,
        VirtualDeviceUpsertRequest request,
        DateTimeOffset createdAtUtc,
        DateTimeOffset updatedAtUtc,
        IReadOnlyCollection<VirtualDeviceCommandLog> commands)
    {
        var state = request.State?.Clone() ?? DefaultState(request.DeviceType);
        return new VirtualDeviceDto(
            sourceId,
            string.IsNullOrWhiteSpace(request.FriendlyName) ? sourceId : request.FriendlyName.Trim(),
            request.DeviceType.Trim(),
            request.Online ?? true,
            state,
            WithChannelLabelsFromState(request.Features, state),
            string.IsNullOrWhiteSpace(request.Room) ? null : request.Room.Trim(),
            request.Tags?.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray() ?? [],
            request.Metadata?.Clone(),
            createdAtUtc,
            updatedAtUtc,
            commands);
    }

    private string NextSourceId(string deviceType)
    {
        var prefix = "virtual-" + Slug(deviceType);
        var index = 1;
        while (devices.ContainsKey($"{prefix}-{index}"))
        {
            index++;
        }

        return $"{prefix}-{index}";
    }

    private static string? NormalizeSourceId(string? sourceId) =>
        string.IsNullOrWhiteSpace(sourceId) ? null : sourceId.Trim();

    private static JsonElement? WithChannelLabelsFromState(JsonElement? features, JsonElement state)
    {
        var count = 0;
        if (state.ValueKind == JsonValueKind.Object && state.TryGetProperty(StateKey, out _))
        {
            count = 1;
            while (state.TryGetProperty($"state_l{count + 1}", out _)) count++;
        }

        var labels = default(JsonElement);
        var hasLabels = features is { ValueKind: JsonValueKind.Object } existing &&
            existing.TryGetProperty("channels", out var channels) &&
            channels.ValueKind == JsonValueKind.Object && channels.TryGetProperty("labels", out labels);
        if (hasLabels && (labels.ValueKind != JsonValueKind.Array || labels.GetArrayLength() >= count))
        {
            return features!.Value.Clone();
        }

        if (!hasLabels && count < 2) return features?.Clone();
        var root = features is { ValueKind: JsonValueKind.Object }
            ? JsonNode.Parse(features.Value.GetRawText())!.AsObject()
            : new JsonObject();
        var channelConfig = root["channels"] as JsonObject ?? new JsonObject();
        var paddedLabels = channelConfig["labels"] as JsonArray ?? new JsonArray();
        while (paddedLabels.Count < count)
        {
            var index = paddedLabels.Count;
            paddedLabels.Add((JsonNode)(index == 0 ? "State" : $"Channel {index + 1}"));
        }
        channelConfig["labels"] = paddedLabels;
        root["channels"] = channelConfig;
        return JsonSerializer.SerializeToElement(root, VirtualJsonContext.Default.JsonObject);
    }

    private static string Slug(string value) =>
        string.Join('-', value.ToLowerInvariant().Split([' ', '_', '.'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static JsonElement Merge(JsonElement current, JsonElement patch)
    {
        var node = JsonNode.Parse(current.GetRawText())?.AsObject() ?? [];
        foreach (var property in patch.EnumerateObject())
        {
            node[property.Name] = JsonNode.Parse(property.Value.GetRawText());
        }

        return JsonSerializer.SerializeToElement(node, VirtualJsonContext.Default.JsonObject);
    }

    private static JsonElement ApplyDeviceDynamics(string deviceType, JsonElement merged, JsonElement patch)
    {
        if (!string.Equals(deviceType, "Cover", StringComparison.OrdinalIgnoreCase)
            || merged.ValueKind != JsonValueKind.Object
            || patch.ValueKind != JsonValueKind.Object)
        {
            return merged;
        }

        var patchHasState = patch.TryGetProperty(StateKey, out var patchState)
            && patchState.ValueKind == JsonValueKind.String;
        var patchHasPosition = patch.TryGetProperty(PositionKey, out _);
        if (!patchHasState && !patchHasPosition)
        {
            return merged;
        }

        var node = JsonNode.Parse(merged.GetRawText())!.AsObject();

        if (patchHasState)
        {
            switch (patchState.GetString()!.Trim().ToUpperInvariant())
            {
                case "OPEN":
                    node[PositionKey] = 100;
                    break;
                case "CLOSE":
                case "CLOSED":
                    node[PositionKey] = 0;
                    break;
            }
        }
        else
        {
            var pos = node[PositionKey] is JsonValue pv && pv.TryGetValue<double>(out var d) ? d : 0;
            node[StateKey] = pos <= 0 ? "CLOSE" : "OPEN";
        }

        if (node.ContainsKey("moving"))
        {
            node["moving"] = false;
        }

        return JsonSerializer.SerializeToElement(node, VirtualJsonContext.Default.JsonObject);
    }

    private static JsonElement DefaultState(string deviceType) =>
        JsonSerializer.SerializeToElement(deviceType.Replace(" ", "", StringComparison.Ordinal).ToLowerInvariant() switch
        {
            "light" => new Dictionary<string, object?> { ["on"] = false, ["brightness"] = 75 },
            "switch" => new Dictionary<string, object?> { [StateKey] = "OFF" },
            "outlet" => new Dictionary<string, object?> { [StateKey] = "OFF", ["power"] = 0, ["voltage"] = 230, ["current"] = 0, ["energy"] = 0 },
            "sensor" => new Dictionary<string, object?> { ["temperature"] = 21.5, ["humidity"] = 45, ["motion"] = false, [BatteryKey] = 100 },
            "climate" => new Dictionary<string, object?> { ["local_temperature"] = 21, ["target_temperature"] = 22, ["mode"] = "heat", ["running_state"] = "idle", ["preset"] = "manual" },
            "cover" => new Dictionary<string, object?> { [PositionKey] = 0, [StateKey] = "STOP", ["moving"] = false },
            "lock" => new Dictionary<string, object?> { ["lock_state"] = "LOCKED", [BatteryKey] = 100 },
            "fan" => new Dictionary<string, object?> { ["on"] = false, ["fan_mode"] = "medium", ["oscillating"] = false },
            "smokedetector" => new Dictionary<string, object?> { ["smoke"] = false, ["test_mode"] = false, [BatteryKey] = 100 },
            "smokecodetector" => new Dictionary<string, object?> { ["smoke"] = false, ["carbon_monoxide"] = false, ["co_ppm"] = 0, ["test_mode"] = false, [BatteryKey] = 100 },
            "carbonmonoxidedetector" => new Dictionary<string, object?> { ["carbon_monoxide"] = false, ["co_ppm"] = 0, [BatteryKey] = 100 },
            "gasdetector" => new Dictionary<string, object?> { ["gas"] = false, ["gas_concentration"] = 0, ["test_mode"] = false, ["sensitivity"] = "standard", ["alarm_state"] = "normal", [BatteryKey] = 100 },
            "valve" => new Dictionary<string, object?> { ["open"] = false, ["valve_state"] = "stopped" },
            "siren" => new Dictionary<string, object?> { ["on"] = false, ["tone"] = "burglar", ["volume"] = 80, ["duration"] = 180, ["strobe"] = false },
            "humidifier" or "dehumidifier" => new Dictionary<string, object?> { ["on"] = false, ["current_humidity"] = 45, ["target_humidity"] = 50, ["mode"] = "auto" },
            "waterheater" => new Dictionary<string, object?> { [StateKey] = "OFF", ["current_temperature"] = 50, ["target_temperature"] = 55, ["mode"] = "eco", ["away_mode"] = "OFF" },
            "vacuum" => new Dictionary<string, object?> { ["activity"] = "docked", ["fan_speed"] = "standard", [BatteryKey] = 100 },
            "mediaplayer" => new Dictionary<string, object?> { ["media_state"] = "idle", ["volume"] = 25, ["muted"] = false },
            "alarmcontrolpanel" => new Dictionary<string, object?> { ["alarm_state"] = "disarmed" },
            "camera" => new Dictionary<string, object?> { ["stream_state"] = "idle", ["motion"] = false },
            "scenecontroller" => new Dictionary<string, object?>(),
            _ => new Dictionary<string, object?>()
        }, VirtualJsonContext.Default.DictionaryStringObject);
}
