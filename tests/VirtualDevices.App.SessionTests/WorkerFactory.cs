using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using VirtualDevices.App.Services;

namespace VirtualDevices.App.SessionTests;

internal static class WorkerFactory
{
    public static VirtualDeviceSessionWorker Create(VirtualDeviceStore store, VirtualDeviceEventBus bus) =>
        new(store, bus, new ConfigurationBuilder().Build(), NullLogger<VirtualDeviceSessionWorker>.Instance);
}
