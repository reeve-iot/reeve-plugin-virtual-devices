using System.Text.Json;

namespace Reeve.Plugins.VirtualDevices;

internal sealed record VirtualDeviceDto(
    string SourceId,
    string FriendlyName,
    string DeviceType,
    bool? Online,
    JsonElement State,
    JsonElement? Features,
    string? Room,
    IReadOnlyCollection<string>? Tags,
    JsonElement? Metadata,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

internal sealed record VirtualDeviceCommandRequest(
    [property: System.Text.Json.Serialization.JsonPropertyName("commandName")] string CommandName, 
    [property: System.Text.Json.Serialization.JsonPropertyName("payloadJson")] JsonElement? PayloadJson, 
    [property: System.Text.Json.Serialization.JsonPropertyName("clientId")] string? ClientId);
