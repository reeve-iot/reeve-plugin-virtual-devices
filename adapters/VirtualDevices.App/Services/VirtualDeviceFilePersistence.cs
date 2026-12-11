using System.Text.Json;
using Microsoft.Extensions.Logging;
using VirtualDevices.App.Models;

namespace VirtualDevices.App.Services;

public sealed class VirtualDeviceFilePersistence
{
    private readonly string? path;
    private readonly ILogger<VirtualDeviceFilePersistence> logger;
    private readonly SemaphoreSlim writeLock = new(1, 1);

    public VirtualDeviceFilePersistence(string? path, ILogger<VirtualDeviceFilePersistence> logger)
    {
        this.path = string.IsNullOrWhiteSpace(path) ? null : path.Trim();
        this.logger = logger;
    }

    public bool Enabled => path is not null;

    public void LoadInto(VirtualDeviceStore store)
    {
        if (path is null || !File.Exists(path))
        {
            return;
        }

        try
        {
            using var stream = File.OpenRead(path);
            var devices = JsonSerializer.Deserialize(stream, VirtualJsonContext.Default.IReadOnlyCollectionVirtualDeviceDto);
            if (devices is { Count: > 0 })
            {
                var restored = Restore(store, devices);
                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation("Restored {Count} virtual device(s) from {Path}.", restored, path);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Failed to restore virtual devices from {Path}; starting without a snapshot.", path);
        }
    }

    private int Restore(VirtualDeviceStore store, IReadOnlyCollection<VirtualDeviceDto> devices)
    {
        var restored = 0;
        foreach (var device in devices)
        {
            try
            {
                restored += store.Import([device], replaceExisting: true).Count;
            }
            catch (InvalidOperationException ex)
            {
                if (logger.IsEnabled(LogLevel.Warning))
                {
                    logger.LogWarning("Skipped a virtual device in {Path}: {Reason}", path, ex.Message);
                }
            }
        }

        return restored;
    }

    public async Task SaveAsync(VirtualDeviceStore store, CancellationToken cancellationToken)
    {
        if (path is null)
        {
            return;
        }

        await writeLock.WaitAsync(cancellationToken);
        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempPath = path + ".tmp";
            await using (var stream = File.Create(tempPath))
            {
                await JsonSerializer.SerializeAsync(stream, store.GetAll(), VirtualJsonContext.Default.IReadOnlyCollectionVirtualDeviceDto, cancellationToken);
            }

            File.Move(tempPath, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Failed to persist virtual devices to {Path}.", path);
        }
        finally
        {
            writeLock.Release();
        }
    }
}
