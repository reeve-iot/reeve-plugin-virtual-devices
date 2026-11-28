using Reeve.PluginAbstractions;

namespace Reeve.Plugins.VirtualDevices;

public sealed class VirtualDevicesPluginRegistration : IPluginRegistration
{
    public IReadOnlyCollection<IPluginFactory> GetPluginFactories() => [new VirtualDevicesPluginFactory()];
}
