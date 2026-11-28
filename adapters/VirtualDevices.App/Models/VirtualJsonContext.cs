using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace VirtualDevices.App.Models;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(VirtualDeviceDto))]
[JsonSerializable(typeof(IReadOnlyCollection<VirtualDeviceDto>))]
[JsonSerializable(typeof(VirtualDeviceDto[]))]
[JsonSerializable(typeof(VirtualDeviceEvent))]
[JsonSerializable(typeof(VirtualDeviceUpsertRequest))]
[JsonSerializable(typeof(AvailabilityRequest))]
[JsonSerializable(typeof(ActionRequest))]
[JsonSerializable(typeof(VirtualDeviceCommandRequest))]
[JsonSerializable(typeof(ScenarioRequest))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(JsonObject))]
[JsonSerializable(typeof(Dictionary<string, object?>))]
[JsonSerializable(typeof(object))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(double))]
public sealed partial class VirtualJsonContext : JsonSerializerContext;
