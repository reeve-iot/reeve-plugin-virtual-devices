using Reeve.Contracts.Devices.Canonical;
using Reeve.Contracts.Devices.Canonical.Generated;
using Reeve.PluginAbstractions;
using Reeve.PluginAuthoring.Building;

using CanonicalDeviceType = Reeve.Contracts.Devices.Canonical.DeviceType;

namespace Reeve.Plugins.VirtualDevices.ParityTests;

public static class DescriptorParityHelper
{
    private static CapabilityAvailabilityDescriptor WithDeclarations(
        CapabilityAvailabilityDescriptor descriptor, string key, IReadOnlyCollection<DiscoveredSwitchChannel> channels)
    {
        var declarations = channels.Select(c => new ChannelDeclaration(c.Index, c.SourceId, c.Name, c.IsControllable)).ToArray();
        var capability = new CapabilityAvailability(key, CapabilityKind.Channel,
            channels.Any(channel => channel.IsControllable), key)
        {
            Channels = declarations,
            ChannelLabels = channels.Select(channel => new ChannelLabel(channel.Index, channel.Name)).ToArray()
        };
        return descriptor with
        {
            Capabilities = descriptor.Capabilities.Append(capability).ToArray()
        };
    }

    public static CapabilityAvailabilityDescriptor? BuildCapabilityDescriptor(TypedDiscoveredDevice device)
    {
        switch (device)
        {
            case DiscoveredLightDevice light:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.Light)
                    .Toggle("light.isOn", light.State.IsControllable);
                if (light.Brightness != null) b.Number("light.brightness", light.Brightness.IsControllable, light.Brightness.MinValue, light.Brightness.MaxValue, light.Brightness.Step);
                if (light.ColorTemperature != null) b.Number("light.colorTemperature", light.ColorTemperature.IsControllable, light.ColorTemperature.MinValue, light.ColorTemperature.MaxValue, light.ColorTemperature.Step);
                if (light.Color != null) b.Color("light.color", light.Color.IsControllable);
                if (light.Effect != null) b.OpenEnum("light.effect", light.Effect.IsControllable, light.Effect.AllowedValues);
                if (light.Transition != null) b.Number("light.transition", light.Transition.IsControllable, light.Transition.MinValue, light.Transition.MaxValue, light.Transition.Step);
                if (light.ColorMode != null) b.OpenEnum("light.colorMode", light.ColorMode.IsControllable, light.ColorMode.AllowedValues);
                return b.Build();
            }
            case DiscoveredSwitchDevice sw:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.Switch);
                if (sw.Backlight != null) b.Toggle("switch.backlight", sw.Backlight.IsControllable);
                if (sw.PowerOnBehavior != null) b.Enum("switch.powerOnBehavior", sw.PowerOnBehavior.IsControllable, NarrowedTokens(CanonicalDeviceType.Switch, "switch.powerOnBehavior", sw.PowerOnBehavior));
                if (sw.ChildLock != null) b.Enum("switch.childLock", sw.ChildLock.IsControllable, NarrowedTokens(CanonicalDeviceType.Switch, "switch.childLock", sw.ChildLock));
                if (sw.IndicatorMode != null) b.OpenEnum("switch.indicatorMode", sw.IndicatorMode.IsControllable, sw.IndicatorMode.AllowedValues);
                return WithDeclarations(b.Build(), "switch.channels", sw.Channels);
            }
            case DiscoveredOutletDevice outlet:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.Outlet);
                if (outlet.PowerWatts != null) b.Number("outlet.power.power", outlet.PowerWatts.IsControllable, outlet.PowerWatts.MinValue, outlet.PowerWatts.MaxValue, outlet.PowerWatts.Step);
                if (outlet.EnergyKWh != null) b.Number("outlet.power.energy", outlet.EnergyKWh.IsControllable, outlet.EnergyKWh.MinValue, outlet.EnergyKWh.MaxValue, outlet.EnergyKWh.Step);
                if (outlet.VoltageVolts != null) b.Number("outlet.power.voltage", outlet.VoltageVolts.IsControllable, outlet.VoltageVolts.MinValue, outlet.VoltageVolts.MaxValue, outlet.VoltageVolts.Step);
                if (outlet.CurrentAmperes != null) b.Number("outlet.power.current", outlet.CurrentAmperes.IsControllable, outlet.CurrentAmperes.MinValue, outlet.CurrentAmperes.MaxValue, outlet.CurrentAmperes.Step);
                if (outlet.Backlight != null) b.Toggle("outlet.backlight", outlet.Backlight.IsControllable);
                if (outlet.PowerOnBehavior != null) b.Enum("outlet.powerOnBehavior", outlet.PowerOnBehavior.IsControllable, NarrowedTokens(CanonicalDeviceType.Outlet, "outlet.powerOnBehavior", outlet.PowerOnBehavior));
                if (outlet.ChildLock != null) b.Enum("outlet.childLock", outlet.ChildLock.IsControllable, NarrowedTokens(CanonicalDeviceType.Outlet, "outlet.childLock", outlet.ChildLock));
                if (outlet.IndicatorMode != null) b.OpenEnum("outlet.indicatorMode", outlet.IndicatorMode.IsControllable, outlet.IndicatorMode.AllowedValues);
                return WithDeclarations(b.Build(), "outlet.channels", outlet.Channels);
            }
            case DiscoveredSensorDevice sensor:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.Sensor);
                if (sensor.Temperature != null) b.Number("sensor.temperature", sensor.Temperature.IsControllable, sensor.Temperature.MinValue, sensor.Temperature.MaxValue, sensor.Temperature.Step);
                if (sensor.Humidity != null) b.Number("sensor.humidity", sensor.Humidity.IsControllable, sensor.Humidity.MinValue, sensor.Humidity.MaxValue, sensor.Humidity.Step);
                if (sensor.Illuminance != null) b.Number("sensor.illuminance", sensor.Illuminance.IsControllable, sensor.Illuminance.MinValue, sensor.Illuminance.MaxValue, sensor.Illuminance.Step);
                if (sensor.MotionDetected != null) b.Toggle("sensor.motionDetected", sensor.MotionDetected.IsControllable);
                if (sensor.BatteryLow != null) b.Toggle("sensor.batteryLow", sensor.BatteryLow.IsControllable);
                if (sensor.BatteryLevel != null) b.Number("sensor.batteryLevel", sensor.BatteryLevel.IsControllable, sensor.BatteryLevel.MinValue, sensor.BatteryLevel.MaxValue, sensor.BatteryLevel.Step);
                if (sensor.ContactOpen != null) b.Toggle("sensor.contactOpen", sensor.ContactOpen.IsControllable);
                if (sensor.Co2 != null) b.Number("sensor.co2", sensor.Co2.IsControllable, sensor.Co2.MinValue, sensor.Co2.MaxValue, sensor.Co2.Step);
                if (sensor.Voc != null) b.Number("sensor.voc", sensor.Voc.IsControllable, sensor.Voc.MinValue, sensor.Voc.MaxValue, sensor.Voc.Step);
                if (sensor.Pm1 != null) b.Number("sensor.pm1", sensor.Pm1.IsControllable, sensor.Pm1.MinValue, sensor.Pm1.MaxValue, sensor.Pm1.Step);
                if (sensor.Pm25 != null) b.Number("sensor.pm25", sensor.Pm25.IsControllable, sensor.Pm25.MinValue, sensor.Pm25.MaxValue, sensor.Pm25.Step);
                if (sensor.Pm10 != null) b.Number("sensor.pm10", sensor.Pm10.IsControllable, sensor.Pm10.MinValue, sensor.Pm10.MaxValue, sensor.Pm10.Step);
                if (sensor.Formaldehyde != null) b.Number("sensor.formaldehyde", sensor.Formaldehyde.IsControllable, sensor.Formaldehyde.MinValue, sensor.Formaldehyde.MaxValue, sensor.Formaldehyde.Step);
                if (sensor.AirQualityIndex != null) b.Number("sensor.airQualityIndex", sensor.AirQualityIndex.IsControllable, sensor.AirQualityIndex.MinValue, sensor.AirQualityIndex.MaxValue, sensor.AirQualityIndex.Step);
                if (sensor.SoilMoisture != null) b.Number("sensor.soilMoisture", sensor.SoilMoisture.IsControllable, sensor.SoilMoisture.MinValue, sensor.SoilMoisture.MaxValue, sensor.SoilMoisture.Step);
                if (sensor.Noise != null) b.Number("sensor.noise", sensor.Noise.IsControllable, sensor.Noise.MinValue, sensor.Noise.MaxValue, sensor.Noise.Step);
                if (sensor.UvIndex != null) b.Number("sensor.uvIndex", sensor.UvIndex.IsControllable, sensor.UvIndex.MinValue, sensor.UvIndex.MaxValue, sensor.UvIndex.Step);
                if (sensor.Power != null) b.Number("sensor.power", sensor.Power.IsControllable, sensor.Power.MinValue, sensor.Power.MaxValue, sensor.Power.Step);
                if (sensor.Energy != null) b.Number("sensor.energy", sensor.Energy.IsControllable, sensor.Energy.MinValue, sensor.Energy.MaxValue, sensor.Energy.Step);
                if (sensor.Voltage != null) b.Number("sensor.voltage", sensor.Voltage.IsControllable, sensor.Voltage.MinValue, sensor.Voltage.MaxValue, sensor.Voltage.Step);
                if (sensor.Current != null) b.Number("sensor.current", sensor.Current.IsControllable, sensor.Current.MinValue, sensor.Current.MaxValue, sensor.Current.Step);
                if (sensor.OccupancyDetected != null) b.Toggle("sensor.occupancyDetected", sensor.OccupancyDetected.IsControllable);
                if (sensor.PresenceDetected != null) b.Toggle("sensor.presenceDetected", sensor.PresenceDetected.IsControllable);
                if (sensor.LeakDetected != null) b.Toggle("sensor.leakDetected", sensor.LeakDetected.IsControllable);
                if (sensor.VibrationDetected != null) b.Toggle("sensor.vibrationDetected", sensor.VibrationDetected.IsControllable);
                if (sensor.TamperDetected != null) b.Toggle("sensor.tamperDetected", sensor.TamperDetected.IsControllable);
                if (sensor.GasDetected != null) b.Toggle("sensor.gasDetected", sensor.GasDetected.IsControllable);
                if (sensor.Pressure != null) b.Number("sensor.pressure", sensor.Pressure.IsControllable, sensor.Pressure.MinValue, sensor.Pressure.MaxValue, sensor.Pressure.Step);
                if (sensor.LinkQuality != null) b.Number("sensor.linkQuality", sensor.LinkQuality.IsControllable, sensor.LinkQuality.MinValue, sensor.LinkQuality.MaxValue, sensor.LinkQuality.Step);
                return b.Build();
            }
            case DiscoveredClimateDevice climate:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.Climate);
                if (climate.CurrentTemperature != null) b.Number("climate.currentTemperature", climate.CurrentTemperature.IsControllable, climate.CurrentTemperature.MinValue, climate.CurrentTemperature.MaxValue, climate.CurrentTemperature.Step);
                if (climate.TargetTemperature != null) b.Number("climate.targetTemperature", climate.TargetTemperature.IsControllable, climate.TargetTemperature.MinValue, climate.TargetTemperature.MaxValue, climate.TargetTemperature.Step);
                if (climate.Mode != null) b.Enum("climate.mode", climate.Mode.IsControllable, NarrowedTokens(CanonicalDeviceType.Climate, "climate.mode", climate.Mode));
                if (climate.RunningState != null) b.Enum("climate.runningState", climate.RunningState.IsControllable, NarrowedTokens(CanonicalDeviceType.Climate, "climate.runningState", climate.RunningState));
                if (climate.LocalTemperatureCalibration != null) b.Number("climate.localTemperatureCalibration", climate.LocalTemperatureCalibration.IsControllable, climate.LocalTemperatureCalibration.MinValue, climate.LocalTemperatureCalibration.MaxValue, climate.LocalTemperatureCalibration.Step);
                if (climate.Preset != null) b.Enum("climate.preset", climate.Preset.IsControllable, NarrowedTokens(CanonicalDeviceType.Climate, "climate.preset", climate.Preset));
                if (climate.Position != null) b.Number("climate.position", climate.Position.IsControllable, climate.Position.MinValue, climate.Position.MaxValue, climate.Position.Step);
                if (climate.BatteryLow != null) b.Toggle("climate.batteryLow", climate.BatteryLow.IsControllable);
                if (climate.BatteryLevel != null) b.Number("climate.batteryLevel", climate.BatteryLevel.IsControllable, climate.BatteryLevel.MinValue, climate.BatteryLevel.MaxValue, climate.BatteryLevel.Step);
                if (climate.WorkdaysSchedule != null) b.Text("climate.workdaysSchedule", climate.WorkdaysSchedule.IsControllable);
                if (climate.HolidaysSchedule != null) b.Text("climate.holidaysSchedule", climate.HolidaysSchedule.IsControllable);
                if (climate.ChildLock != null) b.Enum("climate.childLock", climate.ChildLock.IsControllable, NarrowedTokens(CanonicalDeviceType.Climate, "climate.childLock", climate.ChildLock));
                if (climate.AwayMode != null) b.Enum("climate.awayMode", climate.AwayMode.IsControllable, NarrowedTokens(CanonicalDeviceType.Climate, "climate.awayMode", climate.AwayMode));
                if (climate.AutoLock != null) b.Enum("climate.autoLock", climate.AutoLock.IsControllable, NarrowedTokens(CanonicalDeviceType.Climate, "climate.autoLock", climate.AutoLock));
                if (climate.WindowDetection != null) b.Enum("climate.windowDetection", climate.WindowDetection.IsControllable, NarrowedTokens(CanonicalDeviceType.Climate, "climate.windowDetection", climate.WindowDetection));
                if (climate.EcoTemperature != null) b.Number("climate.ecoTemperature", climate.EcoTemperature.IsControllable, climate.EcoTemperature.MinValue, climate.EcoTemperature.MaxValue, climate.EcoTemperature.Step);
                if (climate.ComfortTemperature != null) b.Number("climate.comfortTemperature", climate.ComfortTemperature.IsControllable, climate.ComfortTemperature.MinValue, climate.ComfortTemperature.MaxValue, climate.ComfortTemperature.Step);
                if (climate.AwayPresetTemperature != null) b.Number("climate.awayPresetTemperature", climate.AwayPresetTemperature.IsControllable, climate.AwayPresetTemperature.MinValue, climate.AwayPresetTemperature.MaxValue, climate.AwayPresetTemperature.Step);
                if (climate.BoostTime != null) b.Number("climate.boostTime", climate.BoostTime.IsControllable, climate.BoostTime.MinValue, climate.BoostTime.MaxValue, climate.BoostTime.Step);
                if (climate.AwayPresetDays != null) b.Number("climate.awayPresetDays", climate.AwayPresetDays.IsControllable, climate.AwayPresetDays.MinValue, climate.AwayPresetDays.MaxValue, climate.AwayPresetDays.Step);
                if (climate.Week != null) b.Enum("climate.week", climate.Week.IsControllable, NarrowedTokens(CanonicalDeviceType.Climate, "climate.week", climate.Week));
                if (climate.HeatingSetpoint != null) b.Number("climate.heatingSetpoint", climate.HeatingSetpoint.IsControllable, climate.HeatingSetpoint.MinValue, climate.HeatingSetpoint.MaxValue, climate.HeatingSetpoint.Step);
                if (climate.CoolingSetpoint != null) b.Number("climate.coolingSetpoint", climate.CoolingSetpoint.IsControllable, climate.CoolingSetpoint.MinValue, climate.CoolingSetpoint.MaxValue, climate.CoolingSetpoint.Step);
                if (climate.CurrentHumidity != null) b.Number("climate.currentHumidity", climate.CurrentHumidity.IsControllable, climate.CurrentHumidity.MinValue, climate.CurrentHumidity.MaxValue, climate.CurrentHumidity.Step);
                if (climate.TargetHumidity != null) b.Number("climate.targetHumidity", climate.TargetHumidity.IsControllable, climate.TargetHumidity.MinValue, climate.TargetHumidity.MaxValue, climate.TargetHumidity.Step);
                if (climate.FanMode != null) b.Enum("climate.fanMode", climate.FanMode.IsControllable, NarrowedTokens(CanonicalDeviceType.Climate, "climate.fanMode", climate.FanMode));
                if (climate.SwingMode != null) b.Enum("climate.swingMode", climate.SwingMode.IsControllable, NarrowedTokens(CanonicalDeviceType.Climate, "climate.swingMode", climate.SwingMode));
                if (climate.SwingHorizontalMode != null) b.Enum("climate.swingHorizontalMode", climate.SwingHorizontalMode.IsControllable, NarrowedTokens(CanonicalDeviceType.Climate, "climate.swingHorizontalMode", climate.SwingHorizontalMode));
                return b.Build();
            }
            case DiscoveredCoverDevice cover:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.Cover)
                    .Number("cover.position", cover.Position.IsControllable, cover.Position.MinValue, cover.Position.MaxValue, cover.Position.Step);
                if (cover.StateControl != null) b.Enum("cover.state", cover.StateControl.IsControllable, NarrowedTokens(CanonicalDeviceType.Cover, "cover.state", cover.StateControl));
                if (cover.Moving != null) b.Toggle("cover.moving", cover.Moving.IsControllable);
                if (cover.TiltAngle != null) b.Number("cover.tiltAngle", cover.TiltAngle.IsControllable, cover.TiltAngle.MinValue, cover.TiltAngle.MaxValue, cover.TiltAngle.Step);
                if (cover.BatteryLow != null) b.Toggle("cover.batteryLow", cover.BatteryLow.IsControllable);
                if (cover.TiltPercent != null) b.Number("cover.tiltPercent", cover.TiltPercent.IsControllable, cover.TiltPercent.MinValue, cover.TiltPercent.MaxValue, cover.TiltPercent.Step);
                if (cover.DeviceClass != null) b.Enum("cover.deviceClass", false, NarrowedTokens(CanonicalDeviceType.Cover, "cover.deviceClass", cover.DeviceClass));
                return b.Build();
            }
            case DiscoveredLockDevice lockDev:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.Lock)
                    .Enum("lock.lockState", lockDev.LockState.IsControllable, NarrowedTokens(CanonicalDeviceType.Lock, "lock.lockState", lockDev.LockState));
                if (lockDev.BatteryLevel != null) b.Number("lock.batteryLevel", lockDev.BatteryLevel.IsControllable, lockDev.BatteryLevel.MinValue, lockDev.BatteryLevel.MaxValue, lockDev.BatteryLevel.Step);
                if (lockDev.BatteryLow != null) b.Toggle("lock.batteryLow", lockDev.BatteryLow.IsControllable);
                if (lockDev.DoorState != null) b.Enum("lock.doorState", false, NarrowedTokens(CanonicalDeviceType.Lock, "lock.doorState", lockDev.DoorState));
                if (lockDev.ChangedBy != null) b.Text("lock.changedBy", false);
                return b.Build();
            }
            case DiscoveredFanDevice fan:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.Fan)
                    .Toggle("fan.isOn", fan.State.IsControllable);
                if (fan.FanMode is { } fanMode)
                    b.Enum("fan.fanMode", fanMode.IsControllable, NarrowedTokens(CanonicalDeviceType.Fan, "fan.fanMode", fanMode));
                if (fan.Oscillating != null) b.Toggle("fan.oscillating", fan.Oscillating.IsControllable);
                if (fan.BatteryLow != null) b.Toggle("fan.batteryLow", fan.BatteryLow.IsControllable);
                if (fan.SpeedPercent != null) b.Number("fan.percent", fan.SpeedPercent.IsControllable, fan.SpeedPercent.MinValue, fan.SpeedPercent.MaxValue, fan.SpeedPercent.Step);
                if (fan.PresetMode != null) b.OpenEnum("fan.presetMode", fan.PresetMode.IsControllable, fan.PresetMode.AllowedValues);
                if (fan.Direction != null) b.Enum("fan.direction", fan.Direction.IsControllable, NarrowedTokens(CanonicalDeviceType.Fan, "fan.direction", fan.Direction));
                return b.Build();
            }
            case DiscoveredSmokeCoDetectorDevice detector:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.SmokeCoDetector);
                if (detector.Smoke != null) b.Toggle("smokecodetector.smokeDetected", detector.Smoke.IsControllable);
                if (detector.CarbonMonoxide != null) b.Toggle("smokecodetector.coDetected", detector.CarbonMonoxide.IsControllable);
                if (detector.CoPpm != null) b.Number("smokecodetector.coPpm", detector.CoPpm.IsControllable, detector.CoPpm.MinValue, detector.CoPpm.MaxValue, detector.CoPpm.Step);
                if (detector.TestMode != null) b.Toggle("smokecodetector.testMode", detector.TestMode.IsControllable);
                if (detector.BatteryLevel != null) b.Number("smokecodetector.batteryLevel", detector.BatteryLevel.IsControllable, detector.BatteryLevel.MinValue, detector.BatteryLevel.MaxValue, detector.BatteryLevel.Step);
                if (detector.BatteryLow != null) b.Toggle("smokecodetector.batteryLow", detector.BatteryLow.IsControllable);
                if (detector.EndOfLife != null) b.Toggle("smokecodetector.endOfLife", detector.EndOfLife.IsControllable);
                if (detector.FaultDetected != null) b.Toggle("smokecodetector.faultDetected", detector.FaultDetected.IsControllable);
                if (detector.Muted != null) b.Toggle("smokecodetector.muted", detector.Muted.IsControllable);
                if (detector.Sensitivity != null) b.Enum("smokecodetector.sensitivity", detector.Sensitivity.IsControllable, NarrowedTokens(CanonicalDeviceType.SmokeCoDetector, "smokecodetector.sensitivity", detector.Sensitivity));
                if (detector.AlarmState != null) b.Enum("smokecodetector.alarmState", detector.AlarmState.IsControllable, NarrowedTokens(CanonicalDeviceType.SmokeCoDetector, "smokecodetector.alarmState", detector.AlarmState));
                return b.Build();
            }
            case DiscoveredGasDetectorDevice gas:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.GasDetector);
                if (gas.GasDetected != null) b.Toggle("gasdetector.gasDetected", gas.GasDetected.IsControllable);
                if (gas.GasConcentration != null) b.Number("gasdetector.gasConcentration", gas.GasConcentration.IsControllable, gas.GasConcentration.MinValue, gas.GasConcentration.MaxValue, gas.GasConcentration.Step);
                if (gas.TestMode != null) b.Toggle("gasdetector.testMode", gas.TestMode.IsControllable);
                if (gas.BatteryLevel != null) b.Number("gasdetector.batteryLevel", gas.BatteryLevel.IsControllable, gas.BatteryLevel.MinValue, gas.BatteryLevel.MaxValue, gas.BatteryLevel.Step);
                if (gas.BatteryLow != null) b.Toggle("gasdetector.batteryLow", gas.BatteryLow.IsControllable);
                if (gas.EndOfLife != null) b.Toggle("gasdetector.endOfLife", gas.EndOfLife.IsControllable);
                if (gas.FaultDetected != null) b.Toggle("gasdetector.faultDetected", gas.FaultDetected.IsControllable);
                if (gas.Muted != null) b.Toggle("gasdetector.muted", gas.Muted.IsControllable);
                if (gas.Sensitivity != null) b.Enum("gasdetector.sensitivity", gas.Sensitivity.IsControllable, NarrowedTokens(CanonicalDeviceType.GasDetector, "gasdetector.sensitivity", gas.Sensitivity));
                if (gas.AlarmState != null) b.Enum("gasdetector.alarmState", gas.AlarmState.IsControllable, NarrowedTokens(CanonicalDeviceType.GasDetector, "gasdetector.alarmState", gas.AlarmState));
                return b.Build();
            }
            case DiscoveredValveDevice valve:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.Valve)
                    .Toggle("valve.isOpen", valve.IsOpen.IsControllable);
                if (valve.State != null) b.Enum("valve.state", valve.State.IsControllable, NarrowedTokens(CanonicalDeviceType.Valve, "valve.state", valve.State));
                if (valve.Position != null) b.Number("valve.position", valve.Position.IsControllable, valve.Position.MinValue, valve.Position.MaxValue, valve.Position.Step);
                if (valve.BatteryLow != null) b.Toggle("valve.batteryLow", valve.BatteryLow.IsControllable);
                return b.Build();
            }
            case DiscoveredSirenDevice siren:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.Siren)
                    .Toggle("siren.isOn", siren.IsOn.IsControllable);
                if (siren.Tone != null) b.OpenEnum("siren.tone", siren.Tone.IsControllable, siren.Tone.AllowedValues);
                if (siren.Volume != null) b.Number("siren.volume", siren.Volume.IsControllable, siren.Volume.MinValue, siren.Volume.MaxValue, siren.Volume.Step);
                if (siren.Duration != null) b.Number("siren.duration", siren.Duration.IsControllable, siren.Duration.MinValue, siren.Duration.MaxValue, siren.Duration.Step);
                if (siren.Strobe != null) b.Toggle("siren.strobe", siren.Strobe.IsControllable);
                return b.Build();
            }
            case DiscoveredHumidifierDevice humidifier:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.Humidifier)
                    .Toggle("humidifier.isOn", humidifier.IsOn.IsControllable);
                if (humidifier.CurrentHumidity != null) b.Number("humidifier.currentHumidity", humidifier.CurrentHumidity.IsControllable, humidifier.CurrentHumidity.MinValue, humidifier.CurrentHumidity.MaxValue, humidifier.CurrentHumidity.Step);
                if (humidifier.TargetHumidity != null) b.Number("humidifier.targetHumidity", humidifier.TargetHumidity.IsControllable, humidifier.TargetHumidity.MinValue, humidifier.TargetHumidity.MaxValue, humidifier.TargetHumidity.Step);
                if (humidifier.Mode != null) b.OpenEnum("humidifier.mode", humidifier.Mode.IsControllable, humidifier.Mode.AllowedValues);
                if (humidifier.DeviceClass != null) b.Enum("humidifier.deviceClass", false, NarrowedTokens(CanonicalDeviceType.Humidifier, "humidifier.deviceClass", humidifier.DeviceClass));
                if (humidifier.BatteryLow != null) b.Toggle("humidifier.batteryLow", humidifier.BatteryLow.IsControllable);
                return b.Build();
            }
            case DiscoveredWaterHeaterDevice waterHeater:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.WaterHeater)
                    .Toggle("waterheater.isOn", waterHeater.IsOn.IsControllable);
                if (waterHeater.CurrentTemperature != null) b.Number("waterheater.currentTemperature", waterHeater.CurrentTemperature.IsControllable, waterHeater.CurrentTemperature.MinValue, waterHeater.CurrentTemperature.MaxValue, waterHeater.CurrentTemperature.Step);
                if (waterHeater.TargetTemperature != null) b.Number("waterheater.targetTemperature", waterHeater.TargetTemperature.IsControllable, waterHeater.TargetTemperature.MinValue, waterHeater.TargetTemperature.MaxValue, waterHeater.TargetTemperature.Step);
                if (waterHeater.Mode != null) b.OpenEnum("waterheater.mode", waterHeater.Mode.IsControllable, waterHeater.Mode.AllowedValues);
                if (waterHeater.AwayMode != null) b.Toggle("waterheater.awayMode", waterHeater.AwayMode.IsControllable);
                return b.Build();
            }
            case DiscoveredVacuumDevice vacuum:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.Vacuum);
                if (vacuum.Activity != null) b.Enum("vacuum.activity", false, NarrowedTokens(CanonicalDeviceType.Vacuum, "vacuum.activity", vacuum.Activity));
                if (vacuum.Command != null) b.Enum("vacuum.command", vacuum.Command.IsControllable, NarrowedTokens(CanonicalDeviceType.Vacuum, "vacuum.command", vacuum.Command));
                if (vacuum.FanSpeed != null) b.OpenEnum("vacuum.fanSpeed", vacuum.FanSpeed.IsControllable, vacuum.FanSpeed.AllowedValues);
                if (vacuum.BatteryLevel != null) b.Number("vacuum.batteryLevel", vacuum.BatteryLevel.IsControllable, vacuum.BatteryLevel.MinValue, vacuum.BatteryLevel.MaxValue, vacuum.BatteryLevel.Step);
                return b.Build();
            }
            case DiscoveredMediaPlayerDevice media:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.MediaPlayer);
                if (media.State != null) b.Enum("mediaplayer.state", media.State.IsControllable, NarrowedTokens(CanonicalDeviceType.MediaPlayer, "mediaplayer.state", media.State));
                if (media.Volume != null) b.Number("mediaplayer.volume", media.Volume.IsControllable, media.Volume.MinValue, media.Volume.MaxValue, media.Volume.Step);
                if (media.IsMuted != null) b.Toggle("mediaplayer.isMuted", media.IsMuted.IsControllable);
                if (media.Source != null) b.OpenEnum("mediaplayer.source", media.Source.IsControllable, media.Source.AllowedValues);
                if (media.SoundMode != null) b.OpenEnum("mediaplayer.soundMode", media.SoundMode.IsControllable, media.SoundMode.AllowedValues);
                if (media.MediaTitle != null) b.Text("mediaplayer.mediaTitle", media.MediaTitle.IsControllable);
                if (media.MediaArtist != null) b.Text("mediaplayer.mediaArtist", media.MediaArtist.IsControllable);
                if (media.Command != null) b.Enum("mediaplayer.command", media.Command.IsControllable, NarrowedTokens(CanonicalDeviceType.MediaPlayer, "mediaplayer.command", media.Command));
                if (media.Position != null) b.Number("mediaplayer.position", media.Position.IsControllable, media.Position.MinValue, media.Position.MaxValue, media.Position.Step);
                if (media.Duration != null) b.Number("mediaplayer.duration", false, media.Duration.MinValue, media.Duration.MaxValue, media.Duration.Step);
                return b.Build();
            }
            case DiscoveredAlarmControlPanelDevice alarmPanel:
            {
                var b = CanonicalAvailability.For(CanonicalDeviceType.AlarmControlPanel)
                    .Enum("alarmcontrolpanel.state", alarmPanel.State.IsControllable, NarrowedTokens(CanonicalDeviceType.AlarmControlPanel, "alarmcontrolpanel.state", alarmPanel.State));
                if (alarmPanel.BatteryLow != null) b.Toggle("alarmcontrolpanel.batteryLow", alarmPanel.BatteryLow.IsControllable);
                return b.Build();
            }
            case DiscoveredSceneControllerDevice:
                return CanonicalAvailability.For(CanonicalDeviceType.SceneController).Build();

            default:
                return null;
        }
    }

    private static IReadOnlyList<string> CanonicalTokens(CanonicalDeviceType deviceType, string key)
    {
        var entry = CanonicalCapabilityCatalog.All[deviceType].First(d => d.Key == key);
        return entry.AllowedTokens
            ?? throw new InvalidOperationException(
                $"Catalog Enum capability '{key}' ({deviceType}) has no token set — the catalog is malformed.");
    }

    private static IReadOnlyList<string> NarrowedTokens(
        CanonicalDeviceType deviceType, string key, DiscoveredEnumFeature feature)
    {
        var canonical = CanonicalTokens(deviceType, key);
        var reported = new HashSet<string>(feature.AllowedValues, StringComparer.Ordinal);
        var narrowed = canonical.Where(reported.Contains).ToArray();
        return narrowed.Length > 0 ? narrowed : canonical;
    }

    private static IEnumerable<ChannelLabel> ChannelLabelsFor(IReadOnlyCollection<DiscoveredSwitchChannel> channels) =>
        channels.Select(c => new ChannelLabel(c.Index, c.Name));
}
