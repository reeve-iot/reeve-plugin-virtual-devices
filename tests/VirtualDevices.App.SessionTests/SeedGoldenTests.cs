using System.Reflection;
using System.Text.Json;
using AwesomeAssertions;
using VirtualDevices.App.Services;

namespace VirtualDevices.App.SessionTests;

public sealed class SeedGoldenTests
{
    private static readonly JsonSerializerOptions IndentedOptions = new() { WriteIndented = true };

    [Fact]
    public void Create_MatchesTheDeterminismGolden()
    {
        var actual = Normalize(SerializeSeeds());
        var expected = Normalize(ReadGolden());

        actual.Should().Be(expected,
            "the seeded demo catalog must stay byte-for-byte deterministic across versions");
    }

    [Fact]
    public void Create_HasStableDeviceCount()
    {
        VirtualDeviceSeeds.Create().Should().HaveCount(44, "the demo catalog size is part of the determinism contract");
    }

    private static string SerializeSeeds()
    {
        var norm = VirtualDeviceSeeds.Create().Select(d => new
        {
            d.SourceId,
            d.DeviceType,
            d.FriendlyName,
            d.Online,
            d.Room,
            Tags = d.Tags.OrderBy(t => t, StringComparer.Ordinal).ToArray(),
            State = d.State.GetRawText(),
            Features = d.Features?.GetRawText()
        }).ToArray();

        return JsonSerializer.Serialize(norm, IndentedOptions);
    }

    private static string ReadGolden()
    {
        var asm = Assembly.GetExecutingAssembly();
        var resource = asm.GetManifestResourceNames().Single(n => n.EndsWith("SeedGolden.json", StringComparison.Ordinal));
        using var stream = asm.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string Normalize(string s) => s.Replace("\r\n", "\n").TrimEnd();
}
