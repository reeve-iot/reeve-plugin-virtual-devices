using System.Text.Json;
using AwesomeAssertions;
using Reeve.Contracts.Devices.Canonical;
using Reeve.Contracts.Devices.Canonical.Generated;
using Reeve.PluginAbstractions;
using Reeve.Plugins.VirtualDevices;
using Xunit;

namespace Reeve.Plugins.VirtualDevices.ParityTests.VirtualDevicesDescriptorParity;

public sealed class VirtualDevicesDescriptorParityTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static CapabilityAvailabilityDescriptor? DescriptorFor(string deviceType, object state, object? features = null)
    {
        var dto = new VirtualDeviceDto(
            SourceId: $"virtual-{deviceType}",
            FriendlyName: $"{deviceType} Device",
            DeviceType: deviceType,
            Online: true,
            State: JsonSerializer.SerializeToElement(state, JsonOptions),
            Features: features is null ? null : JsonSerializer.SerializeToElement(features, JsonOptions),
            Room: null,
            Tags: [],
            Metadata: null,
            CreatedAtUtc: DateTimeOffset.UnixEpoch,
            UpdatedAtUtc: DateTimeOffset.UnixEpoch);

        var discovered = VirtualDeviceMapper.Map(dto);
        return DescriptorParityHelper.BuildCapabilityDescriptor(discovered);
    }

    private static readonly object ClimateState = new Dictionary<string, object?>
    {
        ["local_temperature"] = 21.5, ["target_temperature"] = 22.0, ["mode"] = "heat",
        ["running_state"] = "idle", ["preset"] = "comfort",
        ["occupied_heating_setpoint"] = 21.0, ["occupied_cooling_setpoint"] = 24.0,
    };

    private static readonly object LightState = new Dictionary<string, object?>
    {
        ["on"] = true, ["brightness"] = 80, ["color_temp"] = 250,
        ["color_r"] = 255, ["color_g"] = 214, ["color_b"] = 170, ["effect"] = "none",
    };

    private static readonly object CoverState = new Dictionary<string, object?>
    {
        ["position"] = 50, ["state"] = "STOP", ["moving"] = false,
    };

    private static readonly object LockState_ = new Dictionary<string, object?>
    {
        ["lock_state"] = "LOCKED", ["battery"] = 90,
    };

    private static readonly object FanState = new Dictionary<string, object?>
    {
        ["on"] = true, ["fan_mode"] = "medium", ["oscillating"] = false, ["percentage"] = 50,
    };

    private static readonly object SwitchState = new Dictionary<string, object?> { ["state"] = "ON" };

    private static readonly object MediaPlayerState = new Dictionary<string, object?>
    {
        ["media_state"] = "playing", ["volume"] = 35, ["muted"] = false,
        ["source"] = "Spotify", ["sound_mode"] = "Stereo",
        ["media_title"] = "Aerodynamic", ["media_artist"] = "Daft Punk",
    };

    private static readonly object MediaPlayerCommandFeatures = new Dictionary<string, object?>
    {
        ["command"] = new Dictionary<string, object?> { ["enabled"] = true },
    };

    private static CapabilityAvailability Cap(CapabilityAvailabilityDescriptor? descriptor, string key) =>
        descriptor!.Capabilities.Single(c => c.Key == key);

    [Fact]
    public void Climate_mode_narrows_to_canonical_tokens_with_off_normalised_to_system_off()
    {
        var descriptor = DescriptorFor("Climate", ClimateState);

        descriptor!.DeviceType.Should().Be(DeviceType.Climate);
        var mode = Cap(descriptor, "climate.mode");
        mode.Kind.Should().Be(CapabilityKind.Enum);
        mode.AllowedTokens.Should().Equal(
            new[] { "system_off", "heat", "cool", "auto" },
            "the adapter's vendor domain {{off,heat,cool,auto}} maps to canonical, off→system_off (catalog order)");
        mode.AllowedTokens.Should().NotBeEquivalentTo(
            CanonicalCapabilityCatalog.Climate.Single(d => d.Key == "climate.mode").AllowedTokens,
            "VirtualDevices climate must NOT over-declare the full catalog mode set (it has no dry/fan_only)");
        mode.AllowedTokens.Should().NotContain("off", "the vendor token must never leak — it normalises to system_off");
    }

    [Fact]
    public void Climate_runningState_and_preset_narrow_to_their_identity_canonical_tokens()
    {
        var descriptor = DescriptorFor("Climate", ClimateState);

        Cap(descriptor, "climate.runningState").AllowedTokens.Should().Equal(
            new[] { "idle", "heat", "cool" },
            "the adapter's running_state domain is already canonical (identity), narrowed to those three");
        Cap(descriptor, "climate.preset").AllowedTokens.Should().Equal(
            new[] { "comfort", "eco", "away", "boost", "manual" },
            "the adapter's preset domain {{manual,comfort,eco,away,boost}} narrows to the catalog set (catalog order)");
    }

    [Fact]
    public void Climate_temperature_ranges_are_canonical_celsius()
    {
        var descriptor = DescriptorFor("Climate", ClimateState);

        var target = Cap(descriptor, "climate.targetTemperature");
        target.Kind.Should().Be(CapabilityKind.Number);
        target.Unit.Should().Be("celsius", "the canonical unit comes from the catalog");
        target.Min.Should().Be(5d, "the adapter's target setpoint range 5–35 °C is canonical and within the catalog");
        target.Max.Should().Be(35d);
    }

    [Fact]
    public void Climate_advertises_dual_setpoints_as_controllable_celsius_numbers()
    {
        var descriptor = DescriptorFor("Climate", ClimateState);

        var heating = Cap(descriptor, "climate.heatingSetpoint");
        heating.Kind.Should().Be(CapabilityKind.Number);
        heating.Controllable.Should().BeTrue("the adapter's heating setpoint is settable — else the command validator rejects it");
        heating.Unit.Should().Be("celsius", "the canonical unit comes from the catalog");
        heating.Min.Should().Be(5d, "the adapter's 5–35 °C setpoint range is within the (unbounded) catalog range");
        heating.Max.Should().Be(35d);

        var cooling = Cap(descriptor, "climate.coolingSetpoint");
        cooling.Kind.Should().Be(CapabilityKind.Number);
        cooling.Controllable.Should().BeTrue("the adapter's cooling setpoint is settable — else the command validator rejects it");
        cooling.Unit.Should().Be("celsius");
        cooling.Min.Should().Be(5d);
        cooling.Max.Should().Be(35d);
    }


    [Fact]
    public void Light_emits_brightness_percent_and_colour_temp_kelvin_ranges()
    {
        var descriptor = DescriptorFor("Light", LightState);

        descriptor!.DeviceType.Should().Be(DeviceType.Light);

        var brightness = Cap(descriptor, "light.brightness");
        brightness.Kind.Should().Be(CapabilityKind.Number);
        brightness.Unit.Should().Be("percent", "the canonical unit comes from the catalog");
        brightness.Min.Should().Be(0d);
        brightness.Max.Should().Be(100d, "VirtualDevices brightness is already the canonical 0–100 percent scale");

        var colorTemp = Cap(descriptor, "light.colorTemperature");
        colorTemp.Unit.Should().Be("kelvin");
        colorTemp.Min.Should().Be(2000d, "max mireds (500) → min kelvin (2000) — the inverse mapping");
        colorTemp.Max.Should().Be(6536d, "min mireds (153) → max kelvin (1_000_000/153 ≈ 6536)");
    }

    [Fact]
    public void Light_carries_its_effect_list_verbatim()
    {
        var descriptor = DescriptorFor("Light", LightState);

        var effect = Cap(descriptor, "light.effect");
        effect.Kind.Should().Be(CapabilityKind.OpenEnum, "light.effect is an OpenEnum capability");
        effect.AllowedTokens.Should().Equal(
            new[] { "none", "blink", "breathe", "colorloop" },
            "the adapter's effect names are carried verbatim in AllowedTokens — driver-supplied option list");
    }

    [Fact]
    public void Cover_state_uppercase_vendor_domain_normalises_to_lowercase_canonical_tokens()
    {
        var descriptor = DescriptorFor("Cover", CoverState);

        descriptor!.DeviceType.Should().Be(DeviceType.Cover);
        var state = Cap(descriptor, "cover.state");
        state.AllowedTokens.Should().Equal(
            new[] { "open", "close", "stop" },
            "the adapter's {{OPEN,CLOSE,STOP}} maps to the lowercase canonical tokens (catalog order)");
        state.AllowedTokens.Should().NotContain("OPEN", "an UPPERCASE vendor token must never leak into the descriptor");
    }

    [Fact]
    public void Lock_state_uppercase_vendor_domain_narrows_to_lowercase_canonical_tokens()
    {
        var descriptor = DescriptorFor("Lock", LockState_);

        descriptor!.DeviceType.Should().Be(DeviceType.Lock);
        var lockState = Cap(descriptor, "lock.lockState");
        lockState.AllowedTokens.Should().Equal(
            new[] { "locked", "unlocked", "jammed" },
            "the adapter's {{LOCKED,UNLOCKED,JAMMED}} maps to canonical; it has no 'unknown' in its domain");
        lockState.AllowedTokens.Should().NotContain(
            "unknown", "the catalog has 'unknown' but the adapter does not advertise it — narrowed away");
    }

    [Fact]
    public void Fan_fanMode_narrows_to_advertised_canonical_speeds_dropping_stopped()
    {
        var descriptor = DescriptorFor("Fan", FanState);

        descriptor!.DeviceType.Should().Be(DeviceType.Fan);
        Cap(descriptor, "fan.isOn").Kind.Should().Be(CapabilityKind.Toggle);
        var fanMode = Cap(descriptor, "fan.fanMode");
        fanMode.AllowedTokens.Should().Equal(
            new[] { "low", "medium", "high", "auto" },
            "the adapter's four speeds are already canonical (identity); 'stopped' is in the catalog but not advertised");
        fanMode.AllowedTokens.Should().NotContain("stopped", "narrowed away — the adapter never reports a stopped fan mode");
    }

    [Fact]
    public void Fan_advertises_percent_as_controllable_percent_number()
    {
        var descriptor = DescriptorFor("Fan", FanState);

        var percent = Cap(descriptor, "fan.percent");
        percent.Kind.Should().Be(CapabilityKind.Number);
        percent.Controllable.Should().BeTrue("the adapter's continuous speed is settable — else the command validator rejects it");
        percent.Unit.Should().Be("percent", "the canonical unit comes from the catalog");
        percent.Min.Should().Be(0d);
        percent.Max.Should().Be(100d, "the adapter's 0–100 % speed range matches the catalog percent range");
    }


    [Fact]
    public void Switch_descriptor_carries_the_single_channel_label()
    {
        var descriptor = DescriptorFor("Switch", SwitchState);

        descriptor!.DeviceType.Should().Be(DeviceType.Switch);
        var channels = Cap(descriptor, "switch.channels");
        channels.Kind.Should().Be(CapabilityKind.Channel);
        channels.Channels.Should().Equal(new ChannelDeclaration(0, "state", "State", true));
        channels.Controllable.Should().BeTrue("the single channel is settable");
    }

    [Fact]
    public void MediaPlayer_state_and_command_are_closed_enums_with_canonical_tokens()
    {
        var descriptor = DescriptorFor("MediaPlayer", MediaPlayerState, MediaPlayerCommandFeatures);

        descriptor!.DeviceType.Should().Be(DeviceType.MediaPlayer);

        var state = Cap(descriptor, "mediaplayer.state");
        state.Kind.Should().Be(CapabilityKind.Enum);
        state.AllowedTokens.Should().Equal(
            new[] { "off", "idle", "playing", "paused", "buffering", "standby", "on" },
            "the adapter's playback domain is canonical (identity) and narrows to the full catalog set");

        var command = Cap(descriptor, "mediaplayer.command");
        command.Kind.Should().Be(CapabilityKind.Enum);
        command.Controllable.Should().BeTrue("the transport command must be settable — else the command validator rejects it");
        command.AllowedTokens.Should().Equal(
            new[] { "play", "pause", "stop", "next", "previous" },
            "the transport verbs are the closed canonical command set (Cover/Valve writable-command idiom)");
    }

    [Fact]
    public void MediaPlayer_source_and_soundMode_are_openEnums_carrying_the_driver_lists()
    {
        var descriptor = DescriptorFor("MediaPlayer", MediaPlayerState, MediaPlayerCommandFeatures);

        var source = Cap(descriptor, "mediaplayer.source");
        source.Kind.Should().Be(CapabilityKind.OpenEnum, "source is a driver-supplied free-string list, not a closed canonical set");
        source.AllowedTokens.Should().Equal(
            new[] { "Spotify", "Bluetooth", "AUX", "HDMI 1", "Radio" },
            "the adapter's input list rides verbatim in the OpenEnum AllowedTokens (no token vocabulary)");

        var soundMode = Cap(descriptor, "mediaplayer.soundMode");
        soundMode.Kind.Should().Be(CapabilityKind.OpenEnum);
        soundMode.AllowedTokens.Should().Equal(new[] { "Stereo", "Surround", "Music", "Movie", "Night" });
    }

    [Fact]
    public void MediaPlayer_volume_is_a_controllable_percent_number()
    {
        var descriptor = DescriptorFor("MediaPlayer", MediaPlayerState, MediaPlayerCommandFeatures);

        var volume = Cap(descriptor, "mediaplayer.volume");
        volume.Kind.Should().Be(CapabilityKind.Number);
        volume.Controllable.Should().BeTrue("volume is settable");
        volume.Unit.Should().Be("percent", "the canonical unit comes from the catalog");
        volume.Min.Should().Be(0d);
        volume.Max.Should().Be(100d);
    }

    [Fact]
    public void Light_on_off_only_advertises_only_isOn_no_phantom_brightness_or_colour()
    {
        var descriptor = DescriptorFor("Light", new Dictionary<string, object?> { ["on"] = false });

        descriptor!.Capabilities.Select(c => c.Key).Should().Equal(
            new[] { "light.isOn" },
            "an on/off-only light exposes exactly one capability — its state has no brightness/colour/effect keys");
    }

    [Fact]
    public void Light_dimmer_advertises_brightness_but_not_colour()
    {
        var descriptor = DescriptorFor("Light", new Dictionary<string, object?> { ["on"] = true, ["brightness"] = 40 });

        var keys = descriptor!.Capabilities.Select(c => c.Key).ToList();
        keys.Should().Contain("light.brightness");
        keys.Should().NotContain("light.color", "a dimmer's state has no color_r/g/b keys");
        keys.Should().NotContain("light.colorTemperature", "a dimmer's state has no color_temp key");
    }

    [Fact]
    public void Light_features_enabled_false_suppresses_a_present_state_key()
    {
        var descriptor = DescriptorFor(
            "Light",
            new Dictionary<string, object?> { ["on"] = true, ["brightness"] = 50 },
            new Dictionary<string, object?> { ["brightness"] = new Dictionary<string, object?> { ["enabled"] = false } });

        descriptor!.Capabilities.Select(c => c.Key).Should().NotContain(
            "light.brightness", "an explicit Features enabled:false suppresses the slot even though state carries brightness");
    }

    [Fact]
    public void Light_transition_is_advertised_only_via_features_opt_in_being_write_only()
    {
        var withoutOptIn = DescriptorFor("Light", new Dictionary<string, object?> { ["on"] = true });
        withoutOptIn!.Capabilities.Select(c => c.Key).Should().NotContain("light.transition");

        var withOptIn = DescriptorFor(
            "Light",
            new Dictionary<string, object?> { ["on"] = true },
            new Dictionary<string, object?> { ["transition"] = new Dictionary<string, object?> { ["enabled"] = true } });
        var transition = Cap(withOptIn, "light.transition");
        transition.Kind.Should().Be(CapabilityKind.Number);
        transition.Unit.Should().Be("second", "transition is a write-oriented delay in seconds (catalog unit)");
    }

    [Fact]
    public void Switch_multi_gang_advertises_one_channel_per_state_key_with_labels()
    {
        var descriptor = DescriptorFor(
            "Switch",
            new Dictionary<string, object?> { ["state"] = "ON", ["state_l2"] = "OFF" },
            new Dictionary<string, object?> { ["channels"] = new Dictionary<string, object?> { ["labels"] = new[] { "Desk", "Shelf" } } });

        var channels = Cap(descriptor, "switch.channels");
        channels.Kind.Should().Be(CapabilityKind.Channel);
        channels.Channels.Should().HaveCount(2, "configuration defines channel membership");
        channels.Channels.Should().BeEquivalentTo(new[]
        {
            new ChannelDeclaration(0, "state", "Desk", true),
            new ChannelDeclaration(1, "state_l2", "Shelf", true),
        });
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(4, 2)]
    public void Switch_channel_declarations_follow_configuration_not_state(int stateChannels, int configuredChannels)
    {
        var state = Enumerable.Range(0, stateChannels).ToDictionary(i => i == 0 ? "state" : $"state_l{i + 1}", _ => "ON");
        var labels = Enumerable.Range(0, configuredChannels).Select(i => $"Gang {i + 1}").ToArray();
        var dto = MakeSwitchDto(state, labels);

        var mapped = (DiscoveredSwitchDevice)VirtualDeviceMapper.Map(dto);
        mapped.Channels.Select(c => c.Index).Should().Equal(Enumerable.Range(0, configuredChannels));
        mapped.Channels.Select(c => c.StateKey).Should().Equal(Enumerable.Range(0, configuredChannels).Select(i => i == 0 ? "state" : $"state_l{i + 1}"));
        mapped.Channels.Select(c => c.SourceId).Should().Equal(Enumerable.Range(0, configuredChannels).Select(i => i == 0 ? "state" : $"state_l{i + 1}"));
    }

    private static VirtualDeviceDto MakeSwitchDto(object state, string[] labels) => new(
        "switch-test", "Switch", "switch", true, JsonSerializer.SerializeToElement(state),
        JsonSerializer.SerializeToElement(new { channels = new { labels } }), null, [], null,
        DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);

    [Fact]
    public void Switch_advertises_backlight_and_powerOnBehavior_when_present()
    {
        var descriptor = DescriptorFor("Switch", new Dictionary<string, object?>
        {
            ["state"] = "ON", ["backlight"] = "ON", ["power_on_behavior"] = "previous",
        });

        Cap(descriptor, "switch.backlight").Kind.Should().Be(CapabilityKind.Toggle);
        var powerOn = Cap(descriptor, "switch.powerOnBehavior");
        powerOn.Kind.Should().Be(CapabilityKind.Enum);
        powerOn.AllowedTokens.Should().Equal(
            new[] { "stay_off", "turn_on", "previous" },
            "the adapter's {{off,on,previous}} domain maps to canonical powerOnBehavior tokens");
    }

    [Fact]
    public void Sensor_advertises_exactly_its_present_measurement_keys()
    {
        var descriptor = DescriptorFor("Sensor", new Dictionary<string, object?>
        {
            ["temperature"] = 22.1, ["humidity"] = 41, ["co2"] = 640, ["voc"] = 120, ["pm25"] = 7.5,
        });

        var keys = descriptor!.Capabilities.Select(c => c.Key).ToList();
        keys.Should().BeEquivalentTo(new[]
        {
            "sensor.temperature", "sensor.humidity", "sensor.co2", "sensor.voc", "sensor.pm25",
        }, "a sensor advertises exactly the measurements its state carries — nothing more");
    }

    [Fact]
    public void Climate_TRV_narrows_mode_via_features_values_and_advertises_full_preset_surface()
    {
        var descriptor = DescriptorFor(
            "Climate",
            new Dictionary<string, object?>
            {
                ["local_temperature"] = 20.5, ["target_temperature"] = 21, ["mode"] = "heat",
                ["child_lock"] = "UNLOCK", ["away_mode"] = "OFF", ["workdays_schedule"] = "06:00/21",
            },
            new Dictionary<string, object?> { ["mode"] = new Dictionary<string, object?> { ["values"] = new[] { "off", "heat", "auto" } } });

        Cap(descriptor, "climate.mode").AllowedTokens.Should().Equal(
            new[] { "system_off", "heat", "auto" },
            "the TRV's Features-narrowed {{off,heat,auto}} domain maps to canonical (no cool)");
        Cap(descriptor, "climate.childLock").Kind.Should().Be(CapabilityKind.Enum);
        Cap(descriptor, "climate.workdaysSchedule").Kind.Should().Be(CapabilityKind.Text);
    }

    [Fact]
    public void Cover_garage_narrows_deviceClass_to_the_reported_single_token()
    {
        var descriptor = DescriptorFor("Cover", new Dictionary<string, object?>
        {
            ["position"] = 0, ["state"] = "STOP", ["device_class"] = "garage",
        });

        Cap(descriptor, "cover.deviceClass").AllowedTokens.Should().Equal(
            new[] { "garage" }, "the device reports exactly one class, so the descriptor advertises only it");
    }


    [Fact]
    public void Valve_advertises_isOpen_state_and_position()
    {
        var descriptor = DescriptorFor("Valve", new Dictionary<string, object?>
        {
            ["open"] = true, ["valve_state"] = "stopped", ["position"] = 100,
        });

        descriptor!.DeviceType.Should().Be(DeviceType.Valve);
        Cap(descriptor, "valve.isOpen").Kind.Should().Be(CapabilityKind.Toggle);
        Cap(descriptor, "valve.state").AllowedTokens.Should().Equal(new[] { "opening", "closing", "stopped" });
        Cap(descriptor, "valve.position").Unit.Should().Be("percent");
    }

    [Fact]
    public void Siren_advertises_isOn_tone_openEnum_volume_duration_strobe()
    {
        var descriptor = DescriptorFor("Siren", new Dictionary<string, object?>
        {
            ["on"] = false, ["tone"] = "burglar", ["volume"] = 80, ["duration"] = 180, ["strobe"] = true,
        });

        descriptor!.DeviceType.Should().Be(DeviceType.Siren);
        Cap(descriptor, "siren.tone").Kind.Should().Be(CapabilityKind.OpenEnum, "tone is a driver-supplied free list");
        Cap(descriptor, "siren.tone").AllowedTokens.Should().Contain("burglar");
        Cap(descriptor, "siren.volume").Unit.Should().Be("percent");
        Cap(descriptor, "siren.duration").Unit.Should().Be("second");
        Cap(descriptor, "siren.strobe").Kind.Should().Be(CapabilityKind.Toggle);
    }

    [Fact]
    public void GasDetector_advertises_full_safety_surface()
    {
        var descriptor = DescriptorFor("GasDetector", new Dictionary<string, object?>
        {
            ["gas"] = false, ["gas_concentration"] = 0, ["sensitivity"] = "high",
            ["alarm_state"] = "normal", ["test_mode"] = false,
        });

        descriptor!.DeviceType.Should().Be(DeviceType.GasDetector);
        Cap(descriptor, "gasdetector.gasDetected").Kind.Should().Be(CapabilityKind.Toggle);
        Cap(descriptor, "gasdetector.sensitivity").AllowedTokens.Should().Equal(new[] { "low", "standard", "high" });
        Cap(descriptor, "gasdetector.alarmState").AllowedTokens.Should().Equal(new[] { "normal", "warning", "critical" });
    }

    [Fact]
    public void Humidifier_advertises_mode_openEnum_and_deviceClass_narrowed()
    {
        var descriptor = DescriptorFor("Humidifier", new Dictionary<string, object?>
        {
            ["on"] = true, ["current_humidity"] = 38, ["target_humidity"] = 45,
            ["mode"] = "auto", ["device_class"] = "humidifier",
        });

        descriptor!.DeviceType.Should().Be(DeviceType.Humidifier);
        Cap(descriptor, "humidifier.mode").Kind.Should().Be(CapabilityKind.OpenEnum);
        Cap(descriptor, "humidifier.deviceClass").AllowedTokens.Should().Equal(
            new[] { "humidifier" }, "the reported class narrows the descriptor to a single token");
    }

    [Fact]
    public void Vacuum_activity_is_readonly_command_is_writable_fanSpeed_is_openEnum()
    {
        var descriptor = DescriptorFor(
            "Vacuum",
            new Dictionary<string, object?> { ["activity"] = "docked", ["fan_speed"] = "standard", ["battery"] = 100 },
            new Dictionary<string, object?> { ["command"] = new Dictionary<string, object?> { ["enabled"] = true } });

        descriptor!.DeviceType.Should().Be(DeviceType.Vacuum);
        Cap(descriptor, "vacuum.activity").Controllable.Should().BeFalse("activity is the read-only lifecycle state");
        var command = Cap(descriptor, "vacuum.command");
        command.Controllable.Should().BeTrue("command is the writable momentary-verb set");
        command.AllowedTokens.Should().Equal(new[]
        {
            VacuumCommandTokens.Start,
            VacuumCommandTokens.Pause,
            VacuumCommandTokens.Stop,
            VacuumCommandTokens.ReturnToBase,
            VacuumCommandTokens.Locate,
        });
        Cap(descriptor, "vacuum.fanSpeed").Kind.Should().Be(CapabilityKind.OpenEnum);
    }

    [Fact]
    public void AlarmControlPanel_advertises_only_arm_targets_not_transitional_tokens()
    {
        var descriptor = DescriptorFor("AlarmControlPanel", new Dictionary<string, object?>
        {
            ["alarm_state"] = "disarmed", ["battery_low"] = false,
        });

        descriptor!.DeviceType.Should().Be(DeviceType.AlarmControlPanel);
        var state = Cap(descriptor, "alarmcontrolpanel.state");
        state.Controllable.Should().BeTrue("arming is writing a target token");
        state.AllowedTokens.Should().Equal(
            new[] { "disarmed", "armed_home", "armed_away", "armed_night" },
            "only the arm TARGETS are advertised — the transitional pending/arming/triggered are read-back-only");
    }

    [Fact]
    public void SceneController_has_an_empty_capability_descriptor()
    {
        var descriptor = DescriptorFor("SceneController", new Dictionary<string, object?>());

        descriptor!.DeviceType.Should().Be(DeviceType.SceneController);
        descriptor.Capabilities.Should().BeEmpty("a scene controller exposes events, not state capabilities");
    }
}
