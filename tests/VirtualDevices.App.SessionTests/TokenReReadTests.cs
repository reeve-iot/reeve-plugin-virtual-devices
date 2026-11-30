using AwesomeAssertions;
using Reeve.Adapters.Protocol.MockGateway;

namespace VirtualDevices.App.SessionTests;

public sealed class TokenReReadTests
{
    [Fact]
    public async Task WorkloadToken_IsReReadFromEnv_OnReconnect()
    {
        await using var h = await GatewayHarness.StartAsync(
            options: new MockGatewayOptions { AutoAckHello = true, ExpectedBearerToken = "tok-new" },
            workloadToken: "tok-old");

        var establishedWithStale = await AsyncWait.HoldsWithinAsync(
            () => h.Gateway.CurrentSession?.IsEstablished == true, timeoutMs: 2000);
        establishedWithStale.Should().BeFalse("the gateway rejects the stale token, so no session establishes");

        Environment.SetEnvironmentVariable("REEVE_WORKLOAD_TOKEN", "tok-new");

        await AsyncWait.UntilAsync(
            () => h.Gateway.CurrentSession?.IsEstablished == true,
            "after the env token is rotated to the accepted value a retry must establish (the provider re-read env live)",
            timeoutMs: 15000);
    }
}
