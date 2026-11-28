using System.Text.Json;
using Reeve.Contracts.Devices.Canonical;
using Reeve.PluginAbstractions;
using Reeve.PluginAuthoring.Building;
using Reeve.PluginAuthoring.Inbound;
using Reeve.PluginAuthoring.Units;
using Reeve.PluginAuthoring.Values;

namespace Reeve.Plugins.VirtualDevices;

public static class VirtualDeviceStateParser
{
    public static CanonicalDevice? Parse(
        TypedDiscoveredDevice discovered,
        Guid id,
        string sourceId,
        string friendlyName,
        string rawPayload,
        bool online,
        DateTimeOffset? lastUpdateUtc)
    {
        ArgumentNullException.ThrowIfNull(discovered);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(rawPayload);
        }
        catch (JsonException)
        {
            return null;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var payload = new VendorPayload(document.RootElement);

            return discovered switch
            {
                DiscoveredLightDevice light => ParseLight(light, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredSwitchDevice sw => ParseSwitch(sw, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredOutletDevice outlet => ParseOutlet(outlet, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredSensorDevice sensor => ParseSensor(sensor, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredClimateDevice climate => ParseClimate(climate, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredCoverDevice cover => ParseCover(cover, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredLockDevice lockDev => ParseLock(lockDev, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredFanDevice fan => ParseFan(fan, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredSmokeCoDetectorDevice detector => ParseSmokeCo(detector, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredGasDetectorDevice gas => ParseGasDetector(gas, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredValveDevice valve => ParseValve(valve, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredSirenDevice siren => ParseSiren(siren, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredHumidifierDevice humidifier => ParseHumidifier(humidifier, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredVacuumDevice vacuum => ParseVacuum(vacuum, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredAlarmControlPanelDevice alarmPanel => ParseAlarmControlPanel(alarmPanel, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredWaterHeaterDevice waterHeater => ParseWaterHeater(waterHeater, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredCameraDevice camera => ParseCamera(camera, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                DiscoveredMediaPlayerDevice media => ParseMediaPlayer(media, id, sourceId, friendlyName, payload, online, lastUpdateUtc),
                _ => null,
            };
        }
    }


    private static CanonicalDevice ParseLight(
        DiscoveredLightDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        var builder = CanonicalDeviceBuilder.Light(id, sourceId, friendlyName).Online(online).LastUpdated(ts);

        builder.IsOn(p.GetToggle(d.State.StateKey) ?? false);

        if (d.Brightness is { } brightness && p.GetDouble(brightness.StateKey) is { } raw)
        {
            var vendorMax = (int)(brightness.MaxValue ?? UnitConverters.DefaultVendorBrightnessMax);
            if (vendorMax <= 0) vendorMax = UnitConverters.DefaultVendorBrightnessMax;
            builder.WithBrightnessPercent(UnitConverters.VendorBrightnessToPercent(raw, vendorMax));
        }

        if (d.ColorTemperature is { } colorTemp)
        {
            var mireds = p.GetDouble(colorTemp.StateKey);
            if (mireds is > 0)
            {
                builder.WithColorTemperatureKelvin(UnitConverters.MiredsToKelvin(mireds.Value));
            }
        }

        if (d.Color is { } color)
        {
            var r = p.GetInt(color.RedKey);
            var g = p.GetInt(color.GreenKey);
            var b = p.GetInt(color.BlueKey);
            if (r.HasValue && g.HasValue && b.HasValue)
            {
                builder.WithColor(new ColorValue(ClampByte(r.Value), ClampByte(g.Value), ClampByte(b.Value)));
            }
        }

        if (d.Effect is { } effect)
        {
            builder.WithEffect(p.GetString(effect.StateKey));
        }

        if (d.ColorMode is { } colorMode)
        {
            builder.WithColorMode(p.GetString(colorMode.StateKey));
        }

        if (d.Transition is { } transition)
        {
            builder.WithTransition(p.GetDouble(transition.StateKey));
        }

        return builder.AddUnmapped(MapUnmapped(d.UnmappedProperties, p)).Build();
    }

    private static CanonicalDevice ParseSwitch(
        DiscoveredSwitchDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        var channels = d.Channels
            .Select(c => new SwitchChannel(c.Index, p.GetToggle(c.StateKey) ?? false, c.Name))
            .ToList();

        var backlight = d.Backlight is { } bl ? p.GetToggle(bl.StateKey) : null;
        var powerOnBehavior = d.PowerOnBehavior is { } pob
            ? p.GetMapped(pob.StateKey, PowerOnBehaviorMap)
            : null;

        return new SwitchDevice(id, sourceId, friendlyName, online, ts, channels, backlight, powerOnBehavior,
            MapUnmappedOrNull(d.UnmappedProperties, p),
            ChildLock: d.ChildLock is { } childLock ? p.GetMapped(childLock.StateKey, ChildLockMap) : null,
            IndicatorMode: d.IndicatorMode is { } indicator ? p.GetString(indicator.StateKey) : null);
    }

    private static CanonicalDevice ParseOutlet(
        DiscoveredOutletDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        var builder = CanonicalDeviceBuilder.Outlet(id, sourceId, friendlyName).Online(online).LastUpdated(ts);

        foreach (var c in d.Channels)
        {
            builder.AddChannel(c.Index, p.GetToggle(c.StateKey) ?? false, label: c.Name);
        }

        var power = PowerMetricConverters.PowerToWatts(ReadDoubleOrNull(p, d.PowerWatts?.StateKey), d.PowerWatts?.Unit);
        var energy = PowerMetricConverters.EnergyToWattHours(ReadDoubleOrNull(p, d.EnergyKWh?.StateKey), d.EnergyKWh?.Unit);
        var voltage = ReadDoubleOrNull(p, d.VoltageVolts?.StateKey);
        var current = ReadDoubleOrNull(p, d.CurrentAmperes?.StateKey);

        if (power.HasValue || energy.HasValue || voltage.HasValue || current.HasValue)
        {
            builder.WithPower(power, energy, voltage, current);
        }

        builder.WithBacklight(d.Backlight is { } backlight ? p.GetToggle(backlight.StateKey) : null);
        builder.WithPowerOnBehavior(d.PowerOnBehavior is { } powerOn ? p.GetMapped(powerOn.StateKey, PowerOnBehaviorMap) : null);
        builder.WithChildLock(d.ChildLock is { } childLock ? p.GetMapped(childLock.StateKey, ChildLockMap) : null);
        builder.WithIndicatorMode(d.IndicatorMode is { } indicator ? p.GetString(indicator.StateKey) : null);

        return builder.AddUnmapped(MapUnmapped(d.UnmappedProperties, p)).Build();
    }

    private static CanonicalDevice ParseSensor(
        DiscoveredSensorDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        return new SensorDevice(
            id, sourceId, friendlyName, online, ts,
            Temperature: ReadDoubleOrNull(p, d.Temperature?.StateKey),
            Humidity: ReadDoubleOrNull(p, d.Humidity?.StateKey),
            Illuminance: ReadDoubleOrNull(p, d.Illuminance?.StateKey),
            Pressure: ReadDoubleOrNull(p, d.Pressure?.StateKey),
            MotionDetected: d.MotionDetected is { } m ? p.GetToggle(m.StateKey) : null,
            BatteryLevel: ReadDoubleOrNull(p, d.BatteryLevel?.StateKey),
            BatteryLow: d.BatteryLow is { } bl ? p.GetToggle(bl.StateKey) : null,
            LinkQuality: d.LinkQuality is { } lq ? p.GetInt(lq.StateKey) : null,
            UnmappedProperties: MapUnmappedOrNull(d.UnmappedProperties, p),
            ContactOpen: d.ContactOpen is { } co ? p.GetToggle(co.StateKey) : null,
            Co2: ReadDoubleOrNull(p, d.Co2?.StateKey),
            Voc: ReadDoubleOrNull(p, d.Voc?.StateKey),
            Pm1: ReadDoubleOrNull(p, d.Pm1?.StateKey),
            Pm25: ReadDoubleOrNull(p, d.Pm25?.StateKey),
            Pm10: ReadDoubleOrNull(p, d.Pm10?.StateKey),
            Formaldehyde: ReadDoubleOrNull(p, d.Formaldehyde?.StateKey),
            AirQualityIndex: ReadDoubleOrNull(p, d.AirQualityIndex?.StateKey),
            SoilMoisture: ReadDoubleOrNull(p, d.SoilMoisture?.StateKey),
            Noise: ReadDoubleOrNull(p, d.Noise?.StateKey),
            UvIndex: ReadDoubleOrNull(p, d.UvIndex?.StateKey),
            Power: PowerMetricConverters.PowerToWatts(ReadDoubleOrNull(p, d.Power?.StateKey), d.Power?.Unit),
            Energy: PowerMetricConverters.EnergyToWattHours(ReadDoubleOrNull(p, d.Energy?.StateKey), d.Energy?.Unit),
            Voltage: ReadDoubleOrNull(p, d.Voltage?.StateKey),
            Current: ReadDoubleOrNull(p, d.Current?.StateKey),
            OccupancyDetected: d.OccupancyDetected is { } occ ? p.GetToggle(occ.StateKey) : null,
            PresenceDetected: d.PresenceDetected is { } pres ? p.GetToggle(pres.StateKey) : null,
            LeakDetected: d.LeakDetected is { } leak ? p.GetToggle(leak.StateKey) : null,
            VibrationDetected: d.VibrationDetected is { } vib ? p.GetToggle(vib.StateKey) : null,
            TamperDetected: d.TamperDetected is { } tam ? p.GetToggle(tam.StateKey) : null,
            GasDetected: d.GasDetected is { } gas ? p.GetToggle(gas.StateKey) : null);
    }

    private static CanonicalDevice ParseClimate(
        DiscoveredClimateDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        var builder = CanonicalDeviceBuilder.Climate(id, sourceId, friendlyName).Online(online).LastUpdated(ts);

        builder.WithCurrentTemperatureCelsius(ReadDoubleOrNull(p, d.CurrentTemperature?.StateKey));
        builder.WithTargetTemperatureCelsius(ReadDoubleOrNull(p, d.TargetTemperature?.StateKey));
        builder.WithMode(d.Mode is { } mode ? p.GetMapped(mode.StateKey, ClimateModeMap) : null);
        builder.WithRunningState(d.RunningState is { } rs ? p.GetMapped(rs.StateKey, ClimateRunningStateMap) : null);
        builder.WithPreset(d.Preset is { } preset ? p.GetMapped(preset.StateKey, ClimatePresetMap) : null);
        builder.WithLocalTemperatureCalibrationCelsius(ReadDoubleOrNull(p, d.LocalTemperatureCalibration?.StateKey));
        builder.WithPositionPercent(ReadDoubleOrNull(p, d.Position?.StateKey));
        builder.WithBatteryLow(d.BatteryLow is { } bl ? p.GetToggle(bl.StateKey) : null);
        builder.WithWorkdaysSchedule(d.WorkdaysSchedule is { } ws ? p.GetString(ws.StateKey) : null);
        builder.WithHolidaysSchedule(d.HolidaysSchedule is { } hs ? p.GetString(hs.StateKey) : null);
        builder.WithChildLock(d.ChildLock is { } cl ? p.GetMapped(cl.StateKey, ChildLockMap) : null);
        builder.WithAwayMode(d.AwayMode is { } am ? p.GetMapped(am.StateKey, EnabledDisabledMap) : null);
        builder.WithAutoLock(d.AutoLock is { } al ? p.GetMapped(al.StateKey, EnabledDisabledMap) : null);
        builder.WithWindowDetection(d.WindowDetection is { } wd ? p.GetMapped(wd.StateKey, EnabledDisabledMap) : null);
        builder.WithEcoTemperatureCelsius(ReadDoubleOrNull(p, d.EcoTemperature?.StateKey));
        builder.WithComfortTemperatureCelsius(ReadDoubleOrNull(p, d.ComfortTemperature?.StateKey));
        builder.WithAwayPresetTemperatureCelsius(ReadDoubleOrNull(p, d.AwayPresetTemperature?.StateKey));
        builder.WithBoostTimeMinutes(ReadDoubleOrNull(p, d.BoostTime?.StateKey));
        builder.WithAwayPresetDays(ReadDoubleOrNull(p, d.AwayPresetDays?.StateKey));
        builder.WithWeek(d.Week is { } week ? p.GetMapped(week.StateKey, ScheduleWeekMap) : null);
        builder.WithHeatingSetpointCelsius(ReadDoubleOrNull(p, d.HeatingSetpoint?.StateKey));
        builder.WithCoolingSetpointCelsius(ReadDoubleOrNull(p, d.CoolingSetpoint?.StateKey));
        builder.WithCurrentHumidityPercent(ReadDoubleOrNull(p, d.CurrentHumidity?.StateKey));
        builder.WithTargetHumidityPercent(ReadDoubleOrNull(p, d.TargetHumidity?.StateKey));
        builder.WithFanMode(d.FanMode is { } fm ? p.GetMapped(fm.StateKey, ClimateFanModeMap) : null);
        builder.WithSwingMode(d.SwingMode is { } sm ? p.GetMapped(sm.StateKey, ClimateSwingModeMap) : null);
        builder.WithSwingHorizontalMode(d.SwingHorizontalMode is { } shm ? p.GetMapped(shm.StateKey, ClimateSwingModeMap) : null);

        return builder.AddUnmapped(MapUnmapped(d.UnmappedProperties, p)).Build();
    }

    private static CanonicalDevice ParseCover(
        DiscoveredCoverDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        var position = p.GetInt(d.Position.StateKey) ?? 0;
        var state = d.StateControl is { } sc ? p.GetMapped(sc.StateKey, CoverStateMap) : null;
        var moving = d.Moving is { } mv ? p.GetToggle(mv.StateKey) : null;
        var tilt = d.TiltAngle is { } t ? p.GetInt(t.StateKey) : null;
        var batteryLow = d.BatteryLow is { } bl ? p.GetToggle(bl.StateKey) : null;
        var tiltPercent = d.TiltPercent is { } tp && p.GetInt(tp.StateKey) is { } rawTilt
            ? UnitConverters.ClampInt(rawTilt, 0, 100)
            : (int?)null;
        var deviceClass = d.DeviceClass is { } dc ? p.GetMapped(dc.StateKey, CoverDeviceClassMap) : null;

        return new CoverDevice(id, sourceId, friendlyName, online, ts,
            UnitConverters.ClampInt(position, 0, 100), state, moving, tilt, batteryLow,
            MapUnmappedOrNull(d.UnmappedProperties, p),
            TiltPercent: tiltPercent,
            DeviceClass: deviceClass);
    }

    private static CanonicalDevice ParseLock(
        DiscoveredLockDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        var raw = p.GetString(d.LockState.StateKey);
        var lockState = LockStateMap.MapOrDefault(raw, LockStateTokens.Unknown);
        var batteryLevel = ReadDoubleOrNull(p, d.BatteryLevel?.StateKey);
        var batteryLow = d.BatteryLow is { } bl ? p.GetToggle(bl.StateKey) : null;
        var doorState = d.DoorState is { } ds ? p.GetMapped(ds.StateKey, DoorStateMap) : null;
        var changedBy = d.ChangedBy is { } cb ? p.GetString(cb.StateKey) : null;

        return new LockDevice(id, sourceId, friendlyName, online, ts, lockState, batteryLevel, batteryLow,
            MapUnmappedOrNull(d.UnmappedProperties, p),
            DoorState: doorState,
            ChangedBy: changedBy);
    }

    private static CanonicalDevice ParseFan(
        DiscoveredFanDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        var isOn = p.GetToggle(d.State.StateKey) ?? false;
        var fanMode = d.FanMode is { } fm ? p.GetMapped(fm.StateKey, FanModeMap) : null;
        var oscillating = d.Oscillating is { } osc ? p.GetToggle(osc.StateKey) : null;
        var batteryLow = d.BatteryLow is { } bl ? p.GetToggle(bl.StateKey) : null;
        var percent = d.SpeedPercent is { } sp && p.GetInt(sp.StateKey) is { } rawPercent
            ? UnitConverters.ClampInt(rawPercent, 0, 100)
            : (int?)null;
        var presetMode = d.PresetMode is { } pm ? p.GetString(pm.StateKey) : null;
        var direction = d.Direction is { } dir ? p.GetMapped(dir.StateKey, FanDirectionMap) : null;

        return new FanDevice(id, sourceId, friendlyName, online, ts, isOn, fanMode, oscillating, batteryLow,
            MapUnmappedOrNull(d.UnmappedProperties, p),
            Percent: percent,
            PresetMode: presetMode,
            Direction: direction);
    }

    private static CanonicalDevice ParseSmokeCo(
        DiscoveredSmokeCoDetectorDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        var smoke = d.Smoke is { } sm ? p.GetToggle(sm.StateKey) : null;
        var co = d.CarbonMonoxide is { } c ? p.GetToggle(c.StateKey) : null;
        var coPpm = ReadDoubleOrNull(p, d.CoPpm?.StateKey);
        var testMode = d.TestMode is { } tm ? p.GetToggle(tm.StateKey) : null;
        var batteryLevel = ReadDoubleOrNull(p, d.BatteryLevel?.StateKey);
        var batteryLow = d.BatteryLow is { } bl ? p.GetToggle(bl.StateKey) : null;

        return new SmokeCoDetectorDevice(id, sourceId, friendlyName, online, ts,
            SmokeDetected: smoke,
            CoDetected: co,
            CoPpm: coPpm,
            TestMode: testMode,
            BatteryLevel: batteryLevel,
            BatteryLow: batteryLow,
            UnmappedProperties: MapUnmappedOrNull(d.UnmappedProperties, p),
            EndOfLife: d.EndOfLife is { } eol ? p.GetToggle(eol.StateKey) : null,
            FaultDetected: d.FaultDetected is { } fault ? p.GetToggle(fault.StateKey) : null,
            Muted: d.Muted is { } muted ? p.GetToggle(muted.StateKey) : null,
            Sensitivity: d.Sensitivity is { } sens ? p.GetMapped(sens.StateKey, DetectorSensitivityMap) : null,
            AlarmState: d.AlarmState is { } alarm ? p.GetMapped(alarm.StateKey, DetectorAlarmStateMap) : null);
    }

    private static CanonicalDevice ParseGasDetector(
        DiscoveredGasDetectorDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        return new GasDetectorDevice(id, sourceId, friendlyName, online, ts,
            GasDetected: d.GasDetected is { } gas ? p.GetToggle(gas.StateKey) : null,
            GasConcentration: ReadDoubleOrNull(p, d.GasConcentration?.StateKey),
            TestMode: d.TestMode is { } tm ? p.GetToggle(tm.StateKey) : null,
            BatteryLevel: ReadDoubleOrNull(p, d.BatteryLevel?.StateKey),
            BatteryLow: d.BatteryLow is { } bl ? p.GetToggle(bl.StateKey) : null,
            UnmappedProperties: MapUnmappedOrNull(d.UnmappedProperties, p),
            EndOfLife: d.EndOfLife is { } eol ? p.GetToggle(eol.StateKey) : null,
            FaultDetected: d.FaultDetected is { } fault ? p.GetToggle(fault.StateKey) : null,
            Muted: d.Muted is { } muted ? p.GetToggle(muted.StateKey) : null,
            Sensitivity: d.Sensitivity is { } sens ? p.GetMapped(sens.StateKey, DetectorSensitivityMap) : null,
            AlarmState: d.AlarmState is { } alarm ? p.GetMapped(alarm.StateKey, DetectorAlarmStateMap) : null);
    }

    private static CanonicalDevice ParseValve(
        DiscoveredValveDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        var isOpen = p.GetToggle(d.IsOpen.StateKey) ?? false;
        var state = d.State is { } st ? p.GetMapped(st.StateKey, ValveStateMap) : null;
        var position = d.Position is { } pos && p.GetInt(pos.StateKey) is { } rawPosition
            ? UnitConverters.ClampInt(rawPosition, 0, 100)
            : (int?)null;
        var batteryLow = d.BatteryLow is { } bl ? p.GetToggle(bl.StateKey) : null;

        return new ValveDevice(id, sourceId, friendlyName, online, ts, isOpen, state, position, batteryLow,
            MapUnmappedOrNull(d.UnmappedProperties, p));
    }

    private static CanonicalDevice ParseSiren(
        DiscoveredSirenDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        var isOn = p.GetToggle(d.IsOn.StateKey) ?? false;
        var tone = d.Tone is { } t ? p.GetString(t.StateKey) : null;
        var volume = d.Volume is { } v && p.GetInt(v.StateKey) is { } rawVolume
            ? UnitConverters.ClampInt(rawVolume, 0, 100)
            : (int?)null;
        var duration = d.Duration is { } dur && p.GetInt(dur.StateKey) is { } rawDuration
            ? UnitConverters.ClampInt(rawDuration, 0, 86400)
            : (int?)null;
        var strobe = d.Strobe is { } s ? p.GetToggle(s.StateKey) : null;

        return new SirenDevice(id, sourceId, friendlyName, online, ts, isOn, tone, volume, duration,
            MapUnmappedOrNull(d.UnmappedProperties, p),
            Strobe: strobe);
    }

    private static CanonicalDevice ParseHumidifier(
        DiscoveredHumidifierDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        var isOn = p.GetToggle(d.IsOn.StateKey) ?? false;
        var currentHumidity = ReadDoubleOrNull(p, d.CurrentHumidity?.StateKey);
        var targetHumidity = d.TargetHumidity is { } th && p.GetInt(th.StateKey) is { } rawTarget
            ? UnitConverters.ClampInt(rawTarget, 0, 100)
            : (int?)null;
        var mode = d.Mode is { } m ? p.GetString(m.StateKey) : null;
        var deviceClass = d.DeviceClass is { } dc ? p.GetMapped(dc.StateKey, HumidifierDeviceClassMap) : null;
        var batteryLow = d.BatteryLow is { } bl ? p.GetToggle(bl.StateKey) : null;

        return new HumidifierDevice(id, sourceId, friendlyName, online, ts,
            isOn, currentHumidity, targetHumidity, mode, deviceClass, batteryLow,
            MapUnmappedOrNull(d.UnmappedProperties, p));
    }

    private static CanonicalDevice ParseVacuum(
        DiscoveredVacuumDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        var activity = d.Activity is { } a ? p.GetMapped(a.StateKey, VacuumActivityMap) : null;
        var fanSpeed = d.FanSpeed is { } fs ? p.GetString(fs.StateKey) : null;
        var batteryLevel = ReadDoubleOrNull(p, d.BatteryLevel?.StateKey);

        return new VacuumDevice(id, sourceId, friendlyName, online, ts,
            activity, Command: null, fanSpeed, batteryLevel,
            MapUnmappedOrNull(d.UnmappedProperties, p))
        {
            SelectedAreas = d.SelectedAreas is { } areas ? ReadAreaTokens(p, areas) : null,
            CurrentArea = d.CurrentArea is { } area && p.GetString(area.StateKey) is { } token && area.AllowedValues.Contains(token) ? token : null,
        };
    }

    private static IReadOnlyList<string>? ReadAreaTokens(VendorPayload p, DiscoveredTokenSetFeature areas)
    {
        if (!p.TryGet(areas.StateKey, out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        return element.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String && areas.AllowedValues.Contains(item.GetString()!))
            .Select(item => item.GetString()!)
            .ToArray();
    }

    private static CanonicalDevice ParseCamera(
        DiscoveredCameraDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts) =>
        new CameraDevice(id, sourceId, friendlyName, online, ts,
            StreamState: d.StreamState is { } stream ? p.GetMapped(stream.StateKey, VirtualDevicesCanonicalMaps.CameraStreamState) : null,
            Motion: d.Motion is { } motion ? p.GetToggle(motion.StateKey) : null,
            MotionDetection: d.MotionDetection is { } detection ? p.GetToggle(detection.StateKey) : null,
            PrivacyShutter: d.PrivacyShutter is { } shutter ? p.GetToggle(shutter.StateKey) : null,
            Recording: d.Recording is { } recording ? p.GetToggle(recording.StateKey) : null,
            Pan: ReadDoubleOrNull(p, d.Pan?.StateKey),
            Tilt: ReadDoubleOrNull(p, d.Tilt?.StateKey),
            Zoom: d.Zoom is { } zoom ? p.GetInt(zoom.StateKey) : null,
            PtzPreset: d.PtzPreset is { } preset ? p.GetString(preset.StateKey) : null,
            UnmappedProperties: MapUnmappedOrNull(d.UnmappedProperties, p));

    private static CanonicalDevice ParseAlarmControlPanel(
        DiscoveredAlarmControlPanelDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        var raw = p.GetString(d.State.StateKey);
        var state = AlarmControlPanelStateMap.MapOrDefault(raw, AlarmControlPanelStateTokens.Disarmed);
        var batteryLow = d.BatteryLow is { } bl ? p.GetToggle(bl.StateKey) : null;

        return new AlarmControlPanelDevice(id, sourceId, friendlyName, online, ts, state, batteryLow,
            MapUnmappedOrNull(d.UnmappedProperties, p));
    }

    private static CanonicalDevice ParseWaterHeater(
        DiscoveredWaterHeaterDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        var isOn = p.GetToggle(d.IsOn.StateKey) ?? false;
        var currentTemperature = ReadDoubleOrNull(p, d.CurrentTemperature?.StateKey);
        var targetTemperature = ReadDoubleOrNull(p, d.TargetTemperature?.StateKey);
        var mode = d.Mode is { } m ? p.GetString(m.StateKey) : null;
        var awayMode = d.AwayMode is { } am ? p.GetToggle(am.StateKey) : null;

        return new WaterHeaterDevice(id, sourceId, friendlyName, online, ts,
            isOn, currentTemperature, targetTemperature, mode, awayMode,
            MapUnmappedOrNull(d.UnmappedProperties, p));
    }

    private static CanonicalDevice ParseMediaPlayer(
        DiscoveredMediaPlayerDevice d, Guid id, string sourceId, string friendlyName, VendorPayload p, bool online, DateTimeOffset? ts)
    {
        var state = d.State is { } st ? p.GetMapped(st.StateKey, MediaPlayerStateMap) : null;
        var volume = d.Volume is { } vol ? p.GetInt(vol.StateKey) : null;
        var muted = d.IsMuted is { } m ? p.GetToggle(m.StateKey) : null;
        var source = d.Source is { } src ? p.GetString(src.StateKey) : null;
        var soundMode = d.SoundMode is { } sm ? p.GetString(sm.StateKey) : null;
        var mediaTitle = d.MediaTitle is { } mt ? p.GetString(mt.StateKey) : null;
        var mediaArtist = d.MediaArtist is { } ma ? p.GetString(ma.StateKey) : null;

        return new MediaPlayerDevice(id, sourceId, friendlyName, online, ts,
            state,
            volume.HasValue ? UnitConverters.ClampInt(volume.Value, 0, 100) : null,
            muted, source, soundMode, mediaTitle, mediaArtist, Command: null,
            UnmappedProperties: MapUnmappedOrNull(d.UnmappedProperties, p));
    }

    private static double? ReadDoubleOrNull(VendorPayload p, string? key) =>
        key is null ? null : p.GetDouble(key);

    private static byte ClampByte(int value) => (byte)Math.Clamp(value, 0, 255);

    private static IReadOnlyList<CanonicalUnmappedProperty> MapUnmapped(
        IReadOnlyCollection<DiscoveredUnmappedProperty>? properties, VendorPayload p) =>
        MapUnmappedOrNull(properties, p) ?? [];

    private static IReadOnlyList<CanonicalUnmappedProperty>? MapUnmappedOrNull(
        IReadOnlyCollection<DiscoveredUnmappedProperty>? properties, VendorPayload p)
    {
        if (properties is null || properties.Count == 0)
        {
            return null;
        }

        var result = new List<CanonicalUnmappedProperty>(properties.Count);
        foreach (var prop in properties)
        {
            if (!Enum.TryParse<UnmappedPropertyValueType>(prop.ValueType, ignoreCase: true, out var valueType))
            {
                valueType = UnmappedPropertyValueType.String;
            }

            result.Add(new CanonicalUnmappedProperty(
                prop.Key,
                valueType,
                p.GetString(prop.Key) ?? prop.CurrentValue,
                prop.DisplayName,
                prop.AllowedValues?.ToArray(),
                prop.IsControllable,
                prop.Unit,
                prop.Description));
        }

        return result;
    }

    private static readonly ValueMap<string> PowerOnBehaviorMap = VirtualDevicesCanonicalMaps.PowerOnBehavior;
    private static readonly ValueMap<string> FanModeMap = VirtualDevicesCanonicalMaps.FanMode;
    private static readonly ValueMap<string> ClimateModeMap = VirtualDevicesCanonicalMaps.ClimateMode;
    private static readonly ValueMap<string> ClimateRunningStateMap = VirtualDevicesCanonicalMaps.ClimateRunningState;
    private static readonly ValueMap<string> ClimatePresetMap = VirtualDevicesCanonicalMaps.ClimatePreset;
    private static readonly ValueMap<string> CoverStateMap = VirtualDevicesCanonicalMaps.CoverState;
    private static readonly ValueMap<string> LockStateMap = VirtualDevicesCanonicalMaps.LockState;
    private static readonly ValueMap<string> MediaPlayerStateMap = VirtualDevicesCanonicalMaps.MediaPlayerState;
    private static readonly ValueMap<string> ChildLockMap = VirtualDevicesCanonicalMaps.ChildLock;
    private static readonly ValueMap<string> EnabledDisabledMap = VirtualDevicesCanonicalMaps.EnabledDisabled;
    private static readonly ValueMap<string> ScheduleWeekMap = VirtualDevicesCanonicalMaps.ScheduleWeek;
    private static readonly ValueMap<string> ClimateFanModeMap = VirtualDevicesCanonicalMaps.ClimateFanMode;
    private static readonly ValueMap<string> ClimateSwingModeMap = VirtualDevicesCanonicalMaps.ClimateSwingMode;
    private static readonly ValueMap<string> DoorStateMap = VirtualDevicesCanonicalMaps.DoorState;
    private static readonly ValueMap<string> FanDirectionMap = VirtualDevicesCanonicalMaps.FanDirection;
    private static readonly ValueMap<string> CoverDeviceClassMap = VirtualDevicesCanonicalMaps.CoverDeviceClass;
    private static readonly ValueMap<string> DetectorSensitivityMap = VirtualDevicesCanonicalMaps.DetectorSensitivity;
    private static readonly ValueMap<string> DetectorAlarmStateMap = VirtualDevicesCanonicalMaps.DetectorAlarmState;
    private static readonly ValueMap<string> ValveStateMap = VirtualDevicesCanonicalMaps.ValveState;
    private static readonly ValueMap<string> HumidifierDeviceClassMap = VirtualDevicesCanonicalMaps.HumidifierDeviceClass;
    private static readonly ValueMap<string> VacuumActivityMap = VirtualDevicesCanonicalMaps.VacuumActivity;
    private static readonly ValueMap<string> AlarmControlPanelStateMap = VirtualDevicesCanonicalMaps.AlarmControlPanelState;
}
