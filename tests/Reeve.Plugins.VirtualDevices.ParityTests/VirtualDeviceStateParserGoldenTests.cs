using AwesomeAssertions;
using Reeve.PluginAbstractions;
using Reeve.Plugins.VirtualDevices;
using Xunit;

using CanonicalNs = Reeve.Contracts.Devices.Canonical;

namespace Reeve.Plugins.VirtualDevices.ParityTests.VirtualDevicesStateParity;

public class VirtualDeviceStateParserGoldenTests
{
    private static DiscoveredOutletDevice OutletDiscovery() => new(
        SourceId: "virtual-outlet-1",
        FriendlyName: "Outlet Device",
        SourceTopic: "virtual-devices/virtual-outlet-1",
        Channels: [new DiscoveredSwitchChannel(Index: 0, Name: "State", StateKey: "state", IsControllable: true)],
        PowerWatts: new DiscoveredNumericFeature("power", "Power", IsControllable: false, Unit: "W"),
        VoltageVolts: new DiscoveredNumericFeature("voltage", "Voltage", IsControllable: false, Unit: "V"),
        CurrentAmperes: new DiscoveredNumericFeature("current", "Current", IsControllable: false, Unit: "A"),
        EnergyKWh: new DiscoveredNumericFeature("energy", "Energy", IsControllable: false, Unit: "kWh"),
        UnmappedProperties: null);

    [Fact]
    public void GoldenMap_Outlet_EnergyKWhConvertsToWattHours_CleanMetricsUnchanged()
    {
        const string rawState =
            """{"state":"ON","power":85.5,"voltage":230.0,"current":0.37,"energy":0.12}""";

        var outlet = (CanonicalNs.OutletDevice)VirtualDeviceStateParser.Parse(
            OutletDiscovery(), Guid.NewGuid(), "virtual-outlet-1", "Outlet Device", rawState, true, null)!;

        outlet.Power.Should().NotBeNull();
        outlet.Power!.Energy.Should().Be(120d, "VirtualDevices energy 0.12 kWh must surface as 120 watt_hour (×1000)");
        outlet.Power.Power.Should().Be(85.5d, "power is already watts (canonical) — unchanged");
        outlet.Power.Voltage.Should().Be(230.0d, "voltage is already volts (canonical) — unchanged");
        outlet.Power.Current.Should().Be(0.37d, "current is already amperes (canonical) — unchanged");
        outlet.Channels.Single().IsOn.Should().BeTrue();
    }

    [Fact]
    public void GoldenMap_Outlet_StateOFF_AllMetricsZero_EnergyStaysZero()
    {
        const string rawState = """{"state":"OFF","power":0.0,"voltage":230.0,"current":0.0,"energy":0.0}""";

        var outlet = (CanonicalNs.OutletDevice)VirtualDeviceStateParser.Parse(
            OutletDiscovery(), Guid.NewGuid(), "virtual-outlet-1", "Outlet Device", rawState, true, null)!;

        outlet.Power!.Energy.Should().Be(0d, "0 kWh converts to 0 watt_hour");
        outlet.Power.Power.Should().Be(0d);
        outlet.Power.Voltage.Should().Be(230.0d);
        outlet.Power.Current.Should().Be(0d);
        outlet.Channels.Single().IsOn.Should().BeFalse();
    }

    [Fact]
    public void Lock_LOCKED_UpperCase_ParsesToCanonicalLocked()
    {
        const string lockPayloadWithNormalisingValue = """{"lock_state":"LOCKED","battery":80}""";

        var discovered = new DiscoveredLockDevice(
            SourceId: "virtual-lock-1",
            FriendlyName: "Lock Device",
            SourceTopic: "virtual-devices/virtual-lock-1",
            LockState: new DiscoveredEnumFeature("lock_state", "Lock State", IsControllable: true,
                AllowedValues: ["LOCKED", "UNLOCKED", "JAMMED"]),
            BatteryLevel: new DiscoveredNumericFeature("battery", "Battery Level", IsControllable: false, Unit: "%"),
            UnmappedProperties: null);

        var result = VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-lock-1", "Lock Device",
            lockPayloadWithNormalisingValue, online: true, lastUpdateUtc: null);

        result.Should().BeOfType<CanonicalNs.LockDevice>(
            "the lock parser converts the vendor payload to a canonical device");
        var lockDevice = (CanonicalNs.LockDevice)result!;
        lockDevice.LockState.Should().Be(CanonicalNs.LockStateTokens.Locked,
            "vendor \"LOCKED\" (UPPERCASE) transforms to canonical \"locked\"");
        lockDevice.BatteryLevel.Should().Be(80, "battery passes through numerically");
    }

    [Fact]
    public void Cover_STOP_UpperCase_ParsesToCanonicalStop()
    {
        const string coverPayloadWithNormalisingValue = """{"position":50,"state":"STOP","moving":false}""";

        var discovered = new DiscoveredCoverDevice(
            SourceId: "virtual-cover-1",
            FriendlyName: "Cover Device",
            SourceTopic: "virtual-devices/virtual-cover-1",
            Position: new DiscoveredNumericFeature("position", "Position", IsControllable: true, MinValue: 0, MaxValue: 100, Unit: "%"),
            StateControl: new DiscoveredEnumFeature("state", "State", IsControllable: true,
                AllowedValues: ["OPEN", "CLOSE", "STOP"]),
            Moving: new DiscoveredToggleFeature("moving", "Moving", IsControllable: false),
            UnmappedProperties: null);

        var result = VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-cover-1", "Cover Device",
            coverPayloadWithNormalisingValue, online: true, lastUpdateUtc: null);

        result.Should().BeOfType<CanonicalNs.CoverDevice>(
            "the cover parser converts the vendor payload to a canonical device");
        var coverDevice = (CanonicalNs.CoverDevice)result!;
        coverDevice.State.Should().Be(CanonicalNs.CoverStateTokens.Stop,
            "vendor \"STOP\" (UPPERCASE) transforms to canonical \"stop\"");
        coverDevice.Position.Should().Be(50, "position passes through as canonical percent");
        coverDevice.Moving.Should().BeFalse("moving toggle is read");
    }

    [Fact]
    public void Climate_ModeOff_ParsesToCanonicalSystemOff()
    {
        const string climatePayloadWithNormalisingValue =
            """{"local_temperature":21.0,"target_temperature":20.0,"mode":"off","running_state":"idle","preset":"comfort"}""";

        var discovered = ClimateDiscovery();

        var result = VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-climate-1", "Climate Device",
            climatePayloadWithNormalisingValue, online: true, lastUpdateUtc: null);

        result.Should().BeOfType<CanonicalNs.ClimateDevice>(
            "the climate parser converts the vendor payload to a canonical device");
        var climate = (CanonicalNs.ClimateDevice)result!;
        climate.Mode.Should().Be(CanonicalNs.ClimateModeTokens.SystemOff,
            "vendor mode \"off\" transforms to canonical \"system_off\"");
        climate.CurrentTemperature.Should().Be(21.0, "local_temperature passes through as °C");
        climate.TargetTemperature.Should().Be(20.0, "target_temperature passes through as °C");
        climate.RunningState.Should().Be(CanonicalNs.ClimateRunningStateTokens.Idle,
            "running_state \"idle\" is already canonical (identity)");
        climate.Preset.Should().Be(CanonicalNs.ClimatePresetTokens.Comfort,
            "preset \"comfort\" is already canonical (identity)");
    }

    [Fact]
    public void Light_ColorTemp_InMireds_ParsesToCanonicalKelvin()
    {
        const string lightPayloadWithNormalisingValue =
            """{"on":true,"brightness":70,"color_temp":300}""";

        var discovered = new DiscoveredLightDevice(
            SourceId: "virtual-light-1",
            FriendlyName: "Light Device",
            SourceTopic: "virtual-devices/virtual-light-1",
            State: new DiscoveredToggleFeature("on", "State", IsControllable: true),
            Brightness: new DiscoveredNumericFeature("brightness", "Brightness", IsControllable: true, MinValue: 0, MaxValue: 100, Unit: "%"),
            ColorTemperature: new DiscoveredNumericFeature("color_temp", "Color Temperature", IsControllable: true, MinValue: 153, MaxValue: 500, Unit: "mired"),
            UnmappedProperties: null);

        var result = VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-light-1", "Light Device",
            lightPayloadWithNormalisingValue, online: true, lastUpdateUtc: null);

        result.Should().BeOfType<CanonicalNs.LightDevice>(
            "the light parser converts the vendor payload to a canonical device");
        var lightDevice = (CanonicalNs.LightDevice)result!;
        lightDevice.IsOn.Should().BeTrue("on:true → IsOn");
        lightDevice.Brightness.Should().Be(70,
            "brightness 70 on the adapter's declared 0–100 percent scale (MaxValue=100) → 70 percent");
        lightDevice.ColorTemperature.Should().Be(3333,
            "color_temp 300 mireds → kelvin = round(1_000_000/300) = 3333 K");
    }

    [Theory]
    [InlineData("ON", true)]
    [InlineData("OFF", false)]
    public void Switch_StateKey_RoundTripsOnOff_IntoCanonicalChannel(string vendorState, bool expectedIsOn)
    {
        var discovered = SwitchDiscovery();
        var raw = $$"""{"state":"{{vendorState}}"}""";

        var result = (CanonicalNs.SwitchDevice)VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-switch-1", "Switch Device", raw, true, null)!;

        result.Channels.Should().ContainSingle().Which.IsOn.Should().Be(expectedIsOn,
            $"vendor state \"{vendorState}\" must surface on the single switch channel's IsOn");
    }

    [Fact]
    public void Switch_DrivenOnOffOn_CanonicalChannelFollowsEachTransition()
    {
        var discovered = SwitchDiscovery();

        bool ChannelIsOnFor(string raw) =>
            ((CanonicalNs.SwitchDevice)VirtualDeviceStateParser.Parse(
                discovered, Guid.NewGuid(), "virtual-switch-1", "Switch Device", raw, true, null)!)
            .Channels.Single().IsOn;

        ChannelIsOnFor("""{"state":"ON"}""").Should().BeTrue("the switch was turned ON");
        ChannelIsOnFor("""{"state":"OFF"}""").Should().BeFalse("the switch was then turned OFF");
        ChannelIsOnFor("""{"state":"ON"}""").Should().BeTrue("the switch was turned ON again");
    }

    [Fact]
    public void Switch_OnKeyedPayload_DoesNotReachCanonicalChannel_StateIsTheContractKey()
    {
        var discovered = SwitchDiscovery() with
        {
            UnmappedProperties = [new DiscoveredUnmappedProperty("on", "On", IsControllable: true, ValueType: "True")]
        };
        const string onKeyedPayload = """{"on":true}""";

        var result = (CanonicalNs.SwitchDevice)VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-switch-1", "Switch Device", onKeyedPayload, true, null)!;

        result.Channels.Single().IsOn.Should().BeFalse(
            "the switch on/off is keyed on \"state\", not \"on\" — an `on`-keyed boolean is not the switch state " +
            "and must not flip the canonical channel (the simulator emits {{\"state\":…}})");
        result.UnmappedProperties.Should().ContainSingle(u => u.Key == "on",
            "the stray `on` key is surfaced verbatim as an unmapped property, never silently consumed as on/off");
    }

    private static DiscoveredSwitchDevice SwitchDiscovery() => new(
        SourceId: "virtual-switch-1",
        FriendlyName: "Switch Device",
        SourceTopic: "virtual-devices/virtual-switch-1",
        Channels: [new DiscoveredSwitchChannel(Index: 0, Name: "State", StateKey: "state", IsControllable: true)],
        UnmappedProperties: null);

    [Theory]
    [InlineData("LOCKED", "locked")]
    [InlineData("UNLOCKED", "unlocked")]
    [InlineData("JAMMED", "jammed")]
    [InlineData("locked", "locked")]
    [InlineData("unlocked", "unlocked")]
    [InlineData("jammed", "jammed")]
    [InlineData("UNKNOWN", "unknown")]
    public void GoldenMap_Lock_EveryVendorToken_MapsToCanonical(string vendorToken, string expectedCanonical)
    {
        var discovered = LockDiscovery();
        var raw = $$"""{"lock_state":"{{vendorToken}}","battery":55}""";

        var result = (CanonicalNs.LockDevice)VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-lock-1", "Lock Device", raw, true, null)!;

        result.LockState.Should().Be(expectedCanonical,
            $"vendor lock_state \"{vendorToken}\" must map to canonical \"{expectedCanonical}\"");
    }

    [Theory]
    [InlineData("""{"battery":55}""")]
    [InlineData("""{"lock_state":"BOGUS","battery":55}""")]
    public void GoldenMap_Lock_AbsentOrUnrecognisedToken_DefaultsToUnknown(string raw)
    {
        var discovered = LockDiscovery();

        var result = (CanonicalNs.LockDevice)VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-lock-1", "Lock Device", raw, true, null)!;

        result.LockState.Should().Be(CanonicalNs.LockStateTokens.Unknown,
            "an absent/unrecognised lock_state defaults to canonical \"unknown\"");
    }

    [Theory]
    [InlineData("OPEN", "open")]
    [InlineData("CLOSE", "close")]
    [InlineData("STOP", "stop")]
    [InlineData("open", "open")]
    [InlineData("close", "close")]
    [InlineData("stop", "stop")]
    public void GoldenMap_Cover_EveryVendorState_MapsToCanonical(string vendorToken, string expectedCanonical)
    {
        var discovered = CoverDiscovery();
        var raw = $$"""{"position":40,"state":"{{vendorToken}}","moving":false}""";

        var result = (CanonicalNs.CoverDevice)VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-cover-1", "Cover Device", raw, true, null)!;

        result.State.Should().Be(expectedCanonical,
            $"vendor cover state \"{vendorToken}\" must map to canonical \"{expectedCanonical}\"");
    }

    [Fact]
    public void GoldenMap_Cover_UnrecognisedState_IsCleanMiss_NullState()
    {
        var discovered = CoverDiscovery();
        const string raw = """{"position":40,"state":"TILT","moving":true}""";

        var result = (CanonicalNs.CoverDevice)VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-cover-1", "Cover Device", raw, true, null)!;

        result.State.Should().BeNull("an unrecognised cover state is a clean miss → null State");
        result.Position.Should().Be(40, "the rest of the cover still converts");
        result.Moving.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(100, 100)]
    [InlineData(25, 25)]
    [InlineData(150, 100)]
    [InlineData(-5, 0)]
    public void GoldenMap_Cover_Position_ClampedPercent(int vendorPosition, int expectedPercent)
    {
        var discovered = CoverDiscovery();
        var raw = $$"""{"position":{{vendorPosition}},"state":"OPEN","moving":false}""";

        var result = (CanonicalNs.CoverDevice)VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-cover-1", "Cover Device", raw, true, null)!;

        result.Position.Should().Be(expectedPercent,
            $"position {vendorPosition} → canonical percent {expectedPercent} (clamped 0–100)");
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(100, 100)]
    [InlineData(70, 70)]
    [InlineData(50, 50)]
    public void GoldenMap_Light_Brightness_PercentScale_Extremes(int vendorBrightness, int expectedPercent)
    {
        var discovered = LightDiscovery();
        var raw = $$"""{"on":true,"brightness":{{vendorBrightness}}}""";

        var result = (CanonicalNs.LightDevice)VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-light-1", "Light Device", raw, true, null)!;

        result.Brightness.Should().Be(expectedPercent,
            $"brightness {vendorBrightness} on the 0–100 percent scale (MaxValue=100) → {expectedPercent} percent");
    }

    [Theory]
    [InlineData(153, 6536)]
    [InlineData(200, 5000)]
    [InlineData(250, 4000)]
    [InlineData(300, 3333)]
    [InlineData(500, 2000)]
    public void GoldenMap_Light_ColorTemp_MiredsToKelvin_Exact(int mireds, int expectedKelvin)
    {
        var discovered = LightDiscovery();
        var raw = $$"""{"on":true,"brightness":50,"color_temp":{{mireds}}}""";

        var result = (CanonicalNs.LightDevice)VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-light-1", "Light Device", raw, true, null)!;

        result.ColorTemperature.Should().Be(expectedKelvin,
            $"color_temp {mireds} mireds → kelvin = round(1_000_000/{mireds}) = {expectedKelvin} K");
    }

    [Fact]
    public void GoldenMap_Light_ColorTemp_Absent_OmitsKelvin()
    {
        var discovered = LightDiscovery();
        const string raw = """{"on":false,"brightness":70}""";

        var result = (CanonicalNs.LightDevice)VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-light-1", "Light Device", raw, true, null)!;

        result.IsOn.Should().BeFalse();
        result.Brightness.Should().Be(70);
        result.ColorTemperature.Should().BeNull("color_temp absent from the payload → canonical kelvin omitted");
        result.Color.Should().BeNull("no color_r/g/b in the payload → canonical color omitted");
    }

    [Fact]
    public void GoldenMap_Light_Color_RgbPresent_MapsToCanonicalColor()
    {
        var discovered = new DiscoveredLightDevice(
            SourceId: "virtual-light-1",
            FriendlyName: "Light Device",
            SourceTopic: "virtual-devices/virtual-light-1",
            State: new DiscoveredToggleFeature("on", "State", IsControllable: true),
            Brightness: new DiscoveredNumericFeature("brightness", "Brightness", IsControllable: true, MinValue: 0, MaxValue: 100, Unit: "%"),
            Color: new DiscoveredColorFeature("color_r", "color_g", "color_b", "Color", IsControllable: true),
            UnmappedProperties: null);
        const string raw = """{"on":true,"brightness":80,"color_r":10,"color_g":20,"color_b":30}""";

        var result = (CanonicalNs.LightDevice)VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-light-1", "Light Device", raw, true, null)!;

        result.Color.Should().NotBeNull("all three of color_r/g/b are present");
        result.Color!.Red.Should().Be(10);
        result.Color.Green.Should().Be(20);
        result.Color.Blue.Should().Be(30);
    }

    [Theory]
    [InlineData("off", "system_off")]
    [InlineData("heat", "heat")]
    [InlineData("cool", "cool")]
    [InlineData("auto", "auto")]
    [InlineData("OFF", "system_off")]
    [InlineData("HEAT", "heat")]
    [InlineData("COOL", "cool")]
    [InlineData("AUTO", "auto")]
    public void GoldenMap_Climate_Mode_EveryVendorToken_MapsToCanonical(string vendorToken, string expectedCanonical)
    {
        var discovered = ClimateDiscovery();
        var raw = $$"""{"local_temperature":21.0,"target_temperature":20.0,"mode":"{{vendorToken}}","running_state":"idle"}""";

        var result = (CanonicalNs.ClimateDevice)VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-climate-1", "Climate Device", raw, true, null)!;

        result.Mode.Should().Be(expectedCanonical,
            $"vendor mode \"{vendorToken}\" must map to canonical \"{expectedCanonical}\"");
    }

    [Theory]
    [InlineData("idle", "idle")]
    [InlineData("heat", "heat")]
    [InlineData("cool", "cool")]
    public void GoldenMap_Climate_RunningState_EveryVendorToken_MapsToCanonical(string vendorToken, string expectedCanonical)
    {
        var discovered = ClimateDiscovery();
        var raw = $$"""{"local_temperature":21.0,"target_temperature":20.0,"mode":"heat","running_state":"{{vendorToken}}"}""";

        var result = (CanonicalNs.ClimateDevice)VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-climate-1", "Climate Device", raw, true, null)!;

        result.RunningState.Should().Be(expectedCanonical,
            $"vendor running_state \"{vendorToken}\" must map to canonical \"{expectedCanonical}\"");
    }

    [Theory]
    [InlineData("manual", "manual")]
    [InlineData("comfort", "comfort")]
    [InlineData("eco", "eco")]
    [InlineData("away", "away")]
    [InlineData("boost", "boost")]
    public void GoldenMap_Climate_Preset_EveryVendorToken_MapsToCanonical(string vendorToken, string expectedCanonical)
    {
        var discovered = ClimateDiscovery();
        var raw = $$"""{"local_temperature":21.0,"target_temperature":20.0,"mode":"heat","preset":"{{vendorToken}}"}""";

        var result = (CanonicalNs.ClimateDevice)VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-climate-1", "Climate Device", raw, true, null)!;

        result.Preset.Should().Be(expectedCanonical,
            $"vendor preset \"{vendorToken}\" must map to canonical \"{expectedCanonical}\"");
    }

    [Fact]
    public void GoldenMap_Climate_UnrecognisedMode_IsCleanMiss_NullModeStillConverts()
    {
        var discovered = ClimateDiscovery();
        const string raw = """{"local_temperature":18.5,"target_temperature":22.0,"mode":"turbo","running_state":"heat"}""";

        var result = (CanonicalNs.ClimateDevice)VirtualDeviceStateParser.Parse(
            discovered, Guid.NewGuid(), "virtual-climate-1", "Climate Device", raw, true, null)!;

        result.Mode.Should().BeNull("an unrecognised climate mode is a clean miss → null Mode");
        result.CurrentTemperature.Should().Be(18.5, "the rest of the climate still converts");
        result.TargetTemperature.Should().Be(22.0);
        result.RunningState.Should().Be(CanonicalNs.ClimateRunningStateTokens.Heat,
            "running_state \"heat\" still maps even though mode was a clean miss");
    }

    [Fact]
    public void MediaPlayer_StateWireToCanonical_AndVolumeMuteSourceAreParsed()
    {
        const string raw = """{"media_state":"playing","volume":35,"muted":false,"source":"Spotify","sound_mode":"Stereo","media_title":"Aerodynamic","media_artist":"Daft Punk"}""";

        var result = (CanonicalNs.MediaPlayerDevice)VirtualDeviceStateParser.Parse(
            MediaPlayerDiscovery(), Guid.NewGuid(), "virtual-mediaplayer-1", "Media Player", raw, true, null)!;

        result.State.Should().Be(CanonicalNs.MediaPlayerStateTokens.Playing, "media_state wire token maps to the canonical playback token");
        result.Volume.Should().Be(35, "volume is a 0–100 percent Number, identity scale");
        result.IsMuted.Should().Be(false);
        result.Source.Should().Be("Spotify", "source is OpenEnum — the device string verbatim");
        result.SoundMode.Should().Be("Stereo");
        result.MediaTitle.Should().Be("Aerodynamic");
        result.MediaArtist.Should().Be("Daft Punk");
        result.Command.Should().BeNull("command is write-only — never read from a state payload");
    }

    [Theory]
    [InlineData("off", "off")]
    [InlineData("idle", "idle")]
    [InlineData("paused", "paused")]
    [InlineData("standby", "standby")]
    public void MediaPlayer_State_GoldenMap_EachAdapterTokenMapsToCanonical(string wire, string canonical)
    {
        var raw = $$"""{"media_state":"{{wire}}","volume":10}""";

        var result = (CanonicalNs.MediaPlayerDevice)VirtualDeviceStateParser.Parse(
            MediaPlayerDiscovery(), Guid.NewGuid(), "virtual-mediaplayer-1", "Media Player", raw, true, null)!;

        result.State.Should().Be(canonical, "the VirtualDevices adapter emits canonical playback tokens (identity)");
    }

    [Fact]
    public void MediaPlayer_UnrecognisedState_IsCleanMiss_OtherCapabilitiesStillParse()
    {
        const string raw = """{"media_state":"rewinding","volume":50}""";

        var result = (CanonicalNs.MediaPlayerDevice)VirtualDeviceStateParser.Parse(
            MediaPlayerDiscovery(), Guid.NewGuid(), "virtual-mediaplayer-1", "Media Player", raw, true, null)!;

        result.State.Should().BeNull("an unrecognised playback state is a clean miss → null State");
        result.Volume.Should().Be(50, "the rest of the player still parses");
    }

    [Fact]
    public void OnlineKey_InLightStatePayload_IsIgnored_CanonicalResultIdentical()
    {
        var discovered = LightDiscovery();
        const string withoutOnline = """{"on":true,"brightness":70,"color_temp":300}""";
        const string withOnline = """{"on":true,"brightness":70,"color_temp":300,"online":false}""";

        var baseline = VirtualDeviceStateParser.Parse(
            discovered, Guid.Empty, "virtual-light-1", "Light Device", withoutOnline, online: true, lastUpdateUtc: null);
        var withKey = VirtualDeviceStateParser.Parse(
            discovered, Guid.Empty, "virtual-light-1", "Light Device", withOnline, online: true, lastUpdateUtc: null);

        withKey.Should().BeOfType<CanonicalNs.LightDevice>();
        withKey.Should().BeEquivalentTo(baseline,
            "the extra `online` telemetry key is ignored by the capability-keyed parser — it never leaks into a " +
            "capability and never changes the canonical result");
    }

    [Fact]
    public void OnlineKey_InOutletStatePayload_IsIgnored_CanonicalResultIdentical()
    {
        var discovered = OutletDiscovery();
        const string withoutOnline = """{"state":"ON","power":85.5,"voltage":230.0,"current":0.37,"energy":0.12}""";
        const string withOnline = """{"state":"ON","power":85.5,"voltage":230.0,"current":0.37,"energy":0.12,"online":true}""";

        var baseline = VirtualDeviceStateParser.Parse(
            discovered, Guid.Empty, "virtual-outlet-1", "Outlet Device", withoutOnline, online: true, lastUpdateUtc: null);
        var withKey = VirtualDeviceStateParser.Parse(
            discovered, Guid.Empty, "virtual-outlet-1", "Outlet Device", withOnline, online: true, lastUpdateUtc: null);

        withKey.Should().BeOfType<CanonicalNs.OutletDevice>();
        withKey.Should().BeEquivalentTo(baseline,
            "the extra `online` telemetry key is ignored — the outlet's canonical result is identical with or without it");
    }

    private static DiscoveredLockDevice LockDiscovery() => new(
        SourceId: "virtual-lock-1",
        FriendlyName: "Lock Device",
        SourceTopic: "virtual-devices/virtual-lock-1",
        LockState: new DiscoveredEnumFeature("lock_state", "Lock State", IsControllable: true,
            AllowedValues: ["LOCKED", "UNLOCKED", "JAMMED"]),
        BatteryLevel: new DiscoveredNumericFeature("battery", "Battery Level", IsControllable: false, MinValue: 0, MaxValue: 100, Unit: "%"),
        BatteryLow: new DiscoveredToggleFeature("battery_low", "Battery Low", IsControllable: false),
        UnmappedProperties: null);

    private static DiscoveredCoverDevice CoverDiscovery() => new(
        SourceId: "virtual-cover-1",
        FriendlyName: "Cover Device",
        SourceTopic: "virtual-devices/virtual-cover-1",
        Position: new DiscoveredNumericFeature("position", "Position", IsControllable: true, MinValue: 0, MaxValue: 100, Unit: "%"),
        StateControl: new DiscoveredEnumFeature("state", "State", IsControllable: true,
            AllowedValues: ["OPEN", "CLOSE", "STOP"]),
        Moving: new DiscoveredToggleFeature("moving", "Moving", IsControllable: false),
        UnmappedProperties: null);

    private static DiscoveredLightDevice LightDiscovery() => new(
        SourceId: "virtual-light-1",
        FriendlyName: "Light Device",
        SourceTopic: "virtual-devices/virtual-light-1",
        State: new DiscoveredToggleFeature("on", "State", IsControllable: true),
        Brightness: new DiscoveredNumericFeature("brightness", "Brightness", IsControllable: true, MinValue: 0, MaxValue: 100, Unit: "%"),
        ColorTemperature: new DiscoveredNumericFeature("color_temp", "Color Temperature", IsControllable: true, MinValue: 153, MaxValue: 500, Unit: "mired"),
        Color: new DiscoveredColorFeature("color_r", "color_g", "color_b", "Color", IsControllable: true),
        UnmappedProperties: null);

    private static DiscoveredClimateDevice ClimateDiscovery() => new(
        SourceId: "virtual-climate-1",
        FriendlyName: "Climate Device",
        SourceTopic: "virtual-devices/virtual-climate-1",
        CurrentTemperature: new DiscoveredNumericFeature("local_temperature", "Current Temperature", IsControllable: false, MinValue: -40, MaxValue: 80, Unit: "C"),
        TargetTemperature: new DiscoveredNumericFeature("target_temperature", "Target Temperature", IsControllable: true, MinValue: 5, MaxValue: 35, Unit: "C"),
        Mode: new DiscoveredEnumFeature("mode", "System Mode", IsControllable: true,
            AllowedValues: ["off", "heat", "cool", "auto"]),
        RunningState: new DiscoveredEnumFeature("running_state", "Running State", IsControllable: false,
            AllowedValues: ["idle", "heat", "cool"]),
        Preset: new DiscoveredEnumFeature("preset", "Preset", IsControllable: true,
            AllowedValues: ["manual", "comfort", "eco", "away", "boost"]),
        UnmappedProperties: null);

    private static DiscoveredMediaPlayerDevice MediaPlayerDiscovery() => new(
        SourceId: "virtual-mediaplayer-1",
        FriendlyName: "Media Player",
        SourceTopic: "virtual-devices/virtual-mediaplayer-1",
        State: new DiscoveredEnumFeature("media_state", "State", IsControllable: false,
            AllowedValues: ["off", "idle", "playing", "paused", "buffering", "standby", "on"]),
        Volume: new DiscoveredNumericFeature("volume", "Volume", IsControllable: true, MinValue: 0, MaxValue: 100, Unit: "%"),
        IsMuted: new DiscoveredToggleFeature("muted", "Muted", IsControllable: true),
        Source: new DiscoveredEnumFeature("source", "Source", IsControllable: true,
            AllowedValues: ["Spotify", "Bluetooth", "AUX", "HDMI 1", "Radio"]),
        SoundMode: new DiscoveredEnumFeature("sound_mode", "Sound Mode", IsControllable: true,
            AllowedValues: ["Stereo", "Surround", "Music", "Movie", "Night"]),
        MediaTitle: new DiscoveredTextFeature("media_title", "Media Title", IsControllable: false),
        MediaArtist: new DiscoveredTextFeature("media_artist", "Media Artist", IsControllable: false),
        Command: new DiscoveredEnumFeature("command", "Command", IsControllable: true,
            AllowedValues: ["play", "pause", "stop", "next", "previous"]),
        UnmappedProperties: null);
}
