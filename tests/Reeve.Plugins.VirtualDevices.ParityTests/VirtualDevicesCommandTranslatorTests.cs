using AwesomeAssertions;
using Reeve.Contracts.Devices.Canonical;
using Reeve.Plugins.VirtualDevices;
using Xunit;

namespace Reeve.Plugins.VirtualDevices.ParityTests.VirtualDevicesCommandParity;

public sealed class VirtualDevicesCommandTranslatorTests
{
    [Fact]
    public void Light_isOn_true_writes_on_bool_true()
    {
        var command = DeviceCommand.Single(DeviceType.Light, DeviceCommandValue.Toggle("light.isOn", true));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("on").WhoseValue.Should().Be(true,
            "light on/off is the vendor `on` JSON bool — the seed format the parser reads back");
        wire["on"].Should().BeOfType<bool>("the seed stores `on` as a JSON bool, not the \"ON\" string");
    }

    [Fact]
    public void Light_isOn_false_writes_on_bool_false()
    {
        var command = DeviceCommand.Single(DeviceType.Light, DeviceCommandValue.Toggle("light.isOn", false));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("on").WhoseValue.Should().Be(false);
    }

    [Fact]
    public void Light_brightness_50_percent_writes_brightness_50_on_adapter_0_to_100_scale()
    {
        var command = DeviceCommand.Single(DeviceType.Light, DeviceCommandValue.Number("light.brightness", 50.0));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("brightness").WhoseValue.Should().Be(50,
            "brightness is on the adapter's 0–100 percent scale (max 100), so 50 % → 50, not 127");
    }

    [Fact]
    public void Light_brightness_100_percent_writes_brightness_100()
    {
        var command = DeviceCommand.Single(DeviceType.Light, DeviceCommandValue.Number("light.brightness", 100.0));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("brightness").WhoseValue.Should().Be(100);
    }

    [Fact]
    public void Light_colorTemperature_4000_kelvin_writes_color_temp_250_mireds()
    {
        var command = DeviceCommand.Single(DeviceType.Light, DeviceCommandValue.Number("light.colorTemperature", 4000.0));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("color_temp").WhoseValue.Should().Be(250,
            "4000 K → 250 mired (1e6/4000), the inverse of the parser's mireds→kelvin");
    }

    [Fact]
    public void Light_color_writes_color_r_g_b_int_channels()
    {
        var command = DeviceCommand.Single(
            DeviceType.Light,
            DeviceCommandValue.Color("light.color", new ColorValue(10, 200, 255)));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("color_r").WhoseValue.Should().Be(10);
        wire.Should().ContainKey("color_g").WhoseValue.Should().Be(200);
        wire.Should().ContainKey("color_b").WhoseValue.Should().Be(255);
    }

    [Fact]
    public void Light_effect_writes_effect_vendor_key_with_raw_name_passthrough()
    {
        var command = DeviceCommand.Single(DeviceType.Light, DeviceCommandValue.OpenEnum("light.effect", "colorloop"));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("effect").WhoseValue.Should().Be("colorloop",
            "the canonical effect name is written verbatim to the adapter's `effect` state key");
    }

    [Fact]
    public void Light_multi_capability_command_writes_all_mapped_vendor_keys()
    {
        var command = new DeviceCommand(DeviceType.Light, new[]
        {
            DeviceCommandValue.Toggle("light.isOn", true),
            DeviceCommandValue.Number("light.brightness", 50.0),
            DeviceCommandValue.Number("light.colorTemperature", 4000.0),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["on"] = true,
            ["brightness"] = 50,
            ["color_temp"] = 250,
        }, "a multi-capability light command produces exactly the mapped vendor state patch");
    }

    [Fact]
    public void Switch_channel0_isOn_true_writes_state_ON_string()
    {
        var command = DeviceCommand.Single(
            DeviceType.Switch,
            DeviceCommandValue.Toggle("switch.channels[0].isOn", true));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("state").WhoseValue.Should().Be("ON",
            "switch on/off is the vendor `state` field as the \"ON\"/\"OFF\" string the seed uses");
    }

    [Fact]
    public void Switch_channel0_isOn_false_writes_state_OFF_string()
    {
        var command = DeviceCommand.Single(
            DeviceType.Switch,
            DeviceCommandValue.Toggle("switch.channels[0].isOn", false));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("state").WhoseValue.Should().Be("OFF");
    }

    [Fact]
    public void Outlet_channel0_isOn_true_writes_state_ON_string()
    {
        var command = DeviceCommand.Single(
            DeviceType.Outlet,
            DeviceCommandValue.Toggle("outlet.channels[0].isOn", true));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("state").WhoseValue.Should().Be("ON",
            "an outlet shares the switch's single-channel `state` wire form");
    }

    [Fact]
    public void Lock_lockState_locked_writes_lock_state_LOCKED_uppercase()
    {
        var command = DeviceCommand.Single(
            DeviceType.Lock,
            DeviceCommandValue.Enum("lock.lockState", LockStateTokens.Locked));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("lock_state").WhoseValue.Should().Be("LOCKED",
            "canonical `locked` → the adapter's UPPERCASE `LOCKED` vendor token");
    }

    [Fact]
    public void Lock_lockState_unlocked_writes_lock_state_UNLOCKED_uppercase()
    {
        var command = DeviceCommand.Single(
            DeviceType.Lock,
            DeviceCommandValue.Enum("lock.lockState", LockStateTokens.Unlocked));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("lock_state").WhoseValue.Should().Be("UNLOCKED");
    }

    [Fact]
    public void Lock_lockState_unknown_throws_FormatException_no_fabricated_wire()
    {
        var command = DeviceCommand.Single(
            DeviceType.Lock,
            DeviceCommandValue.Enum("lock.lockState", LockStateTokens.Unknown));

        var act = () => VirtualDevicesCommandTranslator.Translate(command);

        act.Should().Throw<FormatException>(
            "an unmapped canonical token must surface, not silently produce a fabricated wire value");
    }

    [Fact]
    public void Cover_state_open_writes_state_OPEN_uppercase()
    {
        var command = DeviceCommand.Single(
            DeviceType.Cover,
            DeviceCommandValue.Enum("cover.state", CoverStateTokens.Open));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("state").WhoseValue.Should().Be("OPEN",
            "canonical `open` → the adapter's UPPERCASE `OPEN` (the parser lowercases on the way back)");
    }

    [Theory]
    [InlineData(CoverStateTokens.Open, "OPEN")]
    [InlineData(CoverStateTokens.Close, "CLOSE")]
    [InlineData(CoverStateTokens.Stop, "STOP")]
    public void Cover_state_maps_each_canonical_token_to_uppercase_vendor(string canonical, string expectedWire)
    {
        var command = DeviceCommand.Single(DeviceType.Cover, DeviceCommandValue.Enum("cover.state", canonical));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("state").WhoseValue.Should().Be(expectedWire);
    }

    [Fact]
    public void Cover_position_25_percent_writes_position_25()
    {
        var command = DeviceCommand.Single(DeviceType.Cover, DeviceCommandValue.Number("cover.position", 25.0));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("position").WhoseValue.Should().Be(25,
            "cover position is the same percent scale on both sides (clamped 0–100)");
    }

    [Fact]
    public void Climate_mode_system_off_writes_mode_off()
    {
        var command = DeviceCommand.Single(
            DeviceType.Climate,
            DeviceCommandValue.Enum("climate.mode", ClimateModeTokens.SystemOff));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("mode").WhoseValue.Should().Be("off",
            "canonical `system_off` → the adapter's `off` — the inverse of the parser's off→system_off");
    }

    [Theory]
    [InlineData(ClimateModeTokens.SystemOff, "off")]
    [InlineData(ClimateModeTokens.Heat, "heat")]
    [InlineData(ClimateModeTokens.Cool, "cool")]
    [InlineData(ClimateModeTokens.Auto, "auto")]
    public void Climate_mode_maps_each_supported_token(string canonical, string expectedWire)
    {
        var command = DeviceCommand.Single(DeviceType.Climate, DeviceCommandValue.Enum("climate.mode", canonical));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("mode").WhoseValue.Should().Be(expectedWire);
    }

    [Fact]
    public void Climate_targetTemperature_writes_target_temperature_celsius_identity()
    {
        var command = DeviceCommand.Single(
            DeviceType.Climate,
            DeviceCommandValue.Number("climate.targetTemperature", 21.5));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("target_temperature").WhoseValue.Should().Be(21.5,
            "target temperature is °C on both sides — identity");
    }

    [Fact]
    public void Climate_preset_eco_writes_preset_eco_identity()
    {
        var command = DeviceCommand.Single(
            DeviceType.Climate,
            DeviceCommandValue.Enum("climate.preset", ClimatePresetTokens.Eco));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("preset").WhoseValue.Should().Be("eco");
    }

    [Fact]
    public void Climate_heatingSetpoint_writes_occupied_heating_setpoint_celsius_identity()
    {
        var command = DeviceCommand.Single(
            DeviceType.Climate,
            DeviceCommandValue.Number("climate.heatingSetpoint", 20.5));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("occupied_heating_setpoint").WhoseValue.Should().Be(20.5,
            "the heating setpoint is °C on both sides — identity, keyed under occupied_heating_setpoint");
    }

    [Fact]
    public void Climate_coolingSetpoint_writes_occupied_cooling_setpoint_celsius_identity()
    {
        var command = DeviceCommand.Single(
            DeviceType.Climate,
            DeviceCommandValue.Number("climate.coolingSetpoint", 24.0));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("occupied_cooling_setpoint").WhoseValue.Should().Be(24.0,
            "the cooling setpoint is °C on both sides — identity, keyed under occupied_cooling_setpoint");
    }

    [Fact]
    public void Climate_dual_setpoints_command_writes_both_setpoint_keys_distinct_from_target()
    {
        var command = new DeviceCommand(DeviceType.Climate, new[]
        {
            DeviceCommandValue.Number("climate.heatingSetpoint", 19.0),
            DeviceCommandValue.Number("climate.coolingSetpoint", 25.0),
            DeviceCommandValue.Number("climate.targetTemperature", 22.0),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["occupied_heating_setpoint"] = 19.0,
            ["occupied_cooling_setpoint"] = 25.0,
            ["target_temperature"] = 22.0,
        }, "the two setpoints and the target each map to their own distinct vendor key");
    }

    [Fact]
    public void Fan_isOn_true_writes_on_bool_true()
    {
        var command = DeviceCommand.Single(DeviceType.Fan, DeviceCommandValue.Toggle("fan.isOn", true));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("on").WhoseValue.Should().Be(true,
            "a fan's on/off is the vendor `on` JSON bool, mirroring the seed");
    }

    [Theory]
    [InlineData(FanModeTokens.Low, "low")]
    [InlineData(FanModeTokens.Medium, "medium")]
    [InlineData(FanModeTokens.High, "high")]
    [InlineData(FanModeTokens.Auto, "auto")]
    public void Fan_fanMode_maps_each_adapter_mode_identity(string canonical, string expectedWire)
    {
        var command = DeviceCommand.Single(DeviceType.Fan, DeviceCommandValue.Enum("fan.fanMode", canonical));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("fan_mode").WhoseValue.Should().Be(expectedWire,
            "the adapter's fan modes are identity (the parser reads them verbatim)");
    }

    [Fact]
    public void Fan_fanMode_stopped_throws_FormatException_adapter_has_no_stopped_command()
    {
        var command = DeviceCommand.Single(DeviceType.Fan, DeviceCommandValue.Enum("fan.fanMode", FanModeTokens.Stopped));

        var act = () => VirtualDevicesCommandTranslator.Translate(command);

        act.Should().Throw<FormatException>(
            "`stopped` has no adapter command form, so the wire map must throw rather than fabricate one");
    }

    [Fact]
    public void Fan_combined_isOn_and_mode_writes_both_vendor_keys()
    {
        var command = new DeviceCommand(DeviceType.Fan, new[]
        {
            DeviceCommandValue.Toggle("fan.isOn", true),
            DeviceCommandValue.Enum("fan.fanMode", FanModeTokens.High),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["on"] = true,
            ["fan_mode"] = "high",
        });
    }

    [Fact]
    public void Fan_percent_50_writes_percentage_50_same_scale()
    {
        var command = DeviceCommand.Single(DeviceType.Fan, DeviceCommandValue.Number("fan.percent", 50.0));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("percentage").WhoseValue.Should().Be(50,
            "fan percent is the same 0–100 scale on both sides, emitted as an int under `percentage`");
    }

    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(33.4, 33)]
    [InlineData(100.0, 100)]
    public void Fan_percent_rounds_and_clamps_to_int_0_to_100(double percent, int expectedWire)
    {
        var command = DeviceCommand.Single(DeviceType.Fan, DeviceCommandValue.Number("fan.percent", percent));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("percentage").WhoseValue.Should().Be(expectedWire,
            "percent is rounded to a step-1 int and clamped to the 0–100 percent contract");
    }

    [Fact]
    public void Fan_combined_isOn_and_percent_writes_both_vendor_keys()
    {
        var command = new DeviceCommand(DeviceType.Fan, new[]
        {
            DeviceCommandValue.Toggle("fan.isOn", true),
            DeviceCommandValue.Number("fan.percent", 75.0),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["on"] = true,
            ["percentage"] = 75,
        }, "a fan on/off + speed command writes the `on` bool and the `percentage` int together");
    }

    [Theory]
    [InlineData("play", "play")]
    [InlineData("pause", "pause")]
    [InlineData("stop", "stop")]
    [InlineData("next", "next")]
    [InlineData("previous", "previous")]
    public void MediaPlayer_command_writes_the_transport_verb_to_the_command_key(string canonicalToken, string expectedWire)
    {
        var command = DeviceCommand.Single(DeviceType.MediaPlayer, DeviceCommandValue.Enum("mediaplayer.command", canonicalToken));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("command").WhoseValue.Should().Be(expectedWire,
            $"mediaplayer.command={canonicalToken} → vendor command \"{expectedWire}\"");
    }

    [Fact]
    public void MediaPlayer_volume_writes_the_percent_int_to_the_volume_key()
    {
        var command = DeviceCommand.Single(DeviceType.MediaPlayer, DeviceCommandValue.Number("mediaplayer.volume", 40.0));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("volume").WhoseValue.Should().Be(40, "volume is a 0–100 percent int (same scale on both sides)");
    }

    [Fact]
    public void MediaPlayer_isMuted_writes_the_muted_bool()
    {
        var command = DeviceCommand.Single(DeviceType.MediaPlayer, DeviceCommandValue.Toggle("mediaplayer.isMuted", true));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("muted").WhoseValue.Should().Be(true, "isMuted → vendor `muted` JSON bool (parser reads bool/ON/number)");
    }

    [Fact]
    public void MediaPlayer_source_writes_the_openEnum_string_verbatim()
    {
        var command = DeviceCommand.Single(DeviceType.MediaPlayer, DeviceCommandValue.OpenEnum("mediaplayer.source", "Bluetooth"));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("source").WhoseValue.Should().Be("Bluetooth", "source OpenEnum string is verbatim, no translation");
    }

    [Fact]
    public void MediaPlayer_soundMode_writes_the_openEnum_string_verbatim()
    {
        var command = DeviceCommand.Single(DeviceType.MediaPlayer, DeviceCommandValue.OpenEnum("mediaplayer.soundMode", "Surround"));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("sound_mode").WhoseValue.Should().Be("Surround");
    }

    [Fact]
    public void MediaPlayer_combined_volume_and_mute_command_writes_both_keys()
    {
        var command = new DeviceCommand(DeviceType.MediaPlayer, new[]
        {
            DeviceCommandValue.Number("mediaplayer.volume", 60.0),
            DeviceCommandValue.Toggle("mediaplayer.isMuted", false),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["volume"] = 60,
            ["muted"] = false,
        }, "a volume + mute command writes both vendor keys together");
    }

    [Fact]
    public void Switch_multi_gang_command_writes_state_and_state_l2_per_channel_index()
    {
        var command = new DeviceCommand(DeviceType.Switch, new[]
        {
            DeviceCommandValue.Toggle("switch.channels[0].isOn", true),
            DeviceCommandValue.Toggle("switch.channels[1].isOn", false),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["state"] = "ON",
            ["state_l2"] = "OFF",
        }, "each channel index drives its own vendor state key");
    }

    [Fact]
    public void Switch_powerOnBehavior_token_writes_off_on_previous_wire()
    {
        var command = DeviceCommand.Single(DeviceType.Switch, DeviceCommandValue.Enum("switch.powerOnBehavior", "stay_off"));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("power_on_behavior").WhoseValue.Should().Be("off",
            "canonical stay_off maps to the adapter's 'off' wire token");
    }

    [Fact]
    public void Cover_tilt_percent_and_angle_write_their_vendor_keys()
    {
        var command = new DeviceCommand(DeviceType.Cover, new[]
        {
            DeviceCommandValue.Number("cover.tiltPercent", 30.0),
            DeviceCommandValue.Number("cover.tiltAngle", 45.0),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("tilt").WhoseValue.Should().Be(30);
        wire.Should().ContainKey("tilt_angle").WhoseValue.Should().Be(45);
    }

    [Fact]
    public void Climate_TRV_command_writes_childLock_awayMode_and_preset_temperatures()
    {
        var command = new DeviceCommand(DeviceType.Climate, new[]
        {
            DeviceCommandValue.Enum("climate.childLock", "locked"),
            DeviceCommandValue.Enum("climate.awayMode", "enabled"),
            DeviceCommandValue.Number("climate.ecoTemperature", 17.0),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("child_lock").WhoseValue.Should().Be("LOCK", "locked → the adapter's LOCK wire token");
        wire.Should().ContainKey("away_mode").WhoseValue.Should().Be("ON", "enabled → the adapter's ON wire token");
        wire.Should().ContainKey("eco_temperature").WhoseValue.Should().Be(17.0);
    }

    [Fact]
    public void Climate_AC_command_writes_humidity_fan_and_swing()
    {
        var command = new DeviceCommand(DeviceType.Climate, new[]
        {
            DeviceCommandValue.Number("climate.targetHumidity", 50.0),
            DeviceCommandValue.Enum("climate.fanMode", "auto"),
            DeviceCommandValue.Enum("climate.swingMode", "on"),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("target_humidity").WhoseValue.Should().Be(50);
        wire.Should().ContainKey("fan_mode").WhoseValue.Should().Be("auto");
        wire.Should().ContainKey("swing_mode").WhoseValue.Should().Be("on");
    }

    [Fact]
    public void Fan_direction_and_presetMode_write_their_vendor_keys()
    {
        var command = new DeviceCommand(DeviceType.Fan, new[]
        {
            DeviceCommandValue.Enum("fan.direction", "reverse"),
            DeviceCommandValue.OpenEnum("fan.presetMode", "breeze"),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("direction").WhoseValue.Should().Be("reverse");
        wire.Should().ContainKey("preset_mode").WhoseValue.Should().Be("breeze", "presetMode is OpenEnum — verbatim");
    }

    [Fact]
    public void Valve_isOpen_and_position_write_open_bool_and_position_percent()
    {
        var command = new DeviceCommand(DeviceType.Valve, new[]
        {
            DeviceCommandValue.Toggle("valve.isOpen", true),
            DeviceCommandValue.Number("valve.position", 80.0),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("open").WhoseValue.Should().Be(true, "valve.isOpen is a JSON bool on the wire");
        wire.Should().ContainKey("position").WhoseValue.Should().Be(80);
    }

    [Fact]
    public void Siren_command_writes_on_tone_volume_duration_strobe()
    {
        var command = new DeviceCommand(DeviceType.Siren, new[]
        {
            DeviceCommandValue.Toggle("siren.isOn", true),
            DeviceCommandValue.OpenEnum("siren.tone", "fire"),
            DeviceCommandValue.Number("siren.volume", 90.0),
            DeviceCommandValue.Number("siren.duration", 60.0),
            DeviceCommandValue.Toggle("siren.strobe", true),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["on"] = true, ["tone"] = "fire", ["volume"] = 90, ["duration"] = 60, ["strobe"] = true,
        });
    }

    [Fact]
    public void Humidifier_command_writes_on_targetHumidity_and_mode_openEnum()
    {
        var command = new DeviceCommand(DeviceType.Humidifier, new[]
        {
            DeviceCommandValue.Toggle("humidifier.isOn", true),
            DeviceCommandValue.Number("humidifier.targetHumidity", 45.0),
            DeviceCommandValue.OpenEnum("humidifier.mode", "sleep"),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["on"] = true, ["target_humidity"] = 45, ["mode"] = "sleep",
        });
    }

    [Fact]
    public void Vacuum_command_verb_and_fanSpeed_write_command_and_fan_speed_keys()
    {
        var command = new DeviceCommand(DeviceType.Vacuum, new[]
        {
            DeviceCommandValue.Enum("vacuum.command", VacuumCommandTokens.ReturnToBase),
            DeviceCommandValue.OpenEnum("vacuum.fanSpeed", "turbo"),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("command").WhoseValue.Should().Be("returnToBase", "the adapter's wire verb is camelCase and is ours to define");
        wire.Should().ContainKey("fan_speed").WhoseValue.Should().Be("turbo");
    }

    [Fact]
    public void GasDetector_command_writes_testMode_muted_and_sensitivity()
    {
        var command = new DeviceCommand(DeviceType.GasDetector, new[]
        {
            DeviceCommandValue.Toggle("gasdetector.testMode", true),
            DeviceCommandValue.Enum("gasdetector.sensitivity", "high"),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("test_mode").WhoseValue.Should().Be(true);
        wire.Should().ContainKey("sensitivity").WhoseValue.Should().Be("high");
    }

    [Fact]
    public void AlarmControlPanel_arm_target_token_writes_alarm_state_wire()
    {
        var command = DeviceCommand.Single(DeviceType.AlarmControlPanel, DeviceCommandValue.Enum("alarmcontrolpanel.state", "armed_away"));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().ContainKey("alarm_state").WhoseValue.Should().Be("armed_away");
    }

    [Fact]
    public void AlarmControlPanel_transitional_token_is_a_contract_error_no_fabricated_wire()
    {
        var command = DeviceCommand.Single(DeviceType.AlarmControlPanel, DeviceCommandValue.Enum("alarmcontrolpanel.state", "triggered"));

        var act = () => VirtualDevicesCommandTranslator.Translate(command);

        act.Should().Throw<FormatException>("'triggered' is a reported-only token with no command wire form");
    }

    [Fact]
    public void Sensor_command_produces_empty_patch_no_controllable_capabilities()
    {
        var command = DeviceCommand.Single(DeviceType.Sensor, DeviceCommandValue.Number("sensor.temperature", 21.0));

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().BeEmpty("a sensor has no commandable vendor key, so the wire patch is empty");
    }

    [Fact]
    public void Climate_command_with_every_capability_writes_every_vendor_key()
    {
        var command = new DeviceCommand(DeviceType.Climate, new[]
        {
            DeviceCommandValue.Enum("climate.mode", ClimateModeTokens.Heat),
            DeviceCommandValue.Number("climate.targetTemperature", 21.5),
            DeviceCommandValue.Number("climate.heatingSetpoint", 20.0),
            DeviceCommandValue.Number("climate.coolingSetpoint", 24.0),
            DeviceCommandValue.Enum("climate.preset", ClimatePresetTokens.Eco),
            DeviceCommandValue.Number("climate.targetHumidity", 55.4),
            DeviceCommandValue.Enum("climate.fanMode", ClimateFanModeTokens.Turbo),
            DeviceCommandValue.Enum("climate.swingMode", ClimateSwingModeTokens.Top),
            DeviceCommandValue.Enum("climate.swingHorizontalMode", ClimateSwingModeTokens.Mid),
            DeviceCommandValue.Enum("climate.childLock", ChildLockTokens.Locked),
            DeviceCommandValue.Enum("climate.awayMode", EnabledDisabledTokens.Enabled),
            DeviceCommandValue.Enum("climate.autoLock", EnabledDisabledTokens.Disabled),
            DeviceCommandValue.Enum("climate.windowDetection", EnabledDisabledTokens.Enabled),
            DeviceCommandValue.Enum("climate.week", ScheduleWeekTokens.EveryDay),
            DeviceCommandValue.Number("climate.localTemperatureCalibration", -1.5),
            DeviceCommandValue.Number("climate.ecoTemperature", 17.0),
            DeviceCommandValue.Number("climate.comfortTemperature", 22.0),
            DeviceCommandValue.Number("climate.awayPresetTemperature", 12.0),
            DeviceCommandValue.Number("climate.boostTime", 300.0),
            DeviceCommandValue.Number("climate.awayPresetDays", 7.0),
            DeviceCommandValue.Text("climate.workdaysSchedule", "06:00/20 18:00/22"),
            DeviceCommandValue.Text("climate.holidaysSchedule", "08:00/21"),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["mode"] = "heat",
            ["target_temperature"] = 21.5,
            ["occupied_heating_setpoint"] = 20.0,
            ["occupied_cooling_setpoint"] = 24.0,
            ["preset"] = "eco",
            ["target_humidity"] = 55,
            ["fan_mode"] = "turbo",
            ["swing_mode"] = "top",
            ["swing_horizontal_mode"] = "mid",
            ["child_lock"] = "LOCK",
            ["away_mode"] = "ON",
            ["auto_lock"] = "OFF",
            ["window_detection"] = "ON",
            ["week"] = "every_day",
            ["local_temperature_calibration"] = -1.5,
            ["eco_temperature"] = 17.0,
            ["comfort_temperature"] = 22.0,
            ["away_preset_temperature"] = 12.0,
            ["boost_time"] = 300.0,
            ["away_preset_days"] = 7.0,
            ["workdays_schedule"] = "06:00/20 18:00/22",
            ["holidays_schedule"] = "08:00/21",
        });
    }

    [Theory]
    [InlineData(DeviceType.Switch, "switch")]
    [InlineData(DeviceType.Outlet, "outlet")]
    public void Channels_and_settings_command_writes_the_channel_states_and_the_setting_keys(DeviceType type, string prefix)
    {
        var command = new DeviceCommand(type, new[]
        {
            DeviceCommandValue.Toggle($"{prefix}.channels[0].isOn", true),
            DeviceCommandValue.Toggle($"{prefix}.channels[2].isOn", false),
            DeviceCommandValue.Toggle($"{prefix}.backlight", true),
            DeviceCommandValue.Enum($"{prefix}.powerOnBehavior", PowerOnBehaviorTokens.Previous),
            DeviceCommandValue.Enum($"{prefix}.childLock", ChildLockTokens.Unlocked),
            DeviceCommandValue.OpenEnum($"{prefix}.indicatorMode", "relay"),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["state"] = "ON",
            ["state_l3"] = "OFF",
            ["backlight"] = "ON",
            ["power_on_behavior"] = "previous",
            ["child_lock"] = "UNLOCK",
            ["indicator_mode"] = "relay",
        });
    }

    [Fact]
    public void A_channel_toggle_alone_writes_only_its_channel_state()
    {
        var command = new DeviceCommand(DeviceType.Switch, new[]
        {
            DeviceCommandValue.Toggle("switch.channels[1].isOn", true),
        });

        var wire = VirtualDevicesCommandTranslator.Translate(command);

        wire.Should().BeEquivalentTo(new Dictionary<string, object?> { ["state_l2"] = "ON" });
    }
}
