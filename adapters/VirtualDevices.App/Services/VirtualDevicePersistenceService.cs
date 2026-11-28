using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace VirtualDevices.App.Services;

public sealed class VirtualDevicePersistenceService(
    VirtualDeviceStore store,
    VirtualDeviceEventBus events,
    VirtualDeviceFilePersistence persistence,
    ILogger<VirtualDevicePersistenceService> logger) : BackgroundService
{
    private static readonly TimeSpan DebounceWindow = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Virtual device persistence active (debounced snapshots).");
        var reader = events.Subscribe();
        var dirty = false;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await reader.WaitToReadAsync(stoppingToken);
                while (reader.TryRead(out _))
                {
                    dirty = true;
                }

                if (!dirty)
                {
                    continue;
                }

                try
                {
                    await Task.Delay(DebounceWindow, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                while (reader.TryRead(out _))
                {
                }

                await persistence.SaveAsync(store, stoppingToken);
                dirty = false;
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            events.Unsubscribe(reader);
            await persistence.SaveAsync(store, CancellationToken.None);
        }
    }
}
