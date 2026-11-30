using System.Text.Json;
using AwesomeAssertions;
using VirtualDevices.App.Services;

namespace VirtualDevices.App.SessionTests;

public sealed class SessionContractTests
{
    [Fact]
    public void TryParseSetEnvelope_ValidEnvelope_ReturnsTrimmedSourceId_AndPatch()
    {
        var json = """{ "sourceId": "  living-room-floor-lamp  ", "patch": { "on": true, "brightness": 42 } }""";

        var ok = VirtualDeviceSessionContract.TryParseSetEnvelope(json, out var sourceId, out var patch);

        ok.Should().BeTrue();
        sourceId.Should().Be("living-room-floor-lamp", "the source id is trimmed");
        patch.ValueKind.Should().Be(JsonValueKind.Object);
        patch.GetProperty("on").GetBoolean().Should().BeTrue();
        patch.GetProperty("brightness").GetInt32().Should().Be(42);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("[1,2,3]")]
    [InlineData("\"just-a-string\"")]
    [InlineData("42")]
    [InlineData("{}")]
    [InlineData("{\"patch\":{\"on\":true}}")]
    [InlineData("{\"sourceId\":\"x\"}")]
    [InlineData("{\"sourceId\":\"x\",\"patch\":42}")]
    [InlineData("{\"sourceId\":\"x\",\"patch\":\"nope\"}")]
    [InlineData("{\"sourceId\":123,\"patch\":{}}")]
    [InlineData("{\"sourceId\":\"\",\"patch\":{}}")]
    [InlineData("{\"sourceId\":\"   \",\"patch\":{}}")]
    public void TryParseSetEnvelope_Invalid_ReturnsFalse_NeverThrows(string? payload)
    {
        var act = () => VirtualDeviceSessionContract.TryParseSetEnvelope(payload, out _, out _);

        bool result = false;
        act.Should().NotThrow();
        result = VirtualDeviceSessionContract.TryParseSetEnvelope(payload, out var sourceId, out _);
        result.Should().BeFalse();
        sourceId.Should().BeEmpty();
    }

    [Fact]
    public void BuildSetEnvelope_RoundTrips_ThroughTryParse()
    {
        using var patchDoc = JsonDocument.Parse("""{ "state": "OPEN", "position": 100 }""");

        var envelope = VirtualDeviceSessionContract.BuildSetEnvelope("garage-door", patchDoc.RootElement);

        var ok = VirtualDeviceSessionContract.TryParseSetEnvelope(envelope, out var sourceId, out var patch);
        ok.Should().BeTrue();
        sourceId.Should().Be("garage-door");
        patch.GetProperty("state").GetString().Should().Be("OPEN");
        patch.GetProperty("position").GetInt32().Should().Be(100);
    }
}
