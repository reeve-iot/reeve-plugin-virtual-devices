using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using VirtualDevices.App.Models;
using VirtualDevices.App.Services;

namespace VirtualDevices.App.SessionTests;

public sealed partial class WireGoldenTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "vd-golden-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public async Task PersistedSnapshot_MatchesTheGolden()
    {
        var actual = await WireScenario.PersistedFileAsync(Path.Combine(_dir, "devices.json"));

        actual.Should().Be(Golden("PersistedFile.golden.json"));
    }

    [Fact]
    public async Task PersistedSnapshot_LoadsAndIsRewrittenUnchanged()
    {
        var persisted = Golden("PersistedFile.sample.json");
        var inputPath = Path.Combine(_dir, "in", "devices.json");
        Directory.CreateDirectory(Path.GetDirectoryName(inputPath)!);
        await File.WriteAllTextAsync(inputPath, persisted, new UTF8Encoding(false));
        var store = new VirtualDeviceStore();

        new VirtualDeviceFilePersistence(inputPath, NullLogger<VirtualDeviceFilePersistence>.Instance).LoadInto(store);

        store.GetAll().Should().HaveCount(47);
        store.TryGet("rich-persisted", out var rich).Should().BeTrue();
        var expected = WireScenario.FixedDevices().Single(d => d.SourceId == "rich-persisted");
        rich.FriendlyName.Should().Be(expected.FriendlyName);
        rich.Online.Should().BeFalse();
        JsonElement.DeepEquals(rich.State, expected.State).Should().BeTrue();
        JsonElement.DeepEquals(rich.Metadata!.Value, expected.Metadata!.Value).Should().BeTrue();
        rich.CreatedAtUtc.Should().Be(expected.CreatedAtUtc);
        rich.CreatedAtUtc.Offset.Should().Be(expected.CreatedAtUtc.Offset);
        rich.RecentCommands.Select(c => (c.CommandName, c.PayloadJson?.GetRawText(), c.ClientId, c.ReceivedAtUtc, c.ReceivedAtUtc.Offset))
            .Should().Equal(expected.RecentCommands.Select(c => (c.CommandName, c.PayloadJson?.GetRawText(), c.ClientId, c.ReceivedAtUtc, c.ReceivedAtUtc.Offset)));

        var outputPath = Path.Combine(_dir, "out", "devices.json");
        await new VirtualDeviceFilePersistence(outputPath, NullLogger<VirtualDeviceFilePersistence>.Instance).SaveAsync(store, CancellationToken.None);

        WithoutUpdatedAt(await File.ReadAllTextAsync(outputPath)).Should().Be(WithoutUpdatedAt(persisted),
            "a reload refreshes updatedAtUtc and must leave every other byte as it was written");
    }

    [Fact]
    public async Task DiscoveryMetadata_MatchesTheGolden()
    {
        (await WireScenario.DiscoveryMetadataAsync()).Should().Be(Golden("DiscoveryMetadata.golden.txt"));
    }

    [Fact]
    public async Task HttpAndSse_MatchTheGolden()
    {
        using var env = SimulatorEnv();
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var transcript = await WireScenario.HttpTranscriptAsync(client, factory.Services.GetRequiredService<VirtualDeviceEventBus>());

        transcript.Should().Be(Golden("HttpTranscript.golden.txt"),
            "the HTTP JSON options resolve only from VirtualJsonContext, so an unregistered type fails here");
    }

    [Theory]
    [InlineData("Production", true)]
    [InlineData("Development", false)]
    public async Task BindingErrors_MatchTheGolden(string environment, bool fullBodies)
    {
        using var env = SimulatorEnv();
        using var baseFactory = new WebApplicationFactory<Program>();
        using var factory = baseFactory.WithWebHostBuilder(b => b.UseEnvironment(environment));
        using var client = factory.CreateClient();

        var transcript = await WireScenario.BindingErrorTranscriptAsync(client, fullBodies);

        transcript.Should().Be(Golden($"BindingErrors.{environment}.golden.txt"));
    }

    private static EnvScope SimulatorEnv() => new EnvScope()
        .Set("REEVE_GATEWAY_URL", null)
        .Set("VIRTUAL_DEVICES_HEARTBEAT_SECONDS", "0")
        .Set("VIRTUAL_DEVICES_DATA_PATH", null)
        .Set("VIRTUAL_DEVICES_SEED_ON_START", null)
        .Set("VIRTUAL_DEVICES_API_KEY", null);

    private static string WithoutUpdatedAt(string json) => UpdatedAt().Replace(json, "\"updatedAtUtc\":\"<updated>\"");

    private static string Golden(string name)
    {
        var asm = Assembly.GetExecutingAssembly();
        var resource = asm.GetManifestResourceNames().Single(n => n.EndsWith("." + name, StringComparison.Ordinal));
        using var stream = asm.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    [GeneratedRegex("\"updatedAtUtc\":\"[^\"]+\"")]
    private static partial Regex UpdatedAt();
}
