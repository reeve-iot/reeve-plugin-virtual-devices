using System.Globalization;
using System.Text.Json;
using Reeve.Contracts.Devices.Canonical;
using Reeve.PluginAuthoring.Commands;
using Reeve.PluginAuthoring.Units;

namespace Reeve.Plugins.VirtualDevices;

internal static class VirtualDevicesCommandTranslator
{
    private const string LightIsOnKey = "light.isOn";
    private const string LightBrightnessKey = "light.brightness";
    private const string LightColorTemperatureKey = "light.colorTemperature";
    private const string LightColorKey = "light.color";
    private const string LightEffectKey = "light.effect";
    private const string LightTransitionKey = "light.transition";

    private static readonly string[] SettingPrefixes = ["switch", "outlet"];

    private const string LockStateKey = "lock.lockState";

    private const string CoverStateKey = "cover.state";
    private const string CoverPositionKey = "cover.position";
    private const string CoverTiltPercentKey = "cover.tiltPercent";
    private const string CoverTiltAngleKey = "cover.tiltAngle";

    private const string ClimateModeKey = "climate.mode";
    private const string ClimateTargetTemperatureKey = "climate.targetTemperature";
    private const string ClimatePresetKey = "climate.preset";
    private const string ClimateHeatingSetpointKey = "climate.heatingSetpoint";
    private const string ClimateCoolingSetpointKey = "climate.coolingSetpoint";
    private const string ClimateTargetHumidityKey = "climate.targetHumidity";
    private const string ClimateFanModeKey = "climate.fanMode";
    private const string ClimateSwingModeKey = "climate.swingMode";
    private const string ClimateSwingHorizontalModeKey = "climate.swingHorizontalMode";
    private const string ClimateChildLockKey = "climate.childLock";
    private const string ClimateAwayModeKey = "climate.awayMode";
    private const string ClimateAutoLockKey = "climate.autoLock";
    private const string ClimateWindowDetectionKey = "climate.windowDetection";
    private const string ClimateLocalTemperatureCalibrationKey = "climate.localTemperatureCalibration";
    private const string ClimateEcoTemperatureKey = "climate.ecoTemperature";
    private const string ClimateComfortTemperatureKey = "climate.comfortTemperature";
    private const string ClimateAwayPresetTemperatureKey = "climate.awayPresetTemperature";
    private const string ClimateBoostTimeKey = "climate.boostTime";
    private const string ClimateAwayPresetDaysKey = "climate.awayPresetDays";
    private const string ClimateWeekKey = "climate.week";
    private const string ClimateWorkdaysScheduleKey = "climate.workdaysSchedule";
    private const string ClimateHolidaysScheduleKey = "climate.holidaysSchedule";

    private const string FanIsOnKey = "fan.isOn";
    private const string FanModeKey = "fan.fanMode";
    private const string FanPercentKey = "fan.percent";
    private const string FanOscillatingKey = "fan.oscillating";
    private const string FanPresetModeKey = "fan.presetMode";
    private const string FanDirectionKey = "fan.direction";

    private const string SmokeCoTestModeKey = "smokecodetector.testMode";
    private const string SmokeCoMutedKey = "smokecodetector.muted";
    private const string SmokeCoSensitivityKey = "smokecodetector.sensitivity";
    private const string GasTestModeKey = "gasdetector.testMode";
    private const string GasMutedKey = "gasdetector.muted";
    private const string GasSensitivityKey = "gasdetector.sensitivity";

    private const string ValveIsOpenKey = "valve.isOpen";
    private const string ValvePositionKey = "valve.position";

    private const string SirenIsOnKey = "siren.isOn";
    private const string SirenToneKey = "siren.tone";
    private const string SirenVolumeKey = "siren.volume";
    private const string SirenDurationKey = "siren.duration";
    private const string SirenStrobeKey = "siren.strobe";

    private const string HumidifierIsOnKey = "humidifier.isOn";
    private const string HumidifierTargetHumidityKey = "humidifier.targetHumidity";
    private const string HumidifierModeKey = "humidifier.mode";

    private const string VacuumCommandKey = "vacuum.command";
    private const string VacuumFanSpeedKey = "vacuum.fanSpeed";
    private const string VacuumSelectedAreasKey = "vacuum.selectedAreas";

    private const string AlarmPanelStateKey = "alarmcontrolpanel.state";

    private const string WaterHeaterIsOnKey = "waterheater.isOn";
    private const string WaterHeaterTargetTemperatureKey = "waterheater.targetTemperature";
    private const string WaterHeaterModeKey = "waterheater.mode";
    private const string WaterHeaterAwayModeKey = "waterheater.awayMode";

    private const string OnVendorKey = "on";
    private const string OpenVendorKey = "open";
    private const string BrightnessVendorKey = "brightness";
    private const string ColorTempVendorKey = "color_temp";
    private const string EffectVendorKey = "effect";
    private const string TransitionVendorKey = "transition";
    private const string ColorRedVendorKey = "color_r";
    private const string ColorGreenVendorKey = "color_g";
    private const string ColorBlueVendorKey = "color_b";
    private const string BacklightVendorKey = "backlight";
    private const string PowerOnBehaviorVendorKey = "power_on_behavior";
    private const string StateVendorKey = "state";
    private const string LockStateVendorKey = "lock_state";
    private const string ModeVendorKey = "mode";
    private const string TargetTemperatureVendorKey = "target_temperature";
    private const string PresetVendorKey = "preset";
    private const string FanModeVendorKey = "fan_mode";
    private const string PositionVendorKey = "position";
    private const string TiltVendorKey = "tilt";
    private const string TiltAngleVendorKey = "tilt_angle";
    private const string HeatingSetpointVendorKey = "occupied_heating_setpoint";
    private const string CoolingSetpointVendorKey = "occupied_cooling_setpoint";
    private const string FanPercentVendorKey = "percentage";
    private const string OscillatingVendorKey = "oscillating";
    private const string PresetModeVendorKey = "preset_mode";
    private const string DirectionVendorKey = "direction";
    private const string AwayModeVendorKey = "away_mode";
    private const string TargetHumidityVendorKey = "target_humidity";
    private const string ClimateFanModeVendorKey = "fan_mode";
    private const string SwingModeVendorKey = "swing_mode";
    private const string SwingHorizontalModeVendorKey = "swing_horizontal_mode";
    private const string ChildLockVendorKey = "child_lock";
    private const string IndicatorModeVendorKey = "indicator_mode";
    private const string AutoLockVendorKey = "auto_lock";
    private const string WindowDetectionVendorKey = "window_detection";
    private const string LocalTemperatureCalibrationVendorKey = "local_temperature_calibration";
    private const string EcoTemperatureVendorKey = "eco_temperature";
    private const string ComfortTemperatureVendorKey = "comfort_temperature";
    private const string AwayPresetTemperatureVendorKey = "away_preset_temperature";
    private const string BoostTimeVendorKey = "boost_time";
    private const string AwayPresetDaysVendorKey = "away_preset_days";
    private const string WeekVendorKey = "week";
    private const string WorkdaysScheduleVendorKey = "workdays_schedule";
    private const string HolidaysScheduleVendorKey = "holidays_schedule";
    private const string TestModeVendorKey = "test_mode";
    private const string SensitivityVendorKey = "sensitivity";
    private const string ToneVendorKey = "tone";
    private const string DurationVendorKey = "duration";
    private const string StrobeVendorKey = "strobe";
    private const string FanSpeedVendorKey = "fan_speed";
    private const string AlarmStateVendorKey = "alarm_state";

    private const string MediaPlayerCommandKey = "mediaplayer.command";
    private const string MediaPlayerVolumeKey = "mediaplayer.volume";
    private const string MediaPlayerIsMutedKey = "mediaplayer.isMuted";
    private const string MediaPlayerSourceKey = "mediaplayer.source";
    private const string MediaPlayerSoundModeKey = "mediaplayer.soundMode";
    private const string CommandVendorKey = "command";
    private const string SelectedAreasVendorKey = "selected_areas";
    private const string VolumeVendorKey = "volume";
    private const string MutedVendorKey = "muted";
    private const string SourceVendorKey = "source";
    private const string SoundModeVendorKey = "sound_mode";

    private const int BrightnessVendorMax = 100;

    public static IReadOnlyDictionary<string, object?> Translate(DeviceCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var reader = new DeviceCommandReader(command);
        var wire = new Dictionary<string, object?>(StringComparer.Ordinal);

        switch (command.DeviceType)
        {
            case DeviceType.Light:
                TranslateLight(reader, wire);
                break;
            case DeviceType.Switch:
            case DeviceType.Outlet:
                TranslateChannels(reader, wire);
                break;
            case DeviceType.Lock:
                TranslateLock(reader, wire);
                break;
            case DeviceType.Cover:
                TranslateCover(reader, wire);
                break;
            case DeviceType.Climate:
                TranslateClimate(reader, wire);
                break;
            case DeviceType.Fan:
                TranslateFan(reader, wire);
                break;
            case DeviceType.WaterHeater:
                TranslateWaterHeater(reader, wire);
                break;
            case DeviceType.MediaPlayer:
                TranslateMediaPlayer(reader, wire);
                break;
            case DeviceType.SmokeCoDetector:
                TranslateSmokeCoDetector(reader, wire);
                break;
            case DeviceType.GasDetector:
                TranslateGasDetector(reader, wire);
                break;
            case DeviceType.Valve:
                TranslateValve(reader, wire);
                break;
            case DeviceType.Siren:
                TranslateSiren(reader, wire);
                break;
            case DeviceType.Humidifier:
                TranslateHumidifier(reader, wire);
                break;
            case DeviceType.Vacuum:
                TranslateVacuum(reader, wire);
                break;
            case DeviceType.AlarmControlPanel:
                TranslateAlarmControlPanel(reader, wire);
                break;

            default:
                break;
        }

        return wire;
    }

    public static string BuildSetCommandPayload(string sourceId, DeviceCommand command)
    {
        var patch = Translate(command);
        using var patchDoc = JsonSerializer.SerializeToDocument(patch, VirtualDevicesJson.Default.IReadOnlyDictionaryStringObject);
        return VirtualDevicesSessionContract.BuildSetEnvelope(sourceId, patchDoc.RootElement);
    }

    private static void TranslateLight(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        if (reader.GetToggle(LightIsOnKey) is { } isOn)
        {
            wire[OnVendorKey] = isOn;
        }

        if (reader.GetNumberWire(LightBrightnessKey, p => UnitConverters.PercentToVendorBrightness(p, BrightnessVendorMax)) is { } brightness)
        {
            wire[BrightnessVendorKey] = brightness;
        }

        if (reader.GetNumberWire(LightColorTemperatureKey, UnitConverters.KelvinToMireds) is { } mireds)
        {
            wire[ColorTempVendorKey] = mireds;
        }

        if (reader.GetColor(LightColorKey) is { } color)
        {
            wire[ColorRedVendorKey] = (int)color.Red;
            wire[ColorGreenVendorKey] = (int)color.Green;
            wire[ColorBlueVendorKey] = (int)color.Blue;
        }

        if (reader.GetOpenEnumText(LightEffectKey) is { } effect)
        {
            wire[EffectVendorKey] = effect;
        }

        if (reader.GetNumber(LightTransitionKey) is { } transition)
        {
            wire[TransitionVendorKey] = transition;
        }
    }

    private static void TranslateChannels(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        foreach (var value in reader.Values)
        {
            if (value.Kind == CapabilityKind.Toggle &&
                value.BoolValue is { } isOn &&
                TryParseChannelKey(value.Key, out _, out var index))
            {
                wire[index == 0 ? StateVendorKey : $"state_l{index + 1}"] = OnOffWireMap.ToWire(isOn);
            }
        }

        foreach (var prefix in SettingPrefixes)
        {
            TranslateChannelSettings(reader, wire, prefix);
        }
    }

    private static void TranslateChannelSettings(DeviceCommandReader reader, Dictionary<string, object?> wire, string prefix)
    {
        if (reader.GetToggle($"{prefix}.backlight") is { } backlight)
        {
            wire[BacklightVendorKey] = OnOffWireMap.ToWire(backlight);
        }

        if (reader.GetTokenWire($"{prefix}.powerOnBehavior", PowerOnBehaviorWireMap) is { } powerOnBehavior)
        {
            wire[PowerOnBehaviorVendorKey] = powerOnBehavior;
        }

        if (reader.GetTokenWire($"{prefix}.childLock", ChildLockWireMap) is { } childLock)
        {
            wire[ChildLockVendorKey] = childLock;
        }

        if (reader.GetOpenEnumText($"{prefix}.indicatorMode") is { } indicatorMode)
        {
            wire[IndicatorModeVendorKey] = indicatorMode;
        }
    }

    private static void TranslateLock(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        if (reader.GetTokenWire(LockStateKey, LockStateWireMap) is { } lockState)
        {
            wire[LockStateVendorKey] = lockState;
        }
    }

    private static void TranslateCover(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        if (reader.GetTokenWire(CoverStateKey, CoverStateWireMap) is { } state)
        {
            wire[StateVendorKey] = state;
        }

        if (reader.GetNumber(CoverPositionKey) is { } position)
        {
            wire[PositionVendorKey] = UnitConverters.ClampInt((int)Math.Round(position, MidpointRounding.AwayFromZero), 0, 100);
        }

        if (reader.GetNumber(CoverTiltPercentKey) is { } tiltPercent)
        {
            wire[TiltVendorKey] = UnitConverters.ClampInt((int)Math.Round(tiltPercent, MidpointRounding.AwayFromZero), 0, 100);
        }

        if (reader.GetNumber(CoverTiltAngleKey) is { } tiltAngle)
        {
            wire[TiltAngleVendorKey] = UnitConverters.ClampInt((int)Math.Round(tiltAngle, MidpointRounding.AwayFromZero), 0, 360);
        }
    }

    private static void TranslateClimate(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        if (reader.GetTokenWire(ClimateModeKey, ClimateModeWireMap) is { } mode)
        {
            wire[ModeVendorKey] = mode;
        }

        if (reader.GetNumber(ClimateTargetTemperatureKey) is { } target)
        {
            wire[TargetTemperatureVendorKey] = target;
        }

        if (reader.GetNumber(ClimateHeatingSetpointKey) is { } heatingSetpoint)
        {
            wire[HeatingSetpointVendorKey] = heatingSetpoint;
        }

        if (reader.GetNumber(ClimateCoolingSetpointKey) is { } coolingSetpoint)
        {
            wire[CoolingSetpointVendorKey] = coolingSetpoint;
        }

        if (reader.GetTokenWire(ClimatePresetKey, ClimatePresetWireMap) is { } preset)
        {
            wire[PresetVendorKey] = preset;
        }

        if (reader.GetNumber(ClimateTargetHumidityKey) is { } targetHumidity)
        {
            wire[TargetHumidityVendorKey] = UnitConverters.ClampInt((int)Math.Round(targetHumidity, MidpointRounding.AwayFromZero), 0, 100);
        }

        if (reader.GetTokenWire(ClimateFanModeKey, ClimateFanModeWireMap) is { } fanMode)
        {
            wire[ClimateFanModeVendorKey] = fanMode;
        }

        if (reader.GetTokenWire(ClimateSwingModeKey, ClimateSwingModeWireMap) is { } swingMode)
        {
            wire[SwingModeVendorKey] = swingMode;
        }

        if (reader.GetTokenWire(ClimateSwingHorizontalModeKey, ClimateSwingModeWireMap) is { } swingHorizontal)
        {
            wire[SwingHorizontalModeVendorKey] = swingHorizontal;
        }

        TranslateClimateSettings(reader, wire);
    }

    private static void TranslateClimateSettings(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        if (reader.GetTokenWire(ClimateChildLockKey, ChildLockWireMap) is { } childLock)
        {
            wire[ChildLockVendorKey] = childLock;
        }

        if (reader.GetTokenWire(ClimateAwayModeKey, EnabledDisabledWireMap) is { } away)
        {
            wire[AwayModeVendorKey] = away;
        }

        if (reader.GetTokenWire(ClimateAutoLockKey, EnabledDisabledWireMap) is { } autoLock)
        {
            wire[AutoLockVendorKey] = autoLock;
        }

        if (reader.GetTokenWire(ClimateWindowDetectionKey, EnabledDisabledWireMap) is { } windowDetection)
        {
            wire[WindowDetectionVendorKey] = windowDetection;
        }

        if (reader.GetTokenWire(ClimateWeekKey, ScheduleWeekWireMap) is { } week)
        {
            wire[WeekVendorKey] = week;
        }

        if (reader.GetNumber(ClimateLocalTemperatureCalibrationKey) is { } calibration)
        {
            wire[LocalTemperatureCalibrationVendorKey] = calibration;
        }

        if (reader.GetNumber(ClimateEcoTemperatureKey) is { } ecoTemp)
        {
            wire[EcoTemperatureVendorKey] = ecoTemp;
        }

        if (reader.GetNumber(ClimateComfortTemperatureKey) is { } comfortTemp)
        {
            wire[ComfortTemperatureVendorKey] = comfortTemp;
        }

        if (reader.GetNumber(ClimateAwayPresetTemperatureKey) is { } awayTemp)
        {
            wire[AwayPresetTemperatureVendorKey] = awayTemp;
        }

        if (reader.GetNumber(ClimateBoostTimeKey) is { } boostTime)
        {
            wire[BoostTimeVendorKey] = boostTime;
        }

        if (reader.GetNumber(ClimateAwayPresetDaysKey) is { } awayDays)
        {
            wire[AwayPresetDaysVendorKey] = awayDays;
        }

        if (reader.GetText(ClimateWorkdaysScheduleKey) is { } workdays)
        {
            wire[WorkdaysScheduleVendorKey] = workdays;
        }

        if (reader.GetText(ClimateHolidaysScheduleKey) is { } holidays)
        {
            wire[HolidaysScheduleVendorKey] = holidays;
        }
    }

    private static void TranslateFan(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        if (reader.GetToggle(FanIsOnKey) is { } isOn)
        {
            wire[OnVendorKey] = isOn;
        }

        if (reader.GetTokenWire(FanModeKey, FanModeWireMap) is { } fanMode)
        {
            wire[FanModeVendorKey] = fanMode;
        }

        if (reader.GetNumber(FanPercentKey) is { } percent)
        {
            wire[FanPercentVendorKey] = UnitConverters.ClampInt((int)Math.Round(percent, MidpointRounding.AwayFromZero), 0, 100);
        }

        if (reader.GetToggle(FanOscillatingKey) is { } oscillating)
        {
            wire[OscillatingVendorKey] = oscillating;
        }

        if (reader.GetOpenEnumText(FanPresetModeKey) is { } presetMode)
        {
            wire[PresetModeVendorKey] = presetMode;
        }

        if (reader.GetTokenWire(FanDirectionKey, FanDirectionWireMap) is { } direction)
        {
            wire[DirectionVendorKey] = direction;
        }
    }

    private static void TranslateSmokeCoDetector(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        if (reader.GetToggle(SmokeCoTestModeKey) is { } testMode)
        {
            wire[TestModeVendorKey] = testMode;
        }

        if (reader.GetToggle(SmokeCoMutedKey) is { } muted)
        {
            wire[MutedVendorKey] = muted;
        }

        if (reader.GetTokenWire(SmokeCoSensitivityKey, DetectorSensitivityWireMap) is { } sensitivity)
        {
            wire[SensitivityVendorKey] = sensitivity;
        }
    }

    private static void TranslateGasDetector(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        if (reader.GetToggle(GasTestModeKey) is { } testMode)
        {
            wire[TestModeVendorKey] = testMode;
        }

        if (reader.GetToggle(GasMutedKey) is { } muted)
        {
            wire[MutedVendorKey] = muted;
        }

        if (reader.GetTokenWire(GasSensitivityKey, DetectorSensitivityWireMap) is { } sensitivity)
        {
            wire[SensitivityVendorKey] = sensitivity;
        }
    }

    private static void TranslateValve(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        if (reader.GetToggle(ValveIsOpenKey) is { } isOpen)
        {
            wire[OpenVendorKey] = isOpen;
        }

        if (reader.GetNumber(ValvePositionKey) is { } position)
        {
            wire[PositionVendorKey] = UnitConverters.ClampInt((int)Math.Round(position, MidpointRounding.AwayFromZero), 0, 100);
        }
    }

    private static void TranslateSiren(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        if (reader.GetToggle(SirenIsOnKey) is { } isOn)
        {
            wire[OnVendorKey] = isOn;
        }

        if (reader.GetOpenEnumText(SirenToneKey) is { } tone)
        {
            wire[ToneVendorKey] = tone;
        }

        if (reader.GetNumber(SirenVolumeKey) is { } volume)
        {
            wire[VolumeVendorKey] = UnitConverters.ClampInt((int)Math.Round(volume, MidpointRounding.AwayFromZero), 0, 100);
        }

        if (reader.GetNumber(SirenDurationKey) is { } duration)
        {
            wire[DurationVendorKey] = UnitConverters.ClampInt((int)Math.Round(duration, MidpointRounding.AwayFromZero), 0, 86400);
        }

        if (reader.GetToggle(SirenStrobeKey) is { } strobe)
        {
            wire[StrobeVendorKey] = strobe;
        }
    }

    private static void TranslateHumidifier(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        if (reader.GetToggle(HumidifierIsOnKey) is { } isOn)
        {
            wire[OnVendorKey] = isOn;
        }

        if (reader.GetNumber(HumidifierTargetHumidityKey) is { } targetHumidity)
        {
            wire[TargetHumidityVendorKey] = UnitConverters.ClampInt((int)Math.Round(targetHumidity, MidpointRounding.AwayFromZero), 0, 100);
        }

        if (reader.GetOpenEnumText(HumidifierModeKey) is { } mode)
        {
            wire[ModeVendorKey] = mode;
        }
    }

    private static void TranslateVacuum(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        if (reader.GetTokenWire(VacuumCommandKey, VacuumCommandWireMap) is { } command)
        {
            wire[CommandVendorKey] = command;
        }

        if (reader.GetOpenEnumText(VacuumFanSpeedKey) is { } fanSpeed)
        {
            wire[FanSpeedVendorKey] = fanSpeed;
        }

        if (reader.GetTokenSet(VacuumSelectedAreasKey) is { } areas)
        {
            wire[SelectedAreasVendorKey] = areas.ToArray();
        }
    }

    private static void TranslateAlarmControlPanel(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        if (reader.GetTokenWire(AlarmPanelStateKey, AlarmControlPanelStateWireMap) is { } state)
        {
            wire[AlarmStateVendorKey] = state;
        }
    }

    private static void TranslateWaterHeater(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        if (reader.GetToggle(WaterHeaterIsOnKey) is { } isOn)
        {
            wire[StateVendorKey] = OnOffWireMap.ToWire(isOn);
        }

        if (reader.GetNumber(WaterHeaterTargetTemperatureKey) is { } target)
        {
            wire[TargetTemperatureVendorKey] = target;
        }

        if (reader.GetOpenEnumText(WaterHeaterModeKey) is { } mode)
        {
            wire[ModeVendorKey] = mode;
        }

        if (reader.GetToggle(WaterHeaterAwayModeKey) is { } away)
        {
            wire[AwayModeVendorKey] = OnOffWireMap.ToWire(away);
        }
    }

    private static void TranslateMediaPlayer(DeviceCommandReader reader, Dictionary<string, object?> wire)
    {
        if (reader.GetTokenWire(MediaPlayerCommandKey, MediaPlayerCommandWireMap) is { } command)
        {
            wire[CommandVendorKey] = command;
        }

        if (reader.GetNumber(MediaPlayerVolumeKey) is { } volume)
        {
            wire[VolumeVendorKey] = UnitConverters.ClampInt((int)Math.Round(volume, MidpointRounding.AwayFromZero), 0, 100);
        }

        if (reader.GetToggle(MediaPlayerIsMutedKey) is { } muted)
        {
            wire[MutedVendorKey] = muted;
        }

        if (reader.GetOpenEnumText(MediaPlayerSourceKey) is { } source)
        {
            wire[SourceVendorKey] = source;
        }

        if (reader.GetOpenEnumText(MediaPlayerSoundModeKey) is { } soundMode)
        {
            wire[SoundModeVendorKey] = soundMode;
        }
    }

    private static bool TryParseChannelKey(string key, out string root, out int index)
    {
        root = string.Empty;
        index = -1;

        const string channelsMarker = ".channels[";
        var markerStart = key.IndexOf(channelsMarker, StringComparison.Ordinal);
        if (markerStart <= 0)
        {
            return false;
        }

        var indexStart = markerStart + channelsMarker.Length;
        var indexEnd = key.IndexOf(']', indexStart);
        if (indexEnd < 0)
        {
            return false;
        }

        const string suffix = ".isOn";
        if (!key.AsSpan(indexEnd + 1).Equals(suffix, StringComparison.Ordinal))
        {
            return false;
        }

        var indexSpan = key.AsSpan(indexStart, indexEnd - indexStart);
        if (!int.TryParse(indexSpan, NumberStyles.None, CultureInfo.InvariantCulture, out index))
        {
            return false;
        }

        root = key[..markerStart];
        return true;
    }

    private static readonly WireMap<bool> OnOffWireMap = WireMap.Toggle();

    private static readonly WireMap<string> LockStateWireMap = WireMap.Tokens(LockStateTokens.All)
        .Map(LockStateTokens.Locked, "LOCKED")
        .Map(LockStateTokens.Unlocked, "UNLOCKED")
        .Map(LockStateTokens.Jammed, "JAMMED")
        .Build();

    private static readonly WireMap<string> CoverStateWireMap = WireMap.Tokens(CoverStateTokens.All)
        .Map(CoverStateTokens.Open, "OPEN")
        .Map(CoverStateTokens.Close, "CLOSE")
        .Map(CoverStateTokens.Stop, "STOP")
        .Build();

    private static readonly WireMap<string> ClimateModeWireMap = WireMap.Tokens(ClimateModeTokens.All)
        .Map(ClimateModeTokens.SystemOff, "off")
        .Map(ClimateModeTokens.Heat, "heat")
        .Map(ClimateModeTokens.Cool, "cool")
        .Map(ClimateModeTokens.Auto, "auto")
        .Build();

    private static readonly WireMap<string> ClimatePresetWireMap = WireMap.Tokens(ClimatePresetTokens.All)
        .Map(ClimatePresetTokens.Manual, "manual")
        .Map(ClimatePresetTokens.Comfort, "comfort")
        .Map(ClimatePresetTokens.Eco, "eco")
        .Map(ClimatePresetTokens.Away, "away")
        .Map(ClimatePresetTokens.Boost, "boost")
        .Build();

    private static readonly WireMap<string> FanModeWireMap = WireMap.Tokens(FanModeTokens.All)
        .Map(FanModeTokens.Low, "low")
        .Map(FanModeTokens.Medium, "medium")
        .Map(FanModeTokens.High, "high")
        .Map(FanModeTokens.Auto, "auto")
        .Build();

    private static readonly WireMap<string> MediaPlayerCommandWireMap = WireMap.Tokens(MediaPlayerCommandTokens.All)
        .Map(MediaPlayerCommandTokens.Play, "play")
        .Map(MediaPlayerCommandTokens.Pause, "pause")
        .Map(MediaPlayerCommandTokens.Stop, "stop")
        .Map(MediaPlayerCommandTokens.Next, "next")
        .Map(MediaPlayerCommandTokens.Previous, "previous")
        .Build();

    private static readonly WireMap<string> PowerOnBehaviorWireMap = WireMap.Tokens(PowerOnBehaviorTokens.All)
        .Map(PowerOnBehaviorTokens.StayOff, "off")
        .Map(PowerOnBehaviorTokens.TurnOn, "on")
        .Map(PowerOnBehaviorTokens.Previous, "previous")
        .Build();

    private static readonly WireMap<string> ClimateFanModeWireMap = WireMap.Tokens(ClimateFanModeTokens.All)
        .Map(ClimateFanModeTokens.Auto, "auto")
        .Map(ClimateFanModeTokens.Low, "low")
        .Map(ClimateFanModeTokens.Medium, "medium")
        .Map(ClimateFanModeTokens.High, "high")
        .Map(ClimateFanModeTokens.Turbo, "turbo")
        .Build();

    private static readonly WireMap<string> ClimateSwingModeWireMap = WireMap.Tokens(ClimateSwingModeTokens.All)
        .Map(ClimateSwingModeTokens.Off, "off")
        .Map(ClimateSwingModeTokens.On, "on")
        .Map(ClimateSwingModeTokens.Auto, "auto")
        .Map(ClimateSwingModeTokens.Low, "low")
        .Map(ClimateSwingModeTokens.Mid, "mid")
        .Map(ClimateSwingModeTokens.High, "high")
        .Map(ClimateSwingModeTokens.Top, "top")
        .Build();

    private static readonly WireMap<string> ChildLockWireMap = WireMap.Tokens(ChildLockTokens.All)
        .Map(ChildLockTokens.Locked, "LOCK")
        .Map(ChildLockTokens.Unlocked, "UNLOCK")
        .Build();

    private static readonly WireMap<string> EnabledDisabledWireMap = WireMap.Tokens(EnabledDisabledTokens.All)
        .Map(EnabledDisabledTokens.Enabled, "ON")
        .Map(EnabledDisabledTokens.Disabled, "OFF")
        .Build();

    private static readonly WireMap<string> ScheduleWeekWireMap = WireMap.Tokens(ScheduleWeekTokens.All)
        .Map(ScheduleWeekTokens.WeekdaysWeekend, "weekdays_weekend")
        .Map(ScheduleWeekTokens.SixOne, "six_one")
        .Map(ScheduleWeekTokens.EveryDay, "every_day")
        .Map(ScheduleWeekTokens.PerDay, "per_day")
        .Build();

    private static readonly WireMap<string> FanDirectionWireMap = WireMap.Tokens(FanDirectionTokens.All)
        .Map(FanDirectionTokens.Forward, "forward")
        .Map(FanDirectionTokens.Reverse, "reverse")
        .Build();

    private static readonly WireMap<string> DetectorSensitivityWireMap = WireMap.Tokens(DetectorSensitivityTokens.All)
        .Map(DetectorSensitivityTokens.Low, "low")
        .Map(DetectorSensitivityTokens.Standard, "standard")
        .Map(DetectorSensitivityTokens.High, "high")
        .Build();

    private static readonly WireMap<string> VacuumCommandWireMap = WireMap.Tokens(VacuumCommandTokens.All)
        .Map(VacuumCommandTokens.Start, "start")
        .Map(VacuumCommandTokens.Pause, "pause")
        .Map(VacuumCommandTokens.Stop, "stop")
        .Map(VacuumCommandTokens.ReturnToBase, "returnToBase")
        .Map(VacuumCommandTokens.Locate, "locate")
        .Build();

    private static readonly WireMap<string> AlarmControlPanelStateWireMap = WireMap.Tokens(AlarmControlPanelStateTokens.All)
        .Map(AlarmControlPanelStateTokens.Disarmed, "disarmed")
        .Map(AlarmControlPanelStateTokens.ArmedHome, "armed_home")
        .Map(AlarmControlPanelStateTokens.ArmedAway, "armed_away")
        .Map(AlarmControlPanelStateTokens.ArmedNight, "armed_night")
        .Map(AlarmControlPanelStateTokens.ArmedVacation, "armed_vacation")
        .Map(AlarmControlPanelStateTokens.ArmedCustomBypass, "armed_custom_bypass")
        .Build();
}
