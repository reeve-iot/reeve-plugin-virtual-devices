using System.Text.Json;
using System.Text.Json.Nodes;
using VirtualDevices.App.Models;

namespace VirtualDevices.App.Services;

public static class VirtualDeviceSeeds
{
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
            Device("living-room-ceiling-light", "Living Room Ceiling Light", "Light",
                new JsonObject { ["on"] = true, ["brightness"] = 80, ["color_temp"] = 250, ["color_r"] = 255, ["color_g"] = 214, ["color_b"] = 170, ["effect"] = "none", ["color_mode"] = "color_temp" },
                LivingRoom, features: new JsonObject { ["transition"] = new JsonObject { ["enabled"] = true } }),
            Device("living-room-floor-lamp", "Floor Lamp", "Light",
                new JsonObject { ["on"] = false, ["brightness"] = 30 }, LivingRoom),
            Device("living-room-tv-plug", "TV Smart Plug", "Outlet",
                new JsonObject { ["state"] = "ON", ["power"] = 87.3, ["voltage"] = 231.2, ["current"] = 0.38, ["energy"] = 12.45 }, LivingRoom, Drift),
            Device("living-room-blinds", "Living Room Venetian Blinds", "Cover",
                new JsonObject { ["position"] = 75, ["state"] = "STOP", ["moving"] = false, ["tilt"] = 30, ["battery_low"] = false, ["device_class"] = "blind" }, LivingRoom),
            Device("living-room-motion-sensor", "Living Room Motion Sensor", "Sensor",
                new JsonObject { ["motion"] = false, ["illuminance"] = 12, ["battery"] = 78, ["battery_low"] = false }, LivingRoom, Drift),
            Device("living-room-ac", "Living Room Air Conditioner", "Climate",
                new JsonObject { ["local_temperature"] = 24.6, ["target_temperature"] = 23, ["mode"] = "cool", ["running_state"] = "cool", ["current_humidity"] = 48, ["target_humidity"] = 50, ["fan_mode"] = "auto", ["swing_mode"] = "off", ["swing_horizontal_mode"] = "off", ["occupied_heating_setpoint"] = 21, ["occupied_cooling_setpoint"] = 24 },
                LivingRoom, Drift, features: new JsonObject { ["mode"] = new JsonObject { ["values"] = new JsonArray("off", "heat", "cool", "auto", "dry", "fan_only") } }),
            Device("living-room-tv", "Living Room TV", "MediaPlayer",
                new JsonObject { ["media_state"] = "playing", ["volume"] = 35, ["muted"] = false, ["source"] = "Spotify", ["sound_mode"] = "Movie", ["media_title"] = "Random Access Memories", ["media_artist"] = "Daft Punk" },
                LivingRoom, features: new JsonObject { ["command"] = new JsonObject { ["enabled"] = true } }),
            Device("living-room-vacuum", "Robot Vacuum", "Vacuum",
                new JsonObject { ["activity"] = "docked", ["fan_speed"] = "standard", ["battery"] = 100 },
                LivingRoom, features: new JsonObject { ["command"] = new JsonObject { ["enabled"] = true } }),

            Device("kitchen-ceiling-spots", "Kitchen Ceiling Spots", "Switch",
                new JsonObject { ["state"] = "ON", ["backlight"] = "ON", ["power_on_behavior"] = "previous" }, Kitchen),
            Device("kitchen-coffee-outlet", "Coffee Machine Plug", "Outlet",
                new JsonObject { ["state"] = "ON", ["power"] = 3.4, ["voltage"] = 230, ["current"] = 0.015, ["energy"] = 4.2 }, Kitchen, Drift),
            Device("kitchen-leak-sensor", "Under-Sink Leak Sensor", "Sensor",
                new JsonObject { ["leak"] = false, ["battery"] = 88, ["battery_low"] = false }, Kitchen),
            Device("kitchen-smoke-co-alarm", "Kitchen Smoke & CO Alarm", "SmokeCoDetector",
                new JsonObject { ["smoke"] = false, ["carbon_monoxide"] = false, ["co_ppm"] = 2, ["test_mode"] = false, ["battery"] = 84, ["battery_low"] = false }, Kitchen),
            Device("kitchen-gas-detector", "Kitchen Gas Leak Detector", "GasDetector",
                new JsonObject { ["gas"] = false, ["gas_concentration"] = 0, ["test_mode"] = false, ["sensitivity"] = "high", ["alarm_state"] = "normal", ["muted"] = false, ["fault"] = false, ["end_of_life"] = false, ["battery"] = 100 }, Kitchen),
            Device("kitchen-multi-sensor", "Kitchen Multi-Sensor", "Sensor",
                new JsonObject { ["temperature"] = 24.8, ["humidity"] = 52, ["gas"] = false }, Kitchen, Drift),

            Device("bedroom-bedside-lamp", "Bedside Lamp", "Light",
                new JsonObject { ["on"] = false, ["brightness"] = 30, ["color_temp"] = 300 }, Bedroom),
            Device("bedroom-trv", "Bedroom Radiator Valve", "Climate",
                new JsonObject
                {
                    ["local_temperature"] = 20.5,
                    ["target_temperature"] = 21,
                    ["mode"] = "heat",
                    ["running_state"] = "heat",
                    ["preset"] = "comfort",
                    ["position"] = 64,
                    ["battery_low"] = false,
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
                Bedroom, Drift, features: new JsonObject { ["mode"] = new JsonObject { ["values"] = new JsonArray("off", "heat", "auto") } }),
            Device("bedroom-curtains", "Bedroom Curtains", "Cover",
                new JsonObject { ["position"] = 100, ["state"] = "OPEN", ["moving"] = false, ["device_class"] = "curtain" }, Bedroom),
            Device("bedroom-climate-sensor", "Bedroom Climate Sensor", "Sensor",
                new JsonObject { ["temperature"] = 20.5, ["humidity"] = 50, ["pressure"] = 1013.2, ["battery"] = 93, ["battery_low"] = false, ["link_quality"] = 142 }, Bedroom, Drift),
            Device("bedroom-presence-radar", "Bedroom Presence Radar", "Sensor",
                new JsonObject { ["presence"] = true, ["occupancy"] = true, ["illuminance"] = 3 }, Bedroom),
            Device("bedroom-ceiling-fan", "Bedroom Ceiling Fan", "Fan",
                new JsonObject { ["on"] = true, ["fan_mode"] = "low", ["percentage"] = 25, ["direction"] = "forward" }, Bedroom),
            Device("bedroom-humidifier", "Bedroom Humidifier", "Humidifier",
                new JsonObject { ["on"] = true, ["current_humidity"] = 38, ["target_humidity"] = 45, ["mode"] = "auto", ["device_class"] = "humidifier" },
                Bedroom, features: new JsonObject { ["mode"] = new JsonObject { ["values"] = new JsonArray("auto", "sleep", "baby", "turbo") } }),

            Device("bathroom-climate-sensor", "Bathroom Climate Sensor", "Sensor",
                new JsonObject { ["temperature"] = 22.5, ["humidity"] = 68, ["battery"] = 80, ["battery_low"] = false }, Bathroom, Drift),
            Device("bathroom-leak-sensor", "Bathroom Leak Sensor", "Sensor",
                new JsonObject { ["leak"] = false, ["battery"] = 90, ["battery_low"] = false }, Bathroom),
            Device("bathroom-towel-rail", "Towel Rail", "Switch",
                new JsonObject { ["state"] = "OFF" }, Bathroom),
            Device("bathroom-water-heater", "Bathroom Water Heater", "WaterHeater",
                new JsonObject { ["state"] = "ON", ["current_temperature"] = 52.5, ["target_temperature"] = 55, ["mode"] = "eco", ["away_mode"] = "OFF" }, Bathroom),
            Device("bathroom-dehumidifier", "Bathroom Dehumidifier", "Humidifier",
                new JsonObject { ["on"] = false, ["current_humidity"] = 68, ["target_humidity"] = 60, ["device_class"] = "dehumidifier" }, Bathroom),

            Device("hallway-smoke-detector", "Hallway Smoke Detector", "SmokeDetector",
                new JsonObject { ["smoke"] = false, ["test_mode"] = false, ["battery"] = 96, ["battery_low"] = false, ["end_of_life"] = false, ["fault"] = false, ["muted"] = false, ["sensitivity"] = "standard", ["alarm_state"] = "normal" }, Hallway),
            Device("front-door-lock", "Front Door Lock", "Lock",
                new JsonObject { ["lock_state"] = "LOCKED", ["battery"] = 91, ["battery_low"] = false, ["door_state"] = "closed", ["changed_by"] = "Keypad · Anna" }, Hallway),
            Device("front-door-contact", "Front Door Contact", "Sensor",
                new JsonObject { ["contact_open"] = false, ["vibration"] = false, ["tamper"] = false, ["battery"] = 100, ["battery_low"] = false }, Hallway),
            Device("hallway-scene-controller", "Hallway 4-Button Remote", "SceneController",
                new JsonObject(), Hallway, features: new JsonObject { ["actions"] = new JsonObject { ["values"] = new JsonArray("1_single", "1_double", "1_hold", "2_single", "2_double", "2_hold", "3_single", "3_double", "3_hold", "4_single", "4_double", "4_hold") } }),
            Device("hallway-alarm-panel", "Hallway Alarm Panel", "AlarmControlPanel",
                new JsonObject { ["alarm_state"] = "disarmed", ["battery_low"] = false }, Hallway),

            Device("office-wall-switch", "Office Wall Switch", "Switch",
                new JsonObject { ["state"] = "ON", ["state_l2"] = "OFF" }, Office, features: new JsonObject { ["channels"] = new JsonObject { ["labels"] = new JsonArray("Desk", "Shelf") } }),
            Device("office-air-quality", "Office Air Quality Station", "Sensor",
                new JsonObject { ["co2"] = 642, ["voc"] = 118, ["pm1"] = 4.2, ["pm25"] = 7.8, ["pm10"] = 11.5, ["formaldehyde"] = 8.1, ["aqi"] = 23, ["noise"] = 34.5, ["temperature"] = 23.1, ["humidity"] = 38 }, Office, Drift),
            Device("office-slat-blind", "Office Slat Blind", "Cover",
                new JsonObject { ["position"] = 100, ["state"] = "OPEN", ["moving"] = false, ["tilt_angle"] = 45, ["device_class"] = "shade" }, Office),
            Device("office-desk-fan", "Office Desk Fan", "Fan",
                new JsonObject { ["on"] = false, ["fan_mode"] = "medium", ["oscillating"] = true, ["preset_mode"] = "normal", ["battery_low"] = false },
                Office, features: new JsonObject { ["preset_mode"] = new JsonObject { ["values"] = new JsonArray("normal", "breeze", "sleep") } }),
            Device("office-speaker", "Office Speaker", "MediaPlayer",
                new JsonObject { ["media_state"] = "idle", ["volume"] = 20, ["muted"] = false },
                Office, features: new JsonObject { ["command"] = new JsonObject { ["enabled"] = true } }),

            Device("garage-door", "Garage Door", "Cover",
                new JsonObject { ["position"] = 0, ["state"] = "STOP", ["moving"] = false, ["device_class"] = "garage" }, Garage),

            Device("garden-outdoor-light", "Garden Outdoor Light", "Light",
                new JsonObject { ["on"] = false }, Garden),
            Device("garden-soil-probe", "Greenhouse Soil Probe", "Sensor",
                new JsonObject { ["soil_moisture"] = 31, ["temperature"] = 18.4, ["battery"] = 64, ["battery_low"] = false }, Garden, Drift),
            Device("garden-weather-station", "Garden Weather Station", "Sensor",
                new JsonObject { ["temperature"] = 16.2, ["humidity"] = 62, ["pressure"] = 1009.8, ["illuminance"] = 54000, ["uv_index"] = 5.2 }, Garden, Drift),
            Device("garden-irrigation-valve", "Irrigation Valve", "Valve",
                new JsonObject { ["open"] = false, ["valve_state"] = "stopped" }, Garden),
            Device("garden-siren", "Garden Alarm Siren", "Siren",
                new JsonObject { ["on"] = false, ["tone"] = "burglar", ["volume"] = 80, ["duration"] = 180, ["strobe"] = true }, Garden),

            Device("utility-energy-meter", "Mains Energy Meter", "Sensor",
                new JsonObject { ["power"] = 1432, ["energy"] = 284.5, ["voltage"] = 233.1, ["current"] = 6.2 }, Utility, DriftMains),
            Device("utility-water-main-valve", "Water Main Valve", "Valve",
                new JsonObject { ["open"] = true, ["valve_state"] = "stopped", ["position"] = 100, ["battery_low"] = false }, Utility),
        ];
    }
}
