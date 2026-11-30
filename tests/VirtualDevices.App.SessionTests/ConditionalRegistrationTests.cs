using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using VirtualDevices.App.Services;

namespace VirtualDevices.App.SessionTests;

public sealed class ConditionalRegistrationTests
{
    private static bool WorkerRegistered(WebApplicationFactory<Program> factory) =>
        factory.Services.GetServices<IHostedService>().OfType<VirtualDeviceSessionWorker>().Any();

    [Fact]
    public void WithoutGatewayUrl_SessionWorker_IsNotRegistered()
    {
        using var env = new EnvScope().Set("REEVE_GATEWAY_URL", null);
        using var factory = new WebApplicationFactory<Program>();

        WorkerRegistered(factory).Should().BeFalse(
            "with no REEVE_GATEWAY_URL the simulator stays REST-only and does not register the session worker");
    }

    [Fact]
    public void WithGatewayUrl_SessionWorker_IsRegistered()
    {
        using var env = new EnvScope().Set("REEVE_GATEWAY_URL", "not-a-real-gateway-url");
        using var factory = new WebApplicationFactory<Program>();

        WorkerRegistered(factory).Should().BeTrue(
            "with REEVE_GATEWAY_URL present the session worker hosted service must be registered");
    }

    [Fact]
    public void WithWhitespaceGatewayUrl_SessionWorker_IsNotRegistered()
    {
        using var env = new EnvScope().Set("REEVE_GATEWAY_URL", "   ");
        using var factory = new WebApplicationFactory<Program>();

        WorkerRegistered(factory).Should().BeFalse(
            "a whitespace-only REEVE_GATEWAY_URL must not register an inert worker (registration must match the worker's IsNullOrWhiteSpace guard)");
    }

    [Fact]
    public void WithConfigOnlyGatewayUrl_SessionWorker_IsRegistered()
    {
        using var env = new EnvScope()
            .Set("REEVE_GATEWAY_URL", null)
            .Set("DOTNET_REEVE_GATEWAY_URL", "not-a-real-gateway-url");

        Environment.GetEnvironmentVariable("REEVE_GATEWAY_URL").Should().BeNull(
            "the un-prefixed process variable must be unset so this exercises the configuration-only path");

        using var factory = new WebApplicationFactory<Program>();

        WorkerRegistered(factory).Should().BeTrue(
            "a gateway URL supplied only through IConfiguration must register the worker (registration reads env-then-config like the worker)");
    }
}
