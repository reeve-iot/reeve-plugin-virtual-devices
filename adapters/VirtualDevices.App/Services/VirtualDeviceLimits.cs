using System.Text.Json;
using VirtualDevices.App.Models;

namespace VirtualDevices.App.Services;

public static class VirtualDeviceLimits
{
    /// <summary>The largest request body Kestrel accepts.</summary>
    public const long MaxRequestBodyBytes = 4 * 1024 * 1024;

    /// <summary>Events buffered for one event-stream client before the oldest are dropped.</summary>
    public const int EventStreamBufferSize = 256;

    /// <summary>
    /// The largest serialized device. The session sends each device as one discovery entry whose metadata carries the
    /// device JSON as an escaped string, and the gateway refuses an entry above its 1 MiB frame limit, which would stop
    /// every snapshot. Escaping can grow the JSON about sixfold, so a device stays well below that.
    /// </summary>
    public const int MaxDeviceBytes = 64 * 1024;

    public static int SerializedSize(VirtualDeviceDto device) =>
        JsonSerializer.SerializeToUtf8Bytes(device, VirtualJsonContext.Default.VirtualDeviceDto).Length;

    public static bool Fits(VirtualDeviceDto device) => SerializedSize(device) <= MaxDeviceBytes;

    public static VirtualDeviceDto EnsureFits(VirtualDeviceDto device)
    {
        var size = SerializedSize(device);
        return size <= MaxDeviceBytes ? device : throw new VirtualDeviceTooLargeException(device.SourceId, size);
    }
}

public sealed class VirtualDeviceTooLargeException(string sourceId, int size)
    : InvalidOperationException(
        $"Virtual device '{sourceId}' would be {size} bytes as JSON, above the limit of {VirtualDeviceLimits.MaxDeviceBytes} bytes.");
