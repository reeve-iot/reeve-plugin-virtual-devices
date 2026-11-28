using Reeve.PluginAbstractions;

namespace Reeve.Plugins.VirtualDevices;

public sealed class VirtualDevicesPluginFactory : IPluginFactory
{
    public string PluginTypeId => "virtual-devices";
    public string DisplayName => "Virtual Devices";
    public string Description => "Integrates Reeve with the local virtual device test harness.";
    public PluginCategory Category => PluginCategory.Input;

    public IReadOnlyList<string> RequestedPermissions => new[] { PluginPermissions.WorkloadsCommand };

    public IReadOnlyCollection<PluginConfigField> ConfigurationSchema => [];

    public IReevePlugin Create(Guid instanceId, IReadOnlyDictionary<string, string> config, IPluginHostServices host) =>
        new VirtualDevicesPlugin(instanceId, config, host);
}
