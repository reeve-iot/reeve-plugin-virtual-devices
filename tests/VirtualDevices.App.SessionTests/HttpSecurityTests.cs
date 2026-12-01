using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using VirtualDevices.App.Models;
using VirtualDevices.App.Pages;
using VirtualDevices.App.Services;

namespace VirtualDevices.App.SessionTests;

public sealed partial class HttpSecurityTests
{
    private static EnvScope StandaloneSimulator(string? apiKey = null, string? allowedOrigins = null) => new EnvScope()
        .Set("REEVE_GATEWAY_URL", null)
        .Set("VIRTUAL_DEVICES_SEED_ON_START", null)
        .Set("VIRTUAL_DEVICES_DATA_PATH", null)
        .Set("VIRTUAL_DEVICES_HEARTBEAT_SECONDS", "0")
        .Set("VIRTUAL_DEVICES_API_KEY", apiKey)
        .Set("VIRTUAL_DEVICES_ALLOWED_ORIGINS", allowedOrigins);

    private static HttpRequestMessage Reset(params (string Name, string Value)[] headers)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/reset");
        foreach (var (name, value) in headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        return request;
    }

    [Theory]
    [InlineData("Sec-Fetch-Site", "cross-site")]
    [InlineData("Sec-Fetch-Site", "same-site")]
    [InlineData("Origin", "http://attacker.example")]
    [InlineData("Origin", "null")]
    public async Task ABrowserRequestFromAnotherSite_CannotChangeTheDevices(string header, string value)
    {
        using var env = StandaloneSimulator();
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/devices", new { sourceId = "lamp", deviceType = "Light" })).EnsureSuccessStatusCode();

        var response = await client.SendAsync(Reset((header, value)));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.GetFromJsonAsync<VirtualDeviceDto[]>("/api/devices")).Should().ContainSingle("the reset was refused");
    }

    [Theory]
    [InlineData("Sec-Fetch-Site", "same-origin")]
    [InlineData("Sec-Fetch-Site", "none")]
    [InlineData("Origin", "http://localhost")]
    public async Task ABrowserRequestFromTheSimulatorsOwnPage_IsServed(string header, string value)
    {
        using var env = StandaloneSimulator();
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.SendAsync(Reset((header, value)));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AClientThatIsNotABrowser_IsServed()
    {
        using var env = StandaloneSimulator();
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.SendAsync(Reset());

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ACrossSiteRead_GetsNoCorsGrant()
    {
        using var env = StandaloneSimulator();
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/devices");
        request.Headers.TryAddWithoutValidation("Origin", "http://attacker.example");
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "cross-site");

        var response = await client.SendAsync(request);

        response.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse(
            "without a CORS grant the attacker's page cannot read the answer");
    }

    [Fact]
    public async Task AnAllowedOrigin_IsServedWithACorsGrant()
    {
        using var env = StandaloneSimulator(allowedOrigins: "https://tools.example, http://localhost:3000");
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var request = Reset(("Origin", "https://tools.example"), ("Sec-Fetch-Site", "cross-site"));

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.GetValues("Access-Control-Allow-Origin").Should().Equal("https://tools.example");

        var other = await client.SendAsync(Reset(("Origin", "https://attacker.example"), ("Sec-Fetch-Site", "cross-site")));
        other.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public void AnAllowedOriginThatIsNotAnOrigin_StopsTheSimulator()
    {
        using var env = StandaloneSimulator(allowedOrigins: "https://tools.example/path");
        using var factory = new WebApplicationFactory<Program>();

        var start = () => factory.CreateClient();

        start.Should().Throw<InvalidOperationException>().WithMessage("*VIRTUAL_DEVICES_ALLOWED_ORIGINS*");
    }

    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData("wrong", HttpStatusCode.Unauthorized)]
    [InlineData("s3cret-key-but-longer", HttpStatusCode.Unauthorized)]
    [InlineData("s3cret-key", HttpStatusCode.OK)]
    public async Task TheApiKey_IsCheckedExactly(string? provided, HttpStatusCode expected)
    {
        using var env = StandaloneSimulator(apiKey: "s3cret-key");
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/devices");
        if (provided is not null)
        {
            request.Headers.Add("X-Api-Key", provided);
        }

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(expected);
    }

    [Fact]
    public async Task TheApiKey_SentTwice_IsRefused()
    {
        using var env = StandaloneSimulator(apiKey: "s3cret-key");
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/devices");
        request.Headers.Add("X-Api-Key", ["s3cret-key", "s3cret-key"]);

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ARequestBodyOverTheLimit_IsRefused()
    {
        using var env = StandaloneSimulator();
        using var factory = new WebApplicationFactory<Program>();
        factory.UseKestrel(0);
        factory.StartServer();
        using var client = factory.CreateClient();
        // Wait for the server's answer before sending the body, so Kestrel's early 413 does not break the upload.
        client.DefaultRequestHeaders.ExpectContinue = true;
        var name = new string('x', (int)VirtualDeviceLimits.MaxRequestBodyBytes);
        using var body = new StringContent($$"""{"deviceType":"Light","friendlyName":"{{name}}"}""", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/devices", body);

        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await client.GetFromJsonAsync<VirtualDeviceDto[]>("/api/devices")).Should().BeEmpty();
    }

    [Fact]
    public async Task ALossySubscriber_KeepsOnlyTheNewestEvents()
    {
        var bus = new VirtualDeviceEventBus();
        var reader = bus.SubscribeLossy(capacity: 2);

        for (var i = 0; i < 5; i++)
        {
            await bus.PublishAsync(VirtualDeviceEvent.DeviceDeleted($"device-{i}"), CancellationToken.None);
        }

        var received = new List<string?>();
        while (reader.TryRead(out var evt))
        {
            received.Add(evt.SourceId);
        }

        received.Should().Equal("device-3", "device-4");
    }

    [Fact]
    public void TheWebUi_EscapesEveryDeviceValueItRenders()
    {
        var interpolations = InterpolationPattern().Matches(PageHtml.Content).Select(m => m.Groups[1].Value.Trim()).ToArray();

        interpolations.Should().NotBeEmpty();
        interpolations.Where(e => e.Contains("d.", StringComparison.Ordinal))
            .Where(e => !e.StartsWith("esc(", StringComparison.Ordinal) && !e.StartsWith("json(", StringComparison.Ordinal))
            .Should().OnlyContain(e => e == "d.online ? 'online' : 'offline'"
                || e == "d.online ? 'Offline' : 'Online'"
                || e == "!d.online",
                "a device value interpolated into the page's HTML unescaped lets a device name run script");
        PageHtml.Content.Should().NotContain("onclick=\"edit(").And.NotContain("onclick=\"toggle(");
    }

    [Fact]
    public async Task EveryAnswer_ForbidsFramingAndSniffing()
    {
        using var env = StandaloneSimulator();
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        foreach (var path in new[] { "/", "/api/devices", "/api/nope" })
        {
            var response = await client.GetAsync(path);

            response.Headers.GetValues("X-Frame-Options").Should().Equal("DENY");
            response.Headers.GetValues("Content-Security-Policy").Should().Equal("frame-ancestors 'none'");
            response.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        }
    }

    [Fact]
    public async Task AnInternationalisedAllowedOrigin_MatchesItsPunycodeForm()
    {
        using var env = StandaloneSimulator(allowedOrigins: "http://bücher.example");
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.SendAsync(Reset(("Origin", "http://xn--bcher-kva.example"), ("Sec-Fetch-Site", "cross-site")));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.GetValues("Access-Control-Allow-Origin").Should().Equal("http://xn--bcher-kva.example");
    }

    [Fact]
    public async Task ADeviceOverTheSizeLimit_IsRefused()
    {
        using var env = StandaloneSimulator();
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var quotes = new string('"', VirtualDeviceLimits.MaxDeviceBytes / 4);

        var response = await client.PostAsJsonAsync("/api/devices", new { sourceId = "big", deviceType = "Light", state = new { note = quotes } });

        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await response.Content.ReadAsStringAsync()).Should().Contain("'big'");
        (await client.GetFromJsonAsync<VirtualDeviceDto[]>("/api/devices")).Should().BeEmpty();
    }

    [Fact]
    public async Task AStateThatGrowsPastTheSizeLimit_StopsGrowing()
    {
        using var env = StandaloneSimulator();
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/devices", new { sourceId = "lamp", deviceType = "Light" })).EnsureSuccessStatusCode();
        var chunk = new string('x', 20 * 1024);

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
        {
            var patch = new Dictionary<string, string> { [$"k{i}"] = chunk };
            statuses.Add((await client.PatchAsJsonAsync("/api/devices/lamp/state", patch)).StatusCode);
        }

        statuses.Should().Equal(HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK,
            HttpStatusCode.RequestEntityTooLarge, HttpStatusCode.RequestEntityTooLarge);
        var lamp = await client.GetFromJsonAsync<VirtualDeviceDto>("/api/devices/lamp");
        VirtualDeviceLimits.SerializedSize(lamp!).Should().BeLessThanOrEqualTo(VirtualDeviceLimits.MaxDeviceBytes);
    }

    [Fact]
    public async Task AScenarioWithADeviceOverTheSizeLimit_LeavesTheStoreAlone()
    {
        using var env = StandaloneSimulator();
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/devices", new { sourceId = "lamp", deviceType = "Light" })).EnsureSuccessStatusCode();
        var big = new string('x', VirtualDeviceLimits.MaxDeviceBytes);
        var scenario = new
        {
            devices = new object[]
            {
                new { sourceId = "a", friendlyName = "A", deviceType = "Light", online = true, state = new { }, tags = Array.Empty<string>(), recentCommands = Array.Empty<object>() },
                new { sourceId = "b", friendlyName = big, deviceType = "Light", online = true, state = new { }, tags = Array.Empty<string>(), recentCommands = Array.Empty<object>() },
            },
        };

        var response = await client.PostAsJsonAsync("/api/scenarios/import", scenario);

        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await client.GetFromJsonAsync<VirtualDeviceDto[]>("/api/devices")).Should().ContainSingle().Which.SourceId.Should().Be("lamp");
    }

    [Fact]
    public async Task ASnapshotFileWithBadDevices_RestoresEveryOtherDevice()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vd-{Guid.NewGuid():N}.json");
        try
        {
            var now = DateTimeOffset.UtcNow;
            VirtualDeviceDto Device(string id, string name) => new(id, name, "Light", true,
                System.Text.Json.JsonSerializer.SerializeToElement(new { on = true }), null, null, [], null, now, now, []);
            var devices = new[]
            {
                Device("a1", "A1"),
                Device("huge", new string('x', VirtualDeviceLimits.MaxDeviceBytes)),
                Device("a2", "A2"),
                Device(" ", "Blank id"),
                Device("no-type", "No type") with { DeviceType = null! },
                Device("null-tags", "Null tags") with { Tags = null!, RecentCommands = null! },
                Device("a3", "A3"),
            };
            await File.WriteAllTextAsync(path, System.Text.Json.JsonSerializer.Serialize<IReadOnlyCollection<VirtualDeviceDto>>(devices, VirtualJsonContext.Default.IReadOnlyCollectionVirtualDeviceDto));
            var store = new VirtualDeviceStore();

            new VirtualDeviceFilePersistence(path, Microsoft.Extensions.Logging.Abstractions.NullLogger<VirtualDeviceFilePersistence>.Instance).LoadInto(store);

            store.GetAll().Select(d => d.SourceId).Should().Equal("a1", "a2", "a3", "null-tags");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task AScenarioWithoutDevices_IsABadRequestAndLeavesTheStoreAlone()
    {
        using var env = StandaloneSimulator();
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/devices", new { sourceId = "lamp", deviceType = "Light" })).EnsureSuccessStatusCode();

        var response = await client.PostAsJsonAsync("/api/scenarios/import", new { });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.GetFromJsonAsync<VirtualDeviceDto[]>("/api/devices")).Should().ContainSingle();
    }

    [Fact]
    public void AnActionThatWouldMakeTheStateTooLarge_IsRefused()
    {
        var store = new VirtualDeviceStore();
        store.Create(new VirtualDeviceUpsertRequest("remote", "Remote", "SceneController", true, null, null, null, null, null));

        var fire = () => store.TrySynthesizeAction("remote", new string('x', VirtualDeviceLimits.MaxDeviceBytes), out _);

        fire.Should().Throw<VirtualDeviceTooLargeException>();
    }

    [GeneratedRegex(@"\$\{([^`{}]*(?:\{[^`{}]*\}[^`{}]*)*)\}")]
    private static partial Regex InterpolationPattern();
}
