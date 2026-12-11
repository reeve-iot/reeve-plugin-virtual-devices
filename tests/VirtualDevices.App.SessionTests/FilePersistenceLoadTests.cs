using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using VirtualDevices.App.Models;
using VirtualDevices.App.Services;

namespace VirtualDevices.App.SessionTests;

public sealed class FilePersistenceLoadTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), $"vd-load-{Guid.NewGuid():N}");
    private readonly RecordingLogger logger = new();

    public FilePersistenceLoadTests() => Directory.CreateDirectory(directory);

    public void Dispose() => Directory.Delete(directory, recursive: true);

    private string Write(string content)
    {
        var path = Path.Combine(directory, "devices.json");
        File.WriteAllText(path, content);
        return path;
    }

    private VirtualDeviceFilePersistence Persistence(string path) => new(path, logger);

    private static VirtualDeviceDto Light(string id, string name = "Lamp")
    {
        var now = DateTimeOffset.UtcNow;
        return new VirtualDeviceDto(id, name, "Light", true, JsonSerializer.SerializeToElement(new { on = true }), null, null, [], null, now, now, []);
    }

    private static string Serialize(params VirtualDeviceDto[] devices) =>
        JsonSerializer.Serialize<IReadOnlyCollection<VirtualDeviceDto>>(devices, VirtualJsonContext.Default.IReadOnlyCollectionVirtualDeviceDto);

    [Fact]
    public void A_missing_file_restores_nothing_and_logs_nothing()
    {
        var store = new VirtualDeviceStore();

        Persistence(Path.Combine(directory, "absent.json")).LoadInto(store);

        store.GetAll().Should().BeEmpty();
        logger.Entries.Should().BeEmpty();
    }

    [Fact]
    public void An_empty_snapshot_restores_nothing_and_logs_nothing()
    {
        var store = new VirtualDeviceStore();

        Persistence(Write("[]")).LoadInto(store);

        store.GetAll().Should().BeEmpty();
        logger.Entries.Should().BeEmpty();
    }

    [Fact]
    public void A_snapshot_is_restored_and_the_count_is_logged()
    {
        var store = new VirtualDeviceStore();
        var path = Write(Serialize(Light("a"), Light("b")));

        Persistence(path).LoadInto(store);

        store.GetAll().Select(d => d.SourceId).Should().Equal("a", "b");
        logger.Entries.Should().Equal((LogLevel.Information, $"Restored 2 virtual device(s) from {path}."));
    }

    [Fact]
    public void A_device_the_store_refuses_is_skipped_with_its_reason_and_the_rest_is_restored()
    {
        var store = new VirtualDeviceStore();
        var path = Write(Serialize(Light("a"), Light("bad") with { DeviceType = null! }, Light("c")));

        Persistence(path).LoadInto(store);

        store.GetAll().Select(d => d.SourceId).Should().Equal("a", "c");
        logger.Entries.Should().Equal(
            (LogLevel.Warning, $"Skipped a virtual device in {path}: Every device needs a deviceType."),
            (LogLevel.Information, $"Restored 2 virtual device(s) from {path}."));
    }

    [Fact]
    public void A_snapshot_that_is_not_json_is_survived_with_a_warning()
    {
        var store = new VirtualDeviceStore();
        var path = Write("{ not json");

        Persistence(path).LoadInto(store);

        store.GetAll().Should().BeEmpty();
        logger.Entries.Should().ContainSingle().Which.Should().Be(
            (LogLevel.Warning, $"Failed to restore virtual devices from {path}; starting without a snapshot."));
    }

    private sealed class RecordingLogger : ILogger<VirtualDeviceFilePersistence>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
