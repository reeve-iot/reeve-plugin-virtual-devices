using System.Text.Json;

namespace VirtualDevices.App.Models;

public sealed record VirtualDeviceUpsertRequest(
    string? SourceId,
    string FriendlyName,
    string DeviceType,
    bool? Online,
    JsonElement? State,
    JsonElement? Features,
    string? Room,
    IReadOnlyCollection<string>? Tags,
    JsonElement? Metadata);

public sealed record AvailabilityRequest(bool Online);

public sealed record ActionRequest(string Action);

public sealed record VirtualDeviceCommandRequest(
    [property: System.Text.Json.Serialization.JsonPropertyName("commandName")] string CommandName,
    [property: System.Text.Json.Serialization.JsonPropertyName("payloadJson")] JsonElement? PayloadJson,
    [property: System.Text.Json.Serialization.JsonPropertyName("clientId")] string? ClientId);

public sealed record ScenarioRequest(IReadOnlyCollection<VirtualDeviceDto> Devices);

public sealed record VirtualDeviceCommandLog(
    string CommandName,
    JsonElement? PayloadJson,
    string? ClientId,
    DateTimeOffset ReceivedAtUtc);

public sealed record VirtualDeviceDto(
    string SourceId,
    string FriendlyName,
    string DeviceType,
    bool Online,
    JsonElement State,
    JsonElement? Features,
    string? Room,
    IReadOnlyCollection<string> Tags,
    JsonElement? Metadata,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    IReadOnlyCollection<VirtualDeviceCommandLog> RecentCommands);

public sealed record VirtualDeviceEvent(
    string Type,
    VirtualDeviceDto? Device,
    string? SourceId,
    JsonElement? State,
    bool? Online,
    DateTimeOffset OccurredAtUtc)
{
    public static VirtualDeviceEvent DeviceCreated(VirtualDeviceDto device) =>
        new("device.created", device, device.SourceId, device.State, device.Online, DateTimeOffset.UtcNow);

    public static VirtualDeviceEvent DeviceUpdated(VirtualDeviceDto device) =>
        new("device.updated", device, device.SourceId, device.State, device.Online, DateTimeOffset.UtcNow);

    public static VirtualDeviceEvent StateChanged(VirtualDeviceDto device) =>
        new("device.stateChanged", null, device.SourceId, device.State, null, DateTimeOffset.UtcNow);

    public static VirtualDeviceEvent ActionFired(string sourceId, JsonElement synthesizedState) =>
        new("device.stateChanged", null, sourceId, synthesizedState, null, DateTimeOffset.UtcNow);

    public static VirtualDeviceEvent AvailabilityChanged(VirtualDeviceDto device) =>
        new("device.availabilityChanged", null, device.SourceId, null, device.Online, DateTimeOffset.UtcNow);

    public static VirtualDeviceEvent DeviceDeleted(string sourceId) =>
        new("device.deleted", null, sourceId, null, null, DateTimeOffset.UtcNow);
}
