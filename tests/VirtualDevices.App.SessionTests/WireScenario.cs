using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using VirtualDevices.App.Models;
using VirtualDevices.App.Services;

namespace VirtualDevices.App.SessionTests;

internal static partial class WireScenario
{
    private const string SseSentinel = "zz-sse-end";

    private static readonly string[] DefaultStateTypes =
    [
        "Light", "Switch", "Outlet", "Sensor", "Climate", "Cover", "Lock", "Fan", "SmokeDetector", "Smoke CO Detector",
        "CarbonMonoxideDetector", "GasDetector", "Valve", "Siren", "Humidifier", "Dehumidifier", "Water Heater", "Vacuum",
        "MediaPlayer", "AlarmControlPanel", "Camera", "SceneController", "Unknown Thing",
    ];

    public static IReadOnlyCollection<VirtualDeviceDto> FixedDevices() =>
    [
        new VirtualDeviceDto(
            "rich-persisted", "Rich · Persisted <&> \"quoted\"", "Light", false,
            Json("""{"on":true,"brightness":42,"note":"Keypad · Anna <&>","color":{"r":255,"g":0},"list":[1,2.5,"x",null,true],"temp":-0.5}"""),
            Json("""{"transition":{"enabled":true}}"""),
            "Office", ["drift", "silent"], Json("""{"vendor":"acme","n":null}"""),
            new DateTimeOffset(2024, 5, 6, 7, 8, 9, TimeSpan.FromHours(2)).AddTicks(1234567),
            new DateTimeOffset(2024, 5, 6, 7, 8, 9, TimeSpan.Zero),
            [
                new VirtualDeviceCommandLog("set", Json("""{"brightness":10}"""), "client-1", new DateTimeOffset(2024, 5, 6, 7, 8, 10, TimeSpan.Zero)),
                new VirtualDeviceCommandLog("ping", null, null, new DateTimeOffset(2024, 5, 6, 7, 8, 11, TimeSpan.FromHours(-5))),
            ]),
        new VirtualDeviceDto(
            "bare-persisted", "Bare", "Sensor", true, Json("{}"), null, null, [], null,
            new DateTimeOffset(2023, 1, 2, 3, 4, 5, TimeSpan.Zero), new DateTimeOffset(2023, 1, 2, 3, 4, 5, TimeSpan.Zero), []),
        new VirtualDeviceDto(
            "multi-gang-persisted", "Multi Gang", "Switch", true, Json("""{"state":"ON","state_l2":"OFF","state_l3":"ON"}"""),
            Json("""{"channels":{"labels":["Desk"]}}"""), "Hall", ["x"], Json("[1,2]"),
            new DateTimeOffset(2022, 12, 31, 23, 59, 59, 999, TimeSpan.FromMinutes(330)), new DateTimeOffset(2022, 12, 31, 23, 59, 59, TimeSpan.Zero), []),
    ];

    public static async Task<string> PersistedFileAsync(string path)
    {
        var store = new VirtualDeviceStore();
        store.Import(VirtualDeviceSeeds.Create());
        store.Import(FixedDevices());
        await new VirtualDeviceFilePersistence(path, NullLogger<VirtualDeviceFilePersistence>.Instance).SaveAsync(store, CancellationToken.None);
        return NormalizeNow(Encoding.UTF8.GetString(await File.ReadAllBytesAsync(path)));
    }

    public static async Task<string> DiscoveryMetadataAsync()
    {
        var store = new VirtualDeviceStore();
        store.Import(FixedDevices());
        var snapshot = await WorkerFactory.Create(store, new VirtualDeviceEventBus()).BuildSnapshotAsync(CancellationToken.None);
        var lines = snapshot.Devices.Select(d => (string)d.Metadata![VirtualDeviceSessionContract.DiscoveryMetadataKey]);
        return NormalizeNow(string.Join('\n', lines));
    }

    public static async Task<string> HttpTranscriptAsync(HttpClient client, VirtualDeviceEventBus bus)
    {
        var log = new StringBuilder();
        using var sseCts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var sse = client.GetAsync("/api/events", HttpCompletionOption.ResponseHeadersRead, sseCts.Token);
        await AsyncWait.UntilAsync(() => bus.SubscriberCount > 0, "the SSE endpoint must subscribe before the scenario starts");

        await Send(client, log, HttpMethod.Get, "/api/devices");
        await Send(client, log, HttpMethod.Post, "/api/devices",
            """{"sourceId":" rich-1 ","friendlyName":" Rich Light ","deviceType":" Light ","online":false,"state":{"on":true,"brightness":42,"note":"Keypad · Anna <&>"},"features":{"transition":{"enabled":true}},"room":" Office ","tags":["a"," b ","A",""],"metadata":{"k":[1,2.5,null]}}""");
        await Send(client, log, HttpMethod.Post, "/api/devices",
            """{"DeviceType":"Switch","FriendlyName":"","State":{"state":"ON","state_l2":"OFF","state_l3":"ON"}}""");
        foreach (var type in DefaultStateTypes)
        {
            await Send(client, log, HttpMethod.Post, "/api/devices", $$"""{"deviceType":"{{type}}"}""");
        }

        await Send(client, log, HttpMethod.Get, "/api/devices/rich-1");
        await Send(client, log, HttpMethod.Get, "/api/devices/missing");
        await Send(client, log, HttpMethod.Put, "/api/devices/rich-1",
            """{"friendlyName":"Renamed","deviceType":"Light","state":{"on":false},"tags":["t"],"room":""}""");
        await Send(client, log, HttpMethod.Put, "/api/devices/missing", """{"friendlyName":"x","deviceType":"Light"}""");
        await Send(client, log, HttpMethod.Patch, "/api/devices/virtual-cover-1/state", """{"state":{"state":"OPEN"}}""");
        await Send(client, log, HttpMethod.Patch, "/api/devices/virtual-cover-1/state", """{"position":0}""");
        await Send(client, log, HttpMethod.Patch, "/api/devices/virtual-cover-1/state", "[1]");
        await Send(client, log, HttpMethod.Patch, "/api/devices/missing/state", """{"on":true}""");
        await Send(client, log, HttpMethod.Patch, "/api/devices/rich-1/availability", """{"online":true}""");
        await Send(client, log, HttpMethod.Patch, "/api/devices/missing/availability", """{"online":true}""");
        await Send(client, log, HttpMethod.Post, "/api/devices/rich-1/commands",
            """{"commandName":"set","payloadJson":{"brightness":10,"on":true},"clientId":"c1"}""");
        await Send(client, log, HttpMethod.Post, "/api/devices/rich-1/commands", """{"commandName":"ping"}""");
        await Send(client, log, HttpMethod.Post, "/api/devices/virtual-cover-1/commands",
            """{"commandName":"set","payloadJson":{"state":"CLOSE","moving":true}}""");
        await Send(client, log, HttpMethod.Post, "/api/devices/missing/commands", """{"commandName":"set"}""");
        await Send(client, log, HttpMethod.Post, "/api/devices/virtual-scenecontroller-1/actions", """{"action":"1_single"}""");
        await Send(client, log, HttpMethod.Post, "/api/devices/virtual-light-1/actions", """{"action":" "}""");
        await Send(client, log, HttpMethod.Post, "/api/devices/missing/actions", """{"action":"x"}""");
        await Send(client, log, HttpMethod.Get, "/media/virtual-camera-1/snapshot.jpg", bodyless: true);
        await Send(client, log, HttpMethod.Get, "/api/scenarios/export");
        await Send(client, log, HttpMethod.Delete, "/api/devices/virtual-light-1");
        await Send(client, log, HttpMethod.Delete, "/api/devices/missing");
        await Send(client, log, HttpMethod.Post, "/api/devices", $$"""{"sourceId":"{{SseSentinel}}","deviceType":"Switch"}""");

        log.Append("=== SSE\n");
        using (var response = await sse)
        {
            log.Append($"<<< {(int)response.StatusCode} {response.Content.Headers.ContentType} cache-control={response.Headers.CacheControl}\n");
            using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(sseCts.Token));
            while (await reader.ReadLineAsync(sseCts.Token) is { } line)
            {
                log.Append(line).Append('\n');
                if (line.StartsWith("data: ", StringComparison.Ordinal) && line.Contains($"\"device\":{{\"sourceId\":\"{SseSentinel}\"", StringComparison.Ordinal))
                {
                    break;
                }
            }

            await sseCts.CancelAsync();
        }

        await Send(client, log, HttpMethod.Post, "/api/scenarios/import",
            $$"""{"devices":[{"sourceId":" imported ","friendlyName":"Imported","deviceType":"Switch","online":true,"state":{"state":"ON","state_l2":"OFF"},"features":null,"room":null,"tags":["k"],"metadata":{"m":1},"createdAtUtc":"2024-01-02T03:04:05.5+01:00","updatedAtUtc":"2024-01-02T03:04:05Z","recentCommands":[{"commandName":"set","payloadJson":{"a":1},"clientId":null,"receivedAtUtc":"2024-01-02T03:04:06Z"}]}]}""");
        await Send(client, log, HttpMethod.Post, "/api/reset");
        await Send(client, log, HttpMethod.Post, "/api/seed");
        await Send(client, log, HttpMethod.Post, "/api/reset?seed=true");
        await Send(client, log, HttpMethod.Get, "/api/devices");

        return NormalizeNow(log.ToString());
    }

    public static async Task<string> BindingErrorTranscriptAsync(HttpClient client, bool fullBodies)
    {
        var log = new StringBuilder();
        await Send(client, log, HttpMethod.Post, "/api/devices", """{"sourceId":"bind-1","deviceType":"Light"}""");
        await Send(client, log, HttpMethod.Post, "/api/devices", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Post, "/api/devices", """{"deviceType":""", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Post, "/api/devices", """{"deviceType":"Light"}""", "text/plain", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Post, "/api/devices", "{}", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Post, "/api/devices", "[1]", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Post, "/api/devices", """{"deviceType":"Light","online":"yes"}""", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Put, "/api/devices/bind-1", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Put, "/api/devices/bind-1", """{"deviceType":"Light","tags":"x"}""", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Patch, "/api/devices/bind-1/state", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Patch, "/api/devices/bind-1/state", "{", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Patch, "/api/devices/bind-1/state", "{}", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Patch, "/api/devices/bind-1/availability", "{}", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Patch, "/api/devices/bind-1/availability", """{"online":"yes"}""", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Patch, "/api/devices/bind-1/availability", """{"online":true}""", "text/plain", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Post, "/api/devices/bind-1/commands", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Post, "/api/devices/bind-1/commands", "{}", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Post, "/api/devices/bind-1/commands", """{"commandName":1}""", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Post, "/api/devices/bind-1/actions", "{}", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Post, "/api/devices/bind-1/actions", """{"action":["x"]}""", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Post, "/api/scenarios/import", """{"devices":"x"}""", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Post, "/api/scenarios/import", "{}", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Get, "/api/nope", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Post, "/api/devices/bind-1/unknown", "{}", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Put, "/api/devices", "{}", firstLineOnly: !fullBodies);
        await Send(client, log, HttpMethod.Get, "/api/devices");
        return NormalizeNow(log.ToString());
    }

    private static async Task Send(HttpClient client, StringBuilder log, HttpMethod method, string path, string? body = null, string contentType = "application/json", bool bodyless = false, bool firstLineOnly = false)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, contentType);
        }

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request);
        }
        catch (Exception ex) when (ex is not HttpRequestException)
        {
            log.Append($">>> {method} {path}\n{body}\n<<< unhandled {ex.GetType().Name}\n");
            return;
        }

        using var disposeResponse = response;
        var bytes = await response.Content.ReadAsByteArrayAsync();
        log.Append($">>> {method} {path}{(body is not null && contentType != "application/json" ? " as " + contentType : "")}\n");
        if (body is not null)
        {
            log.Append(body).Append('\n');
        }

        log.Append($"<<< {(int)response.StatusCode} {response.Content.Headers.ContentType} location={response.Headers.Location}\n");
        var text = Encoding.UTF8.GetString(bytes);
        log.Append(bodyless ? $"[{bytes.Length} bytes]" : firstLineOnly ? text.Split('\n')[0] : text).Append('\n');
    }

    private static JsonElement Json(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    public static string NormalizeNow(string text)
    {
        var now = DateTimeOffset.UtcNow;
        return Timestamp().Replace(text, m =>
            DateTimeOffset.TryParse(m.Groups[2].Value, out var value) && (now - value).Duration() < TimeSpan.FromHours(1)
                ? $"\"{m.Groups[1].Value}\":\"<now>\""
                : m.Value);
    }

    [GeneratedRegex("\"(\\w+AtUtc)\":\"([^\"]+)\"")]
    private static partial Regex Timestamp();
}
