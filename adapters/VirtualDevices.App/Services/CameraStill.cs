using System.Reflection;

namespace VirtualDevices.App.Services;

public static class CameraStill
{
    public static ReadOnlyMemory<byte> Bytes { get; } = Load();

    private static byte[] Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("camera-still.jpg")
            ?? throw new InvalidOperationException("The camera still is not embedded in the simulator.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
