using System.Text.Json;
using Reeve.Contracts.Devices.Canonical;
using Reeve.PluginAbstractions;
using Reeve.PluginAuthoring.Units;
using Reeve.PluginAuthoring.Values;

namespace Reeve.Plugins.VirtualDevices;

internal static class VirtualDeviceMapper
{
    private const double VendorColorTempMinMireds = 153;
    private const double VendorColorTempMaxMireds = 500;

    private static readonly string[] LightEffects = ["none", "blink", "breathe", "colorloop"];

    private static readonly string[] LightColorModes = ["color_temp", "rgb"];

    private static readonly string[] WaterHeaterModes = ["off", "eco", "electric", "gas", "heat_pump", "high_demand", "performance"];

    private static readonly string[] MediaPlayerSources = ["Spotify", "Bluetooth", "AUX", "HDMI 1", "Radio"];

    private static readonly string[] MediaPlayerSoundModes = ["Stereo", "Surround", "Music", "Movie", "Night"];

    private static readonly string[] SirenTones = ["burglar", "fire", "chime", "doorbell"];

    private static readonly string[] HumidifierModes = ["auto", "sleep", "baby", "turbo"];

    private static readonly string[] IndicatorModes = ["off", "on", "off/on", "on/off"];

    private static readonly string[] FanPresetModes = ["normal", "breeze", "sleep"];

    private static readonly string[] VacuumFanSpeeds = ["quiet", "standard", "turbo", "max"];

    private static readonly string[] AlarmPanelStates = ["disarmed", "armed_home", "armed_away", "armed_night"];

    private static readonly string[] SceneControllerActions =
    [
        "1_single", "1_double", "1_hold",
        "2_single", "2_double", "2_hold",
        "3_single", "3_double", "3_hold",
        "4_single", "4_double", "4_hold",
    ];

    public static TypedDiscoveredDevice Map(VirtualDeviceDto device)
    {
        var sourceTopic = $"virtual-devices/{device.SourceId}";
        var features = device.Features;

        return NormalizeType(device.DeviceType) switch
        {
            "light" => new DiscoveredLightDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                Toggle(features, "on", "State", true),
                OptNumeric(device, "brightness", "Brightness", true, 0, 100, 1),
                OptColorTempKelvin(device),
                OptColor(device, "color_r", "color_g", "color_b", "Color", true),
                OptOpenEnum(device, "effect", "Effect", true, LightEffects),
                UnmappedProperties: Unmapped(device),
                Transition: OptNumeric(device, "transition", "Transition", true, 0, 300, 0.1),
                ColorMode: OptOpenEnum(device, "color_mode", "Color Mode", false, LightColorModes)),

            "switch" => new DiscoveredSwitchDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                Channels(device),
                OptToggle(device, "backlight", "Backlight", true),
                OptEnum(device, "power_on_behavior", "Power-On Behavior", true, ["off", "on", "previous"], VirtualDevicesCanonicalMaps.PowerOnBehavior),
                Unmapped(device),
                ChildLock: OptEnum(device, "child_lock", "Child Lock", true, ["LOCK", "UNLOCK"], VirtualDevicesCanonicalMaps.ChildLock),
                IndicatorMode: OptOpenEnum(device, "indicator_mode", "Indicator Mode", true, IndicatorModes)),

            "outlet" => new DiscoveredOutletDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                Channels(device),
                OptNumeric(device, "power", "Power", false, 0, null, null, "W"),
                OptNumeric(device, "voltage", "Voltage", false, 0, null, null, "V"),
                OptNumeric(device, "current", "Current", false, 0, null, null, "A"),
                OptNumeric(device, "energy", "Energy", false, 0, null, null, "kWh"),
                Unmapped(device),
                Backlight: OptToggle(device, "backlight", "Backlight", true),
                PowerOnBehavior: OptEnum(device, "power_on_behavior", "Power-On Behavior", true, ["off", "on", "previous"], VirtualDevicesCanonicalMaps.PowerOnBehavior),
                ChildLock: OptEnum(device, "child_lock", "Child Lock", true, ["LOCK", "UNLOCK"], VirtualDevicesCanonicalMaps.ChildLock),
                IndicatorMode: OptOpenEnum(device, "indicator_mode", "Indicator Mode", true, IndicatorModes)),

            "sensor" => new DiscoveredSensorDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                OptNumeric(device, "temperature", "Temperature", false, -40, 85, 0.1, "C"),
                OptNumeric(device, "humidity", "Humidity", false, 0, 100, 1, "%"),
                OptNumeric(device, "illuminance", "Illuminance", false, 0, null, 1, "lx"),
                OptToggle(device, "motion", "Motion Detected", false),
                OptToggle(device, "battery_low", "Battery Low", false),
                OptNumeric(device, "battery", "Battery Level", false, 0, 100, 1, "%"),
                Unmapped(device),
                ContactOpen: OptToggle(device, "contact_open", "Contact Open", false),
                Co2: OptNumeric(device, "co2", "CO₂", false, 0, 10000, 1, "ppm"),
                Voc: OptNumeric(device, "voc", "VOC", false, 0, 1000, 1, "µg/m³"),
                Pm1: OptNumeric(device, "pm1", "PM1", false, 0, 1000, 0.1, "µg/m³"),
                Pm25: OptNumeric(device, "pm25", "PM2.5", false, 0, 1000, 0.1, "µg/m³"),
                Pm10: OptNumeric(device, "pm10", "PM10", false, 0, 1000, 0.1, "µg/m³"),
                Formaldehyde: OptNumeric(device, "formaldehyde", "Formaldehyde", false, 0, 1000, 0.1, "µg/m³"),
                AirQualityIndex: OptNumeric(device, "aqi", "Air Quality Index", false, 0, 500, 1),
                SoilMoisture: OptNumeric(device, "soil_moisture", "Soil Moisture", false, 0, 100, 1, "%"),
                Noise: OptNumeric(device, "noise", "Noise", false, 0, 150, 0.5, "dB"),
                UvIndex: OptNumeric(device, "uv_index", "UV Index", false, 0, 12, 0.1),
                Power: OptNumeric(device, "power", "Power", false, 0, null, null, "W"),
                Energy: OptNumeric(device, "energy", "Energy", false, 0, null, null, "kWh"),
                Voltage: OptNumeric(device, "voltage", "Voltage", false, 0, null, null, "V"),
                Current: OptNumeric(device, "current", "Current", false, 0, null, null, "A"),
                OccupancyDetected: OptToggle(device, "occupancy", "Occupancy Detected", false),
                PresenceDetected: OptToggle(device, "presence", "Presence Detected", false),
                LeakDetected: OptToggle(device, "leak", "Leak Detected", false),
                VibrationDetected: OptToggle(device, "vibration", "Vibration Detected", false),
                TamperDetected: OptToggle(device, "tamper", "Tamper Detected", false),
                GasDetected: OptToggle(device, "gas", "Gas Detected", false),
                Pressure: OptNumeric(device, "pressure", "Pressure", false, 300, 1100, 0.1, "hPa"),
                LinkQuality: OptNumeric(device, "link_quality", "Link Quality", false, 0, 255, 1, "lqi")),

            "climate" => new DiscoveredClimateDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                OptNumeric(device, "local_temperature", "Current Temperature", false, -40, 80, 0.1, "C"),
                OptNumeric(device, "target_temperature", "Target Temperature", true, 5, 35, 0.5, "C"),
                OptEnum(device, "mode", "System Mode", true, ["off", "heat", "cool", "auto"], VirtualDevicesCanonicalMaps.ClimateMode),
                OptEnum(device, "running_state", "Running State", false, ["idle", "heat", "cool"], VirtualDevicesCanonicalMaps.ClimateRunningState),
                LocalTemperatureCalibration: OptNumeric(device, "local_temperature_calibration", "Temperature Calibration", true, -10, 10, 0.1, "C"),
                Preset: OptEnum(device, "preset", "Preset", true, ["manual", "comfort", "eco", "away", "boost"], VirtualDevicesCanonicalMaps.ClimatePreset),
                Position: OptNumeric(device, "position", "Valve Position", false, 0, 100, 1, "%"),
                BatteryLow: OptToggle(device, "battery_low", "Battery Low", false),
                WorkdaysSchedule: OptText(device, "workdays_schedule", "Workdays Schedule", true),
                HolidaysSchedule: OptText(device, "holidays_schedule", "Holidays Schedule", true),
                ChildLock: OptEnum(device, "child_lock", "Child Lock", true, ["LOCK", "UNLOCK"], VirtualDevicesCanonicalMaps.ChildLock),
                AwayMode: OptEnum(device, "away_mode", "Away Mode", true, ["ON", "OFF"], VirtualDevicesCanonicalMaps.EnabledDisabled),
                AutoLock: OptEnum(device, "auto_lock", "Auto Lock", true, ["ON", "OFF"], VirtualDevicesCanonicalMaps.EnabledDisabled),
                WindowDetection: OptEnum(device, "window_detection", "Window Detection", true, ["ON", "OFF"], VirtualDevicesCanonicalMaps.EnabledDisabled),
                EcoTemperature: OptNumeric(device, "eco_temperature", "Eco Temperature", true, 5, 35, 0.5, "C"),
                ComfortTemperature: OptNumeric(device, "comfort_temperature", "Comfort Temperature", true, 5, 35, 0.5, "C"),
                AwayPresetTemperature: OptNumeric(device, "away_preset_temperature", "Away Preset Temperature", true, 5, 35, 0.5, "C"),
                BoostTime: OptNumeric(device, "boost_time", "Boost Time", true, 0, 1440, 1, "min"),
                AwayPresetDays: OptNumeric(device, "away_preset_days", "Away Preset Days", true, 1, 365, 1, "d"),
                Week: OptEnum(device, "week", "Week Format", true, ["weekdays_weekend", "six_one", "every_day", "per_day"], VirtualDevicesCanonicalMaps.ScheduleWeek),
                UnmappedProperties: Unmapped(device),
                HeatingSetpoint: OptNumeric(device, "occupied_heating_setpoint", "Heating Setpoint", true, 5, 35, 0.5, "C"),
                CoolingSetpoint: OptNumeric(device, "occupied_cooling_setpoint", "Cooling Setpoint", true, 5, 35, 0.5, "C"),
                CurrentHumidity: OptNumeric(device, "current_humidity", "Current Humidity", false, 0, 100, 1, "%"),
                TargetHumidity: OptNumeric(device, "target_humidity", "Target Humidity", true, 30, 70, 1, "%"),
                FanMode: OptEnum(device, "fan_mode", "Fan Mode", true, ["auto", "low", "medium", "high"], VirtualDevicesCanonicalMaps.ClimateFanMode),
                SwingMode: OptEnum(device, "swing_mode", "Swing Mode", true, ["off", "on", "auto"], VirtualDevicesCanonicalMaps.ClimateSwingMode),
                SwingHorizontalMode: OptEnum(device, "swing_horizontal_mode", "Horizontal Swing", true, ["off", "on", "auto"], VirtualDevicesCanonicalMaps.ClimateSwingMode)),

            "cover" => new DiscoveredCoverDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                Numeric(features, "position", "Position", true, 0, 100, 1, "%"),
                OptEnum(device, "state", "State", true, ["OPEN", "CLOSE", "STOP"], VirtualDevicesCanonicalMaps.CoverState),
                OptToggle(device, "moving", "Moving", false),
                TiltAngle: OptNumeric(device, "tilt_angle", "Tilt Angle", true, 0, 360, 1, "°"),
                BatteryLow: OptToggle(device, "battery_low", "Battery Low", false),
                UnmappedProperties: Unmapped(device),
                TiltPercent: OptNumeric(device, "tilt", "Tilt", true, 0, 100, 1, "%"),
                DeviceClass: OptEnum(device, "device_class", "Device Class", false, DomainFromState(device, "device_class", ["garage", "blind", "curtain", "shade"]), VirtualDevicesCanonicalMaps.CoverDeviceClass)),

            "lock" => new DiscoveredLockDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                Enum(features, "lock_state", "Lock State", true, ["LOCKED", "UNLOCKED", "JAMMED"], VirtualDevicesCanonicalMaps.LockState),
                OptNumeric(device, "battery", "Battery Level", false, 0, 100, 1, "%"),
                OptToggle(device, "battery_low", "Battery Low", false),
                Unmapped(device),
                DoorState: OptEnum(device, "door_state", "Door State", false, ["open", "closed", "opening", "closing", "ajar"], VirtualDevicesCanonicalMaps.DoorState),
                ChangedBy: OptText(device, "changed_by", "Changed By", false)),

            "fan" => new DiscoveredFanDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                Toggle(features, "on", "State", true),
                OptEnum(device, "fan_mode", "Fan Mode", true, ["low", "medium", "high", "auto"], VirtualDevicesCanonicalMaps.FanMode),
                OptToggle(device, "oscillating", "Oscillating", true),
                BatteryLow: OptToggle(device, "battery_low", "Battery Low", false),
                UnmappedProperties: Unmapped(device),
                SpeedPercent: OptNumeric(device, "percentage", "Speed", true, 0, 100, 1, "%"),
                PresetMode: OptOpenEnum(device, "preset_mode", "Preset", true, FanPresetModes),
                Direction: OptEnum(device, "direction", "Direction", true, ["forward", "reverse"], VirtualDevicesCanonicalMaps.FanDirection)),

            "smokecodetector" or "smokedetector" or "carbonmonoxidedetector" => new DiscoveredSmokeCoDetectorDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                OptToggle(device, "smoke", "Smoke Detected", false),
                OptToggle(device, "carbon_monoxide", "CO Detected", false),
                OptNumeric(device, "co_ppm", "CO PPM", false, 0, null, 1, "ppm"),
                OptToggle(device, "test_mode", "Test Mode", true),
                OptNumeric(device, "battery", "Battery Level", false, 0, 100, 1, "%"),
                OptToggle(device, "battery_low", "Battery Low", false),
                Unmapped(device),
                EndOfLife: OptToggle(device, "end_of_life", "End Of Life", false),
                FaultDetected: OptToggle(device, "fault", "Fault Detected", false),
                Muted: OptToggle(device, "muted", "Muted", true),
                Sensitivity: OptEnum(device, "sensitivity", "Sensitivity", true, ["low", "standard", "high"], VirtualDevicesCanonicalMaps.DetectorSensitivity),
                AlarmState: OptEnum(device, "alarm_state", "Alarm State", false, ["normal", "warning", "critical"], VirtualDevicesCanonicalMaps.DetectorAlarmState)),

            "gasdetector" => new DiscoveredGasDetectorDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                OptToggle(device, "gas", "Gas Detected", false),
                OptNumeric(device, "gas_concentration", "Gas Concentration", false, 0, null, 1, "ppm"),
                OptToggle(device, "test_mode", "Test Mode", true),
                OptNumeric(device, "battery", "Battery Level", false, 0, 100, 1, "%"),
                OptToggle(device, "battery_low", "Battery Low", false),
                Unmapped(device),
                EndOfLife: OptToggle(device, "end_of_life", "End Of Life", false),
                FaultDetected: OptToggle(device, "fault", "Fault Detected", false),
                Muted: OptToggle(device, "muted", "Muted", true),
                Sensitivity: OptEnum(device, "sensitivity", "Sensitivity", true, ["low", "standard", "high"], VirtualDevicesCanonicalMaps.DetectorSensitivity),
                AlarmState: OptEnum(device, "alarm_state", "Alarm State", false, ["normal", "warning", "critical"], VirtualDevicesCanonicalMaps.DetectorAlarmState)),

            "valve" => new DiscoveredValveDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                Toggle(features, "open", "Open", true),
                OptEnum(device, "valve_state", "State", false, ["opening", "closing", "stopped"], VirtualDevicesCanonicalMaps.ValveState),
                OptNumeric(device, "position", "Position", true, 0, 100, 1, "%"),
                OptToggle(device, "battery_low", "Battery Low", false),
                Unmapped(device)),

            "siren" => new DiscoveredSirenDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                Toggle(features, "on", "State", true),
                OptOpenEnum(device, "tone", "Tone", true, SirenTones),
                OptNumeric(device, "volume", "Volume", true, 0, 100, 1, "%"),
                OptNumeric(device, "duration", "Duration", true, 0, 600, 1, "s"),
                Unmapped(device),
                Strobe: OptToggle(device, "strobe", "Strobe", true)),

            "humidifier" or "dehumidifier" => new DiscoveredHumidifierDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                Toggle(features, "on", "State", true),
                OptNumeric(device, "current_humidity", "Current Humidity", false, 0, 100, 1, "%"),
                OptNumeric(device, "target_humidity", "Target Humidity", true, 30, 80, 1, "%"),
                OptOpenEnum(device, "mode", "Mode", true, HumidifierModes),
                OptEnum(device, "device_class", "Device Class", false, DomainFromState(device, "device_class", ["humidifier", "dehumidifier"]), VirtualDevicesCanonicalMaps.HumidifierDeviceClass),
                OptToggle(device, "battery_low", "Battery Low", false),
                Unmapped(device)),

            "waterheater" => new DiscoveredWaterHeaterDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                Toggle(features, "state", "State", true),
                OptNumeric(device, "current_temperature", "Current Temperature", false, 0, 100, 0.5, "C"),
                OptNumeric(device, "target_temperature", "Target Temperature", true, 30, 80, 0.5, "C"),
                OptOpenEnum(device, "mode", "Mode", true, WaterHeaterModes),
                OptToggle(device, "away_mode", "Away Mode", true),
                Unmapped(device)),

            "vacuum" => MapVacuum(device, sourceTopic),

            "mediaplayer" => new DiscoveredMediaPlayerDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                State: OptEnum(device, "media_state", "State", false, ["off", "idle", "playing", "paused", "buffering", "standby", "on"], VirtualDevicesCanonicalMaps.MediaPlayerState),
                Volume: OptNumeric(device, "volume", "Volume", true, 0, 100, 1, "%"),
                IsMuted: OptToggle(device, "muted", "Muted", true),
                Source: OptOpenEnum(device, "source", "Source", true, MediaPlayerSources),
                SoundMode: OptOpenEnum(device, "sound_mode", "Sound Mode", true, MediaPlayerSoundModes),
                MediaTitle: OptText(device, "media_title", "Media Title", false),
                MediaArtist: OptText(device, "media_artist", "Media Artist", false),
                Command: OptEnum(device, "command", "Command", true, ["play", "pause", "stop", "next", "previous"], VirtualDevicesCanonicalMaps.MediaPlayerCommand),
                UnmappedProperties: Unmapped(device)),

            "alarmcontrolpanel" => new DiscoveredAlarmControlPanelDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                Enum(features, "alarm_state", "Alarm State", true, FeatureValues(features, "alarm_state", AlarmPanelStates), VirtualDevicesCanonicalMaps.AlarmControlPanelState),
                OptToggle(device, "battery_low", "Battery Low", false),
                Unmapped(device)),

            "camera" => new DiscoveredCameraDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                StreamState: OptEnum(device, "stream_state", "Stream State", false, ["idle", "streaming", "unavailable"], VirtualDevicesCanonicalMaps.CameraStreamState),
                Motion: OptToggle(device, "motion", "Motion", false),
                MotionDetection: OptToggle(device, "motion_detection", "Motion Detection", false),
                PrivacyShutter: OptToggle(device, "privacy_shutter", "Privacy Shutter", false),
                Recording: OptToggle(device, "recording", "Recording", false),
                Pan: OptNumeric(device, "pan", "Pan", false, 0, 360, 1, "°"),
                Tilt: OptNumeric(device, "tilt", "Tilt", false, -90, 90, 1, "°"),
                Zoom: OptNumeric(device, "zoom", "Zoom", false, 0, 100, 1, "%"),
                PtzPreset: OptOpenEnum(device, "ptz_preset", "PTZ Preset", false, []),
                UnmappedProperties: Unmapped(device)),

            "coordinator" => new DiscoveredCoordinatorDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                FirmwareVersion: OptText(device, "software_build_id", "Firmware Version", false),
                NetworkAddress: OptText(device, "network_address", "Network Address", false),
                UnmappedProperties: Unmapped(device)),

            "scenecontroller" or "remote" or "button" => new DiscoveredSceneControllerDevice(
                device.SourceId,
                device.FriendlyName,
                sourceTopic,
                [.. FeatureValues(features, "actions", SceneControllerActions)],
                Unmapped(device)),

            _ => new DiscoveredUnknownDevice(device.SourceId, device.FriendlyName, sourceTopic, Unmapped(device))
        };
    }

    private static DiscoveredVacuumDevice MapVacuum(VirtualDeviceDto device, string sourceTopic)
    {
        var areas = VacuumAreas(device);
        return new DiscoveredVacuumDevice(
            device.SourceId,
            device.FriendlyName,
            sourceTopic,
            OptEnum(device, "activity", "Activity", false, ["cleaning", "docked", "idle", "paused", "returning", "error"], VirtualDevicesCanonicalMaps.VacuumActivity),
            OptEnum(device, "command", "Command", true, ["start", "pause", "stop", "returnToBase", "locate"], VirtualDevicesCanonicalMaps.VacuumCommand),
            OptOpenEnum(device, "fan_speed", "Fan Speed", true, VacuumFanSpeeds),
            OptNumeric(device, "battery", "Battery Level", false, 0, 100, 1, "%"),
            Unmapped(device))
        {
            SelectedAreas = areas.Count > 0
                ? new DiscoveredTokenSetFeature("selected_areas", "Rooms", true, [.. areas.Select(a => a.Token)]) { Options = areas }
                : null,
            CurrentArea = areas.Count > 0
                ? new DiscoveredEnumFeature("current_area", "Current Room", false, [.. areas.Select(a => a.Token)]) { Options = areas }
                : null,
        };
    }

    private static string NormalizeType(string value) =>
        value.Replace(" ", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal).ToLowerInvariant();


    private static bool IsPresent(VirtualDeviceDto device, string featureKey)
    {
        var enabled = ReadFeatureBool(device.Features, featureKey, "enabled");
        if (enabled.HasValue)
        {
            return enabled.Value;
        }

        var stateKey = ReadFeatureString(device.Features, featureKey, "stateKey") ?? featureKey;
        return StateHas(device.State, stateKey);
    }

    private static bool StateHas(JsonElement state, string key) =>
        state.ValueKind == JsonValueKind.Object && state.TryGetProperty(key, out _);

    private static DiscoveredToggleFeature? OptToggle(VirtualDeviceDto device, string key, string displayName, bool controllable) =>
        IsPresent(device, key) ? Toggle(device.Features, key, displayName, controllable) : null;

    private static DiscoveredNumericFeature? OptNumeric(VirtualDeviceDto device, string key, string displayName, bool controllable, double? min = null, double? max = null, double? step = null, string? unit = null) =>
        IsPresent(device, key) ? Numeric(device.Features, key, displayName, controllable, min, max, step, unit) : null;

    private static DiscoveredEnumFeature? OptEnum(VirtualDeviceDto device, string key, string displayName, bool controllable, IReadOnlyCollection<string> defaultValues, ValueMap<string> canonicalMap) =>
        IsPresent(device, key) ? Enum(device.Features, key, displayName, controllable, FeatureValues(device.Features, key, defaultValues), canonicalMap) : null;

    private static DiscoveredEnumFeature? OptOpenEnum(VirtualDeviceDto device, string key, string displayName, bool controllable, IReadOnlyCollection<string> defaultOptions) =>
        IsPresent(device, key) ? OpenEnum(device.Features, key, displayName, controllable, FeatureValues(device.Features, key, defaultOptions)) : null;

    private static DiscoveredTextFeature? OptText(VirtualDeviceDto device, string key, string displayName, bool controllable) =>
        IsPresent(device, key) ? Text(device.Features, key, displayName, controllable) : null;

    private static DiscoveredNumericFeature? OptColorTempKelvin(VirtualDeviceDto device) =>
        IsPresent(device, "color_temp") ? ColorTempKelvin(device.Features, VendorColorTempMinMireds, VendorColorTempMaxMireds) : null;

    private static DiscoveredColorFeature? OptColor(VirtualDeviceDto device, string red, string green, string blue, string displayName, bool controllable)
    {
        var enabled = ReadFeatureBool(device.Features, "color", "enabled");
        var present = enabled ?? (StateHas(device.State, red) && StateHas(device.State, green) && StateHas(device.State, blue));
        return present ? Color(device.Features, red, green, blue, displayName, controllable) : null;
    }

    private static IReadOnlyCollection<string> DomainFromState(VirtualDeviceDto device, string key, IReadOnlyCollection<string> fallback)
    {
        var stateKey = ReadFeatureString(device.Features, key, "stateKey") ?? key;
        if (device.State.ValueKind == JsonValueKind.Object &&
            device.State.TryGetProperty(stateKey, out var value) &&
            value.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(value.GetString()))
        {
            return [value.GetString()!];
        }

        return fallback;
    }

    internal const int MaxVacuumAreas = 256;

    private static IReadOnlyList<CapabilityOption> VacuumAreas(VirtualDeviceDto device)
    {
        if (!TryGetFeature(device.Features, "areas", out var areas) || areas.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        if (areas.GetArrayLength() > MaxVacuumAreas)
        {
            throw new InvalidOperationException($"Vacuum '{device.SourceId}': features.areas has more than {MaxVacuumAreas} entries.");
        }

        var options = new List<CapabilityOption>();
        var tokens = new HashSet<string>(StringComparer.Ordinal);
        var ids = new HashSet<long>();
        foreach (var area in areas.EnumerateArray())
        {
            if (area.ValueKind != JsonValueKind.Object || !area.TryGetProperty("id", out var id) || !id.TryGetInt64(out var number))
            {
                throw new InvalidOperationException($"Vacuum '{device.SourceId}': every entry of features.areas needs a numeric id.");
            }

            var name = area.TryGetProperty("name", out var label) && label.ValueKind == JsonValueKind.String ? label.GetString()?.Trim() : null;
            var token = string.IsNullOrEmpty(name) ? $"Area {number}" : name;
            if (!tokens.Add(token) | !ids.Add(number))
            {
                throw new InvalidOperationException($"Vacuum '{device.SourceId}': area '{token}' (id {number}) repeats a name or an id.");
            }

            options.Add(new CapabilityOption(token, number.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        return options;
    }

    private static IReadOnlyCollection<DiscoveredSwitchChannel> Channels(VirtualDeviceDto device)
    {
        var labels = ReadChannelLabels(device.Features);
        var keepBlank = ReadFeatureBool(device.Features, "channels", "unlabelled") == true;
        var count = Math.Max(1, labels?.Length ?? 1);
        var channels = new List<DiscoveredSwitchChannel>(count);
        for (var index = 0; index < count; index++)
        {
            var stateKey = index == 0 ? "state" : $"state_l{index + 1}";
            var label = keepBlank ? labels?.ElementAtOrDefault(index)?.Trim() ?? "" : LabelFor(labels, index, index == 0 ? "State" : $"Channel {index + 1}");
            channels.Add(new DiscoveredSwitchChannel(index, label, stateKey, true)
            {
                SourceId = stateKey
            });
        }

        return channels;
    }

    private static string LabelFor(string[]? labels, int index, string fallback) =>
        labels is not null && index < labels.Length && !string.IsNullOrWhiteSpace(labels[index]) ? labels[index] : fallback;

    private static IReadOnlyCollection<string> FeatureValues(JsonElement? features, string key, IReadOnlyCollection<string> defaults) =>
        ReadFeatureStringArray(features, key, "values") ?? defaults;


    private static DiscoveredToggleFeature Toggle(JsonElement? features, string key, string displayName, bool controllable) =>
        new(ReadFeatureString(features, key, "stateKey") ?? key, ReadFeatureString(features, key, "displayName") ?? displayName, ReadFeatureBool(features, key, "isControllable") ?? controllable);

    public static bool ParseToggle(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.True) return true;
        if (element.ValueKind == JsonValueKind.False) return false;
        if (element.ValueKind == JsonValueKind.String)
        {
            var s = element.GetString();
            return string.Equals(s, "ON", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "true", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(s, "1", StringComparison.OrdinalIgnoreCase);
        }
        if (element.ValueKind == JsonValueKind.Number)
        {
            return element.GetDouble() > 0;
        }
        return false;
    }

    private static DiscoveredNumericFeature Numeric(JsonElement? features, string key, string displayName, bool controllable, double? min = null, double? max = null, double? step = null, string? unit = null) =>
        new(ReadFeatureString(features, key, "stateKey") ?? key, ReadFeatureString(features, key, "displayName") ?? displayName, ReadFeatureBool(features, key, "isControllable") ?? controllable, min, max, step, unit);

    private static DiscoveredNumericFeature ColorTempKelvin(JsonElement? features, double minMireds, double maxMireds) =>
        new(
            ReadFeatureString(features, "color_temp", "stateKey") ?? "color_temp",
            ReadFeatureString(features, "color_temp", "displayName") ?? "Color Temperature",
            ReadFeatureBool(features, "color_temp", "isControllable") ?? true,
            MinValue: UnitConverters.MiredsToKelvin(maxMireds),
            MaxValue: UnitConverters.MiredsToKelvin(minMireds),
            Step: null,
            Unit: null);

    private static DiscoveredEnumFeature Enum(JsonElement? features, string key, string displayName, bool controllable, IReadOnlyCollection<string> values, ValueMap<string> canonicalMap)
    {
        var canonicalTokens = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var vendorValue in values)
        {
            if (canonicalMap.TryMap(vendorValue, out var canonical) && seen.Add(canonical))
            {
                canonicalTokens.Add(canonical);
            }
        }

        return new(ReadFeatureString(features, key, "stateKey") ?? key, ReadFeatureString(features, key, "displayName") ?? displayName, ReadFeatureBool(features, key, "isControllable") ?? controllable, canonicalTokens);
    }

    private static DiscoveredEnumFeature OpenEnum(JsonElement? features, string key, string displayName, bool controllable, IReadOnlyCollection<string> options) =>
        new(ReadFeatureString(features, key, "stateKey") ?? key, ReadFeatureString(features, key, "displayName") ?? displayName, ReadFeatureBool(features, key, "isControllable") ?? controllable, options);

    private static DiscoveredColorFeature Color(JsonElement? features, string red, string green, string blue, string displayName, bool controllable) =>
        new(red, green, blue, displayName, ReadFeatureBool(features, red, "isControllable") ?? controllable);

    private static DiscoveredTextFeature Text(JsonElement? features, string key, string displayName, bool controllable) =>
        new(ReadFeatureString(features, key, "stateKey") ?? key, ReadFeatureString(features, key, "displayName") ?? displayName, ReadFeatureBool(features, key, "isControllable") ?? controllable);

    private static string? ReadFeatureString(JsonElement? features, string featureName, string propertyName)
    {
        if (!TryGetFeature(features, featureName, out var feature) ||
            !feature.TryGetProperty(propertyName, out var property) ||
            property.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return property.GetString();
    }

    private static bool? ReadFeatureBool(JsonElement? features, string featureName, string propertyName)
    {
        if (!TryGetFeature(features, featureName, out var feature) ||
            !feature.TryGetProperty(propertyName, out var property) ||
            property.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return null;
        }

        return property.GetBoolean();
    }

    private static string[]? ReadFeatureStringArray(JsonElement? features, string featureName, string propertyName)
    {
        if (!TryGetFeature(features, featureName, out var feature) ||
            !feature.TryGetProperty(propertyName, out var property) ||
            property.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var values = property.EnumerateArray()
            .Where(element => element.ValueKind == JsonValueKind.String)
            .Select(element => element.GetString()!)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .ToArray();
        return values.Length > 0 ? values : null;
    }

    private static string[]? ReadChannelLabels(JsonElement? features)
    {
        if (!TryGetFeature(features, "channels", out var channel) ||
            !channel.TryGetProperty("labels", out var labels) ||
            labels.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        return labels.EnumerateArray()
            .Select(element => element.ValueKind == JsonValueKind.String ? element.GetString() ?? "" : "")
            .ToArray();
    }

    private static bool TryGetFeature(JsonElement? features, string featureName, out JsonElement feature)
    {
        feature = default;
        if (features is null || features.Value.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        return features.Value.TryGetProperty(featureName, out feature);
    }

    private static IReadOnlyCollection<DiscoveredUnmappedProperty> Unmapped(VirtualDeviceDto device)
    {
        if (device.State.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        var known = KnownKeys(NormalizeType(device.DeviceType));
        var result = new List<DiscoveredUnmappedProperty>();
        foreach (var property in device.State.EnumerateObject())
        {
            if (known.Contains(property.Name) || IsChannelKey(property.Name))
            {
                continue;
            }

            result.Add(new DiscoveredUnmappedProperty(
                property.Name,
                BuildDisplayName(property.Name),
                true,
                property.Value.ValueKind.ToString(),
                property.Value.GetRawText()));
        }

        return result;
    }

    private static bool IsChannelKey(string key) =>
        key.StartsWith("state_l", StringComparison.Ordinal) && int.TryParse(key["state_l".Length..], out var suffix) && suffix >= 2;

    private static HashSet<string> KnownKeys(string deviceType) => deviceType switch
    {
        "light" => ["on", "brightness", "color_temp", "color_r", "color_g", "color_b", "effect", "color_mode", "transition"],
        "switch" => ["state", "backlight", "power_on_behavior", "child_lock", "indicator_mode"],
        "outlet" => ["state", "power", "voltage", "current", "energy", "backlight", "power_on_behavior", "child_lock", "indicator_mode"],
        "sensor" =>
        [
            "temperature", "humidity", "illuminance", "pressure", "motion", "battery_low", "battery",
            "link_quality", "contact_open", "co2", "voc", "pm1", "pm25", "pm10", "formaldehyde", "aqi",
            "soil_moisture", "noise", "uv_index", "power", "energy", "voltage", "current", "occupancy",
            "presence", "leak", "vibration", "tamper", "gas",
        ],
        "climate" =>
        [
            "local_temperature", "target_temperature", "mode", "running_state", "preset",
            "occupied_heating_setpoint", "occupied_cooling_setpoint", "local_temperature_calibration",
            "position", "battery_low", "workdays_schedule", "holidays_schedule", "child_lock", "away_mode",
            "auto_lock", "window_detection", "eco_temperature", "comfort_temperature",
            "away_preset_temperature", "boost_time", "away_preset_days", "week", "current_humidity",
            "target_humidity", "fan_mode", "swing_mode", "swing_horizontal_mode",
        ],
        "cover" => ["position", "state", "moving", "tilt", "tilt_angle", "battery_low", "device_class"],
        "lock" => ["lock_state", "battery", "battery_low", "door_state", "changed_by"],
        "fan" => ["on", "fan_mode", "oscillating", "percentage", "preset_mode", "direction", "battery_low"],
        "smokecodetector" or "smokedetector" or "carbonmonoxidedetector" =>
            ["smoke", "carbon_monoxide", "co_ppm", "test_mode", "battery", "battery_low", "end_of_life", "fault", "muted", "sensitivity", "alarm_state"],
        "gasdetector" =>
            ["gas", "gas_concentration", "test_mode", "battery", "battery_low", "end_of_life", "fault", "muted", "sensitivity", "alarm_state"],
        "valve" => ["open", "valve_state", "position", "battery_low"],
        "siren" => ["on", "tone", "volume", "duration", "strobe"],
        "humidifier" or "dehumidifier" => ["on", "current_humidity", "target_humidity", "mode", "device_class", "battery_low"],
        "waterheater" => ["state", "current_temperature", "target_temperature", "mode", "away_mode"],
        "vacuum" => ["activity", "command", "fan_speed", "battery", "selected_areas", "current_area"],
        "camera" => ["stream_state", "motion", "motion_detection", "privacy_shutter", "recording", "pan", "tilt", "zoom", "ptz_preset"],
        "coordinator" => ["software_build_id", "network_address"],
        "mediaplayer" => ["media_state", "volume", "muted", "source", "sound_mode", "media_title", "media_artist", "command"],
        "alarmcontrolpanel" => ["alarm_state", "battery_low"],
        "scenecontroller" or "remote" or "button" => ["action"],
        _ => []
    };

    private static string BuildDisplayName(string value) =>
        string.Join(' ', value.Split(['_', '-', '.'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
}
