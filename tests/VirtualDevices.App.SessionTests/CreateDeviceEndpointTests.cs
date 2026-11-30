using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace VirtualDevices.App.SessionTests;

public sealed class CreateDeviceEndpointTests
{
    private static EnvScope StandaloneSimulator() => new EnvScope()
        .Set("REEVE_GATEWAY_URL", null)
        .Set("VIRTUAL_DEVICES_SEED_ON_START", null)
        .Set("VIRTUAL_DEVICES_DATA_PATH", null)
        .Set("VIRTUAL_DEVICES_API_KEY", null);

    [Fact]
    public async Task CreatingADeviceWithOnlyAType_GetsAGeneratedIdAndADefaultState()
    {
        using var env = StandaloneSimulator();
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/devices", new { deviceType = "Light" });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var device = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        device.GetProperty("sourceId").GetString().Should().StartWith("virtual-light-");
        device.GetProperty("friendlyName").GetString().Should().Be(device.GetProperty("sourceId").GetString());
        device.GetProperty("state").EnumerateObject().Should().NotBeEmpty();
    }

    [Fact]
    public async Task CreatingADeviceWithATakenSourceId_IsAConflict()
    {
        using var env = StandaloneSimulator();
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        var request = new { sourceId = "duplicate-lamp", friendlyName = "Lamp", deviceType = "Light" };

        var first = await client.PostAsJsonAsync("/api/devices", request);
        var second = await client.PostAsJsonAsync("/api/devices", request);

        first.StatusCode.Should().Be(HttpStatusCode.Created);
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }
}
