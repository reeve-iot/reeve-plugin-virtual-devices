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
            .Should().OnlyContain(e => e.StartsWith("d.online ?", StringComparison.Ordinal)
                || e == "!d.online"
                || e.StartsWith("d.deviceType === 'SceneController' ?", StringComparison.Ordinal),
                "a device value interpolated into the page's HTML unescaped lets a device name run script");
        PageHtml.Content.Should().NotContain("onclick=\"edit(").And.NotContain("onclick=\"toggle(");
    }

    [GeneratedRegex(@"\$\{([^`{}]*(?:\{[^`{}]*\}[^`{}]*)*)\}")]
    private static partial Regex InterpolationPattern();
}
