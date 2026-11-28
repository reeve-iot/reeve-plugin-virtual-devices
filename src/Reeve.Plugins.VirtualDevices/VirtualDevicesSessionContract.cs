using System.Text.Json;

namespace Reeve.Plugins.VirtualDevices;

internal static class VirtualDevicesSessionContract
{
    public const string DiscoveryMetadataKey = "__vdDiscovery";
    public const string DeletedMetadataKey = "__vdDeleted";

    public const string EnvelopeSourceIdKey = "sourceId";
    public const string EnvelopePatchKey = "patch";

    public static string BuildSetEnvelope(string sourceId, JsonElement patch)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString(EnvelopeSourceIdKey, sourceId);
            writer.WritePropertyName(EnvelopePatchKey);
            patch.WriteTo(writer);
            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    public static bool TryParseSetEnvelope(string? payloadJson, out string sourceId, out JsonElement patch)
    {
        sourceId = string.Empty;
        patch = default;

        if (string.IsNullOrWhiteSpace(payloadJson))
            return false;

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(payloadJson);
        }
        catch (JsonException)
        {
            return false;
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return false;

            if (!root.TryGetProperty(EnvelopeSourceIdKey, out var sourceIdEl) ||
                sourceIdEl.ValueKind != JsonValueKind.String)
                return false;

            var rawSourceId = sourceIdEl.GetString();
            if (string.IsNullOrWhiteSpace(rawSourceId))
                return false;

            if (!root.TryGetProperty(EnvelopePatchKey, out var patchEl) ||
                patchEl.ValueKind != JsonValueKind.Object)
                return false;

            sourceId = rawSourceId.Trim();
            patch = patchEl.Clone();
            return true;
        }
    }
}
