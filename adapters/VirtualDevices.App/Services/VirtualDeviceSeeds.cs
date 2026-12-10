using System.Text.Json;
using System.Text.Json.Nodes;
using VirtualDevices.App.Models;

namespace VirtualDevices.App.Services;

public static class VirtualDeviceSeeds
{
    private const string DeviceClassKey = "device_class";
    private const string VolumeKey = "volume";
    private const string VoltageKey = "voltage";
    private const string TestModeKey = "test_mode";
    private const string TargetTemperatureKey = "target_temperature";
    private const string TargetHumidityKey = "target_humidity";
    private const string PowerKey = "power";
    private const string IlluminanceKey = "illuminance";
    private const string FanModeKey = "fan_mode";
    private const string EnergyKey = "energy";
    private const string CurrentHumidityKey = "current_humidity";
    private const string CurrentKey = "current";
    private const string CommandKey = "command";
    private const string ColorTempKey = "color_temp";
    private const string BrightnessKey = "brightness";
    private const string AlarmStateKey = "alarm_state";
    private const string SwitchType = "Switch";

    private const string BatteryLowKey = "battery_low";

    private const string MovingKey = "moving";
    private const string HumidityKey = "humidity";

    private const string LightType = "Light";
    private const string EnabledKey = "enabled";
    private const string StateKey = "state";
    private const string CoverType = "Cover";
    private const string PositionKey = "position";
    private const string SensorType = "Sensor";
    private const string BatteryKey = "battery";
    private const string ValuesKey = "values";
    private const string MutedKey = "muted";
    private const string NormalValue = "normal";
    private const string TemperatureKey = "temperature";

    private const string LivingRoom = "Living Room";
    private const string Kitchen = "Kitchen";
    private const string Bedroom = "Bedroom";
    private const string Bathroom = "Bathroom";
    private const string Hallway = "Hallway";
    private const string Office = "Office";
    private const string Garage = "Garage";
    private const string Garden = "Garden";
    private const string Utility = "Utility";

    private static readonly string[] Drift = ["drift"];
    private static readonly string[] DriftMains = ["drift", "mains"];

    public static IReadOnlyCollection<VirtualDeviceDto> Create()
    {
        var now = DateTimeOffset.UtcNow;

        VirtualDeviceDto Device(string sourceId, string name, string type, JsonObject state, string room, string[]? tags = null, JsonObject? features = null) =>
            new(sourceId, name, type, true,
                JsonSerializer.SerializeToElement(state, VirtualJsonContext.Default.JsonObject),
                features is null ? null : JsonSerializer.SerializeToElement(features, VirtualJsonContext.Default.JsonObject),
                room, tags ?? [], null, now, now, []);

        return
        [
            Device("living-room-ceiling-light", "Living Room Ceiling Light", LightType,
                new JsonObject { ["on"] = true, [BrightnessKey] = 80, [ColorTempKey] = 250, ["color_r"] = 255, ["color_g"] = 214, ["color_b"] = 170, ["effect"] = "none", ["color_mode"] = ColorTempKey },
                LivingRoom, features: new JsonObject { ["transition"] = new JsonObject { [EnabledKey] = true } }),
            Device("living-room-floor-lamp", "Floor Lamp", LightType,
                new JsonObject { ["on"] = false, [BrightnessKey] = 30 }, LivingRoom),
            Device("living-room-tv-plug", "TV Smart Plug", "Outlet",
                new JsonObject { [StateKey] = "ON", [PowerKey] = 87.3, [VoltageKey] = 231.2, [CurrentKey] = 0.38, [EnergyKey] = 12.45 }, LivingRoom, Drift),
            Device("living-room-blinds", "Living Room Venetian Blinds", CoverType,
                new JsonObject { [PositionKey] = 75, [StateKey] = "STOP", [MovingKey] = false, ["tilt"] = 30, [BatteryLowKey] = false, [DeviceClassKey] = "blind" }, LivingRoom),
            Device("living-room-motion-sensor", "Living Room Motion Sensor", SensorType,
                new JsonObject { ["motion"] = false, [IlluminanceKey] = 12, [BatteryKey] = 78, [BatteryLowKey] = false }, LivingRoom, Drift),
            Device("living-room-ac", "Living Room Air Conditioner", "Climate",
                new JsonObject { ["local_temperature"] = 24.6, [TargetTemperatureKey] = 23, ["mode"] = "cool", ["running_state"] = "cool", [CurrentHumidityKey] = 48, [TargetHumidityKey] = 50, [FanModeKey] = "auto", ["swing_mode"] = "off", ["swing_horizontal_mode"] = "off", ["occupied_heating_setpoint"] = 21, ["occupied_cooling_setpoint"] = 24 },
                LivingRoom, Drift, features: new JsonObject { ["mode"] = new JsonObject { [ValuesKey] = new JsonArray("off", "heat", "cool", "auto", "dry", "fan_only") } }),
            Device("living-room-tv", "Living Room TV", "MediaPlayer",
                new JsonObject { ["media_state"] = "playing", [VolumeKey] = 35, [MutedKey] = false, ["source"] = "Spotify", ["sound_mode"] = "Movie", ["media_title"] = "Random Access Memories", ["media_artist"] = "Daft Punk" },
                LivingRoom, features: new JsonObject { [CommandKey] = new JsonObject { [EnabledKey] = true } }),
            Device("living-room-vacuum", "Robot Vacuum", "Vacuum",
                new JsonObject { ["activity"] = "docked", ["fan_speed"] = "standard", [BatteryKey] = 100 },
                LivingRoom, features: new JsonObject { [CommandKey] = new JsonObject { [EnabledKey] = true } }),

            Device("kitchen-ceiling-spots", "Kitchen Ceiling Spots", SwitchType,
                new JsonObject { [StateKey] = "ON", ["backlight"] = "ON", ["power_on_behavior"] = "previous" }, Kitchen),
            Device("kitchen-coffee-outlet", "Coffee Machine Plug", "Outlet",
                new JsonObject { [StateKey] = "ON", [PowerKey] = 3.4, [VoltageKey] = 230, [CurrentKey] = 0.015, [EnergyKey] = 4.2 }, Kitchen, Drift),
            Device("kitchen-leak-sensor", "Under-Sink Leak Sensor", SensorType,
                new JsonObject { ["leak"] = false, [BatteryKey] = 88, [BatteryLowKey] = false }, Kitchen),
            Device("kitchen-smoke-co-alarm", "Kitchen Smoke & CO Alarm", "SmokeCoDetector",
                new JsonObject { ["smoke"] = false, ["carbon_monoxide"] = false, ["co_ppm"] = 2, [TestModeKey] = false, [BatteryKey] = 84, [BatteryLowKey] = false }, Kitchen),
            Device("kitchen-gas-detector", "Kitchen Gas Leak Detector", "GasDetector",
                new JsonObject { ["gas"] = false, ["gas_concentration"] = 0, [TestModeKey] = false, ["sensitivity"] = "high", [AlarmStateKey] = NormalValue, [MutedKey] = false, ["fault"] = false, ["end_of_life"] = false, [BatteryKey] = 100 }, Kitchen),
            Device("kitchen-multi-sensor", "Kitchen Multi-Sensor", SensorType,
                new JsonObject { [TemperatureKey] = 24.8, [HumidityKey] = 52, ["gas"] = false }, Kitchen, Drift),

            Device("bedroom-bedside-lamp", "Bedside Lamp", LightType,
                new JsonObject { ["on"] = false, [BrightnessKey] = 30, [ColorTempKey] = 300 }, Bedroom),
            Device("bedroom-trv", "Bedroom Radiator Valve", "Climate",
                new JsonObject
                {
                    ["local_temperature"] = 20.5,
                    [TargetTemperatureKey] = 21,
                    ["mode"] = "heat",
                    ["running_state"] = "heat",
                    ["preset"] = "comfort",
                    [PositionKey] = 64,
                    [BatteryLowKey] = false,
                    ["child_lock"] = "UNLOCK",
                    ["window_detection"] = "OFF",
                    ["away_mode"] = "OFF",
                    ["auto_lock"] = "OFF",
                    ["eco_temperature"] = 17,
                    ["comfort_temperature"] = 21,
                    ["away_preset_temperature"] = 15,
                    ["boost_time"] = 15,
                    ["away_preset_days"] = 7,
                    ["week"] = "weekdays_weekend",
                    ["local_temperature_calibration"] = -0.5,
                    ["workdays_schedule"] = "06:00/21 08:30/17 17:00/21 22:30/17",
                    ["holidays_schedule"] = "08:00/21 23:00/17",
                },
                Bedroom, Drift, features: new JsonObject { ["mode"] = new JsonObject { [ValuesKey] = new JsonArray("off", "heat", "auto") } }),
            Device("bedroom-curtains", "Bedroom Curtains", CoverType,
                new JsonObject { [PositionKey] = 100, [StateKey] = "OPEN", [MovingKey] = false, [DeviceClassKey] = "curtain" }, Bedroom),
            Device("bedroom-climate-sensor", "Bedroom Climate Sensor", SensorType,
                new JsonObject { [TemperatureKey] = 20.5, [HumidityKey] = 50, ["pressure"] = 1013.2, [BatteryKey] = 93, [BatteryLowKey] = false, ["link_quality"] = 142 }, Bedroom, Drift),
            Device("bedroom-presence-radar", "Bedroom Presence Radar", SensorType,
                new JsonObject { ["presence"] = true, ["occupancy"] = true, [IlluminanceKey] = 3 }, Bedroom),
            Device("bedroom-ceiling-fan", "Bedroom Ceiling Fan", "Fan",
                new JsonObject { ["on"] = true, [FanModeKey] = "low", ["percentage"] = 25, ["direction"] = "forward" }, Bedroom),
            Device("bedroom-humidifier", "Bedroom Humidifier", "Humidifier",
                new JsonObject { ["on"] = true, [CurrentHumidityKey] = 38, [TargetHumidityKey] = 45, ["mode"] = "auto", [DeviceClassKey] = "humidifier" },
                Bedroom, features: new JsonObject { ["mode"] = new JsonObject { [ValuesKey] = new JsonArray("auto", "sleep", "baby", "turbo") } }),

            Device("bathroom-climate-sensor", "Bathroom Climate Sensor", SensorType,
                new JsonObject { [TemperatureKey] = 22.5, [HumidityKey] = 68, [BatteryKey] = 80, [BatteryLowKey] = false }, Bathroom, Drift),
            Device("bathroom-leak-sensor", "Bathroom Leak Sensor", SensorType,
                new JsonObject { ["leak"] = false, [BatteryKey] = 90, [BatteryLowKey] = false }, Bathroom),
            Device("bathroom-towel-rail", "Towel Rail", SwitchType,
                new JsonObject { [StateKey] = "OFF" }, Bathroom),
            Device("bathroom-water-heater", "Bathroom Water Heater", "WaterHeater",
                new JsonObject { [StateKey] = "ON", ["current_temperature"] = 52.5, [TargetTemperatureKey] = 55, ["mode"] = "eco", ["away_mode"] = "OFF" }, Bathroom),
            Device("bathroom-dehumidifier", "Bathroom Dehumidifier", "Humidifier",
                new JsonObject { ["on"] = false, [CurrentHumidityKey] = 68, [TargetHumidityKey] = 60, [DeviceClassKey] = "dehumidifier" }, Bathroom),

            Device("hallway-smoke-detector", "Hallway Smoke Detector", "SmokeDetector",
                new JsonObject { ["smoke"] = false, [TestModeKey] = false, [BatteryKey] = 96, [BatteryLowKey] = false, ["end_of_life"] = false, ["fault"] = false, [MutedKey] = false, ["sensitivity"] = "standard", [AlarmStateKey] = NormalValue }, Hallway),
            Device("front-door-lock", "Front Door Lock", "Lock",
                new JsonObject { ["lock_state"] = "LOCKED", [BatteryKey] = 91, [BatteryLowKey] = false, ["door_state"] = "closed", ["changed_by"] = "Keypad · Anna" }, Hallway),
            Device("front-door-contact", "Front Door Contact", SensorType,
                new JsonObject { ["contact_open"] = false, ["vibration"] = false, ["tamper"] = false, [BatteryKey] = 100, [BatteryLowKey] = false }, Hallway),
            Device("hallway-scene-controller", "Hallway 4-Button Remote", "SceneController",
                new JsonObject(), Hallway, features: new JsonObject { ["actions"] = new JsonObject { [ValuesKey] = new JsonArray("1_single", "1_double", "1_hold", "2_single", "2_double", "2_hold", "3_single", "3_double", "3_hold", "4_single", "4_double", "4_hold") } }),
            Device("hallway-alarm-panel", "Hallway Alarm Panel", "AlarmControlPanel",
                new JsonObject { [AlarmStateKey] = "disarmed", [BatteryLowKey] = false }, Hallway),

            Device("office-wall-switch", "Office Wall Switch", SwitchType,
                new JsonObject { [StateKey] = "ON", ["state_l2"] = "OFF" }, Office, features: new JsonObject { ["channels"] = new JsonObject { ["labels"] = new JsonArray("Desk", "Shelf") } }),
            Device("office-air-quality", "Office Air Quality Station", SensorType,
                new JsonObject { ["co2"] = 642, ["voc"] = 118, ["pm1"] = 4.2, ["pm25"] = 7.8, ["pm10"] = 11.5, ["formaldehyde"] = 8.1, ["aqi"] = 23, ["noise"] = 34.5, [TemperatureKey] = 23.1, [HumidityKey] = 38 }, Office, Drift),
            Device("office-slat-blind", "Office Slat Blind", CoverType,
                new JsonObject { [PositionKey] = 100, [StateKey] = "OPEN", [MovingKey] = false, ["tilt_angle"] = 45, [DeviceClassKey] = "shade" }, Office),
            Device("office-desk-fan", "Office Desk Fan", "Fan",
                new JsonObject { ["on"] = false, [FanModeKey] = "medium", ["oscillating"] = true, ["preset_mode"] = NormalValue, [BatteryLowKey] = false },
                Office, features: new JsonObject { ["preset_mode"] = new JsonObject { [ValuesKey] = new JsonArray(NormalValue, "breeze", "sleep") } }),
            Device("office-speaker", "Office Speaker", "MediaPlayer",
                new JsonObject { ["media_state"] = "idle", [VolumeKey] = 20, [MutedKey] = false },
                Office, features: new JsonObject { [CommandKey] = new JsonObject { [EnabledKey] = true } }),

            Device("garage-door", "Garage Door", CoverType,
                new JsonObject { [PositionKey] = 0, [StateKey] = "STOP", [MovingKey] = false, [DeviceClassKey] = "garage" }, Garage),

            Device("garden-outdoor-light", "Garden Outdoor Light", LightType,
                new JsonObject { ["on"] = false }, Garden),
            Device("garden-soil-probe", "Greenhouse Soil Probe", SensorType,
                new JsonObject { ["soil_moisture"] = 31, [TemperatureKey] = 18.4, [BatteryKey] = 64, [BatteryLowKey] = false }, Garden, Drift),
            Device("garden-weather-station", "Garden Weather Station", SensorType,
                new JsonObject { [TemperatureKey] = 16.2, [HumidityKey] = 62, ["pressure"] = 1009.8, [IlluminanceKey] = 54000, ["uv_index"] = 5.2 }, Garden, Drift),
            Device("garden-irrigation-valve", "Irrigation Valve", "Valve",
                new JsonObject { ["open"] = false, ["valve_state"] = "stopped" }, Garden),
            Device("garden-siren", "Garden Alarm Siren", "Siren",
                new JsonObject { ["on"] = false, ["tone"] = "burglar", [VolumeKey] = 80, ["duration"] = 180, ["strobe"] = true }, Garden),

            Device("utility-energy-meter", "Mains Energy Meter", SensorType,
                new JsonObject { [PowerKey] = 1432, [EnergyKey] = 284.5, [VoltageKey] = 233.1, [CurrentKey] = 6.2 }, Utility, DriftMains),
            Device("utility-water-main-valve", "Water Main Valve", "Valve",
                new JsonObject { ["open"] = true, ["valve_state"] = "stopped", [PositionKey] = 100, [BatteryLowKey] = false }, Utility),
        ];
    }
}
