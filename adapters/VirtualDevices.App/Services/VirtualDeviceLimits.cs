namespace VirtualDevices.App.Services;

public static class VirtualDeviceLimits
{
    /// <summary>The largest request body Kestrel accepts. The demo home's whole scenario export is far below it.</summary>
    public const long MaxRequestBodyBytes = 1024 * 1024;

    /// <summary>Events buffered for one event-stream client before the oldest are dropped.</summary>
    public const int EventStreamBufferSize = 256;
}
