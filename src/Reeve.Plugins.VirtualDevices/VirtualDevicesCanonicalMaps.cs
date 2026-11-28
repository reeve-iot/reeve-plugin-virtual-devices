using Reeve.Contracts.Devices.Canonical;
using Reeve.PluginAuthoring.Values;

namespace Reeve.Plugins.VirtualDevices;

internal static class VirtualDevicesCanonicalMaps
{
    public static readonly ValueMap<string> PowerOnBehavior = EnumTokenMap
        .Validated(PowerOnBehaviorTokens.All)
        .Map("off", PowerOnBehaviorTokens.StayOff)
        .Map("OFF", PowerOnBehaviorTokens.StayOff)
        .Map("stay_off", PowerOnBehaviorTokens.StayOff)
        .Map("on", PowerOnBehaviorTokens.TurnOn)
        .Map("ON", PowerOnBehaviorTokens.TurnOn)
        .Map("turn_on", PowerOnBehaviorTokens.TurnOn)
        .Map("previous", PowerOnBehaviorTokens.Previous)
        .Map("restore", PowerOnBehaviorTokens.Previous)
        .Map("restore_last", PowerOnBehaviorTokens.Previous)
        .Build();

    public static readonly ValueMap<string> FanMode = EnumTokenMap
        .Validated(FanModeTokens.All)
        .Map("low", FanModeTokens.Low)
        .Map("medium", FanModeTokens.Medium)
        .Map("high", FanModeTokens.High)
        .Map("auto", FanModeTokens.Auto)
        .Map("off", FanModeTokens.Stopped)
        .Map("stopped", FanModeTokens.Stopped)
        .Build();

    public static readonly ValueMap<string> ClimateMode = EnumTokenMap
        .Validated(ClimateModeTokens.All)
        .Map("off", ClimateModeTokens.SystemOff)
        .Map("OFF", ClimateModeTokens.SystemOff)
        .Map("system_off", ClimateModeTokens.SystemOff)
        .Map("heat", ClimateModeTokens.Heat)
        .Map("HEAT", ClimateModeTokens.Heat)
        .Map("cool", ClimateModeTokens.Cool)
        .Map("COOL", ClimateModeTokens.Cool)
        .Map("auto", ClimateModeTokens.Auto)
        .Map("AUTO", ClimateModeTokens.Auto)
        .Map("dry", ClimateModeTokens.Dry)
        .Map("fan_only", ClimateModeTokens.FanOnly)
        .Build();

    public static readonly ValueMap<string> ClimateRunningState = EnumTokenMap
        .Validated(ClimateRunningStateTokens.All)
        .Map("idle", ClimateRunningStateTokens.Idle)
        .Map("off", ClimateRunningStateTokens.Idle)
        .Map("heat", ClimateRunningStateTokens.Heat)
        .Map("heating", ClimateRunningStateTokens.Heat)
        .Map("cool", ClimateRunningStateTokens.Cool)
        .Map("cooling", ClimateRunningStateTokens.Cool)
        .Build();

    public static readonly ValueMap<string> ClimatePreset = EnumTokenMap
        .Validated(ClimatePresetTokens.All)
        .Map("manual", ClimatePresetTokens.Manual)
        .Map("none", ClimatePresetTokens.Manual)
        .Map("comfort", ClimatePresetTokens.Comfort)
        .Map("eco", ClimatePresetTokens.Eco)
        .Map("away", ClimatePresetTokens.Away)
        .Map("boost", ClimatePresetTokens.Boost)
        .Build();

    public static readonly ValueMap<string> CoverState = EnumTokenMap
        .Validated(CoverStateTokens.All)
        .Map("OPEN", CoverStateTokens.Open)
        .Map("open", CoverStateTokens.Open)
        .Map("CLOSE", CoverStateTokens.Close)
        .Map("close", CoverStateTokens.Close)
        .Map("STOP", CoverStateTokens.Stop)
        .Map("stop", CoverStateTokens.Stop)
        .Build();

    public static readonly ValueMap<string> LockState = EnumTokenMap
        .Validated(LockStateTokens.All)
        .Map("LOCKED", LockStateTokens.Locked)
        .Map("locked", LockStateTokens.Locked)
        .Map("UNLOCKED", LockStateTokens.Unlocked)
        .Map("unlocked", LockStateTokens.Unlocked)
        .Map("JAMMED", LockStateTokens.Jammed)
        .Map("jammed", LockStateTokens.Jammed)
        .Map("UNKNOWN", LockStateTokens.Unknown)
        .Map("unknown", LockStateTokens.Unknown)
        .Build();

    public static readonly ValueMap<string> MediaPlayerState = EnumTokenMap
        .Validated(MediaPlayerStateTokens.All)
        .Map("off", MediaPlayerStateTokens.Off)
        .Map("idle", MediaPlayerStateTokens.Idle)
        .Map("playing", MediaPlayerStateTokens.Playing)
        .Map("paused", MediaPlayerStateTokens.Paused)
        .Map("buffering", MediaPlayerStateTokens.Buffering)
        .Map("standby", MediaPlayerStateTokens.Standby)
        .Map("on", MediaPlayerStateTokens.On)
        .Build();

    public static readonly ValueMap<string> MediaPlayerCommand = EnumTokenMap
        .Validated(MediaPlayerCommandTokens.All)
        .Map("play", MediaPlayerCommandTokens.Play)
        .Map("pause", MediaPlayerCommandTokens.Pause)
        .Map("stop", MediaPlayerCommandTokens.Stop)
        .Map("next", MediaPlayerCommandTokens.Next)
        .Map("previous", MediaPlayerCommandTokens.Previous)
        .Build();

    public static readonly ValueMap<string> ChildLock = EnumTokenMap
        .Validated(ChildLockTokens.All)
        .Map("LOCK", ChildLockTokens.Locked)
        .Map("locked", ChildLockTokens.Locked)
        .Map("UNLOCK", ChildLockTokens.Unlocked)
        .Map("unlocked", ChildLockTokens.Unlocked)
        .Build();

    public static readonly ValueMap<string> EnabledDisabled = EnumTokenMap
        .Validated(EnabledDisabledTokens.All)
        .Map("ON", EnabledDisabledTokens.Enabled)
        .Map("enabled", EnabledDisabledTokens.Enabled)
        .Map("OFF", EnabledDisabledTokens.Disabled)
        .Map("disabled", EnabledDisabledTokens.Disabled)
        .Build();

    public static readonly ValueMap<string> ScheduleWeek = EnumTokenMap
        .Validated(ScheduleWeekTokens.All)
        .Map("weekdays_weekend", ScheduleWeekTokens.WeekdaysWeekend)
        .Map("5+2", ScheduleWeekTokens.WeekdaysWeekend)
        .Map("six_one", ScheduleWeekTokens.SixOne)
        .Map("6+1", ScheduleWeekTokens.SixOne)
        .Map("every_day", ScheduleWeekTokens.EveryDay)
        .Map("7", ScheduleWeekTokens.EveryDay)
        .Map("per_day", ScheduleWeekTokens.PerDay)
        .Build();

    public static readonly ValueMap<string> ClimateFanMode = EnumTokenMap
        .Validated(ClimateFanModeTokens.All)
        .Map("auto", ClimateFanModeTokens.Auto)
        .Map("low", ClimateFanModeTokens.Low)
        .Map("medium", ClimateFanModeTokens.Medium)
        .Map("high", ClimateFanModeTokens.High)
        .Map("turbo", ClimateFanModeTokens.Turbo)
        .Build();

    public static readonly ValueMap<string> ClimateSwingMode = EnumTokenMap
        .Validated(ClimateSwingModeTokens.All)
        .Map("off", ClimateSwingModeTokens.Off)
        .Map("on", ClimateSwingModeTokens.On)
        .Map("auto", ClimateSwingModeTokens.Auto)
        .Map("low", ClimateSwingModeTokens.Low)
        .Map("mid", ClimateSwingModeTokens.Mid)
        .Map("high", ClimateSwingModeTokens.High)
        .Map("top", ClimateSwingModeTokens.Top)
        .Build();

    public static readonly ValueMap<string> DoorState = EnumTokenMap
        .Validated(DoorStateTokens.All)
        .Map("open", DoorStateTokens.Open)
        .Map("closed", DoorStateTokens.Closed)
        .Map("opening", DoorStateTokens.Opening)
        .Map("closing", DoorStateTokens.Closing)
        .Map("ajar", DoorStateTokens.Ajar)
        .Build();

    public static readonly ValueMap<string> FanDirection = EnumTokenMap
        .Validated(FanDirectionTokens.All)
        .Map("forward", FanDirectionTokens.Forward)
        .Map("reverse", FanDirectionTokens.Reverse)
        .Build();

    public static readonly ValueMap<string> CoverDeviceClass = EnumTokenMap
        .Validated(CoverDeviceClassTokens.All)
        .Map("garage", CoverDeviceClassTokens.Garage)
        .Map("blind", CoverDeviceClassTokens.Blind)
        .Map("curtain", CoverDeviceClassTokens.Curtain)
        .Map("shade", CoverDeviceClassTokens.Shade)
        .Build();

    public static readonly ValueMap<string> DetectorSensitivity = EnumTokenMap
        .Validated(DetectorSensitivityTokens.All)
        .Map("low", DetectorSensitivityTokens.Low)
        .Map("standard", DetectorSensitivityTokens.Standard)
        .Map("high", DetectorSensitivityTokens.High)
        .Build();

    public static readonly ValueMap<string> DetectorAlarmState = EnumTokenMap
        .Validated(AlarmStateTokens.All)
        .Map("normal", AlarmStateTokens.Normal)
        .Map("warning", AlarmStateTokens.Warning)
        .Map("critical", AlarmStateTokens.Critical)
        .Build();

    public static readonly ValueMap<string> ValveState = EnumTokenMap
        .Validated(ValveStateTokens.All)
        .Map("opening", ValveStateTokens.Opening)
        .Map("closing", ValveStateTokens.Closing)
        .Map("stopped", ValveStateTokens.Stopped)
        .Build();

    public static readonly ValueMap<string> HumidifierDeviceClass = EnumTokenMap
        .Validated(HumidifierDeviceClassTokens.All)
        .Map("humidifier", HumidifierDeviceClassTokens.Humidifier)
        .Map("dehumidifier", HumidifierDeviceClassTokens.Dehumidifier)
        .Build();

    public static readonly ValueMap<string> VacuumActivity = EnumTokenMap
        .Validated(VacuumActivityTokens.All)
        .Map("cleaning", VacuumActivityTokens.Cleaning)
        .Map("docked", VacuumActivityTokens.Docked)
        .Map("idle", VacuumActivityTokens.Idle)
        .Map("paused", VacuumActivityTokens.Paused)
        .Map("returning", VacuumActivityTokens.Returning)
        .Map("error", VacuumActivityTokens.Error)
        .Build();

    public static readonly ValueMap<string> CameraStreamState = EnumTokenMap
        .Validated(CameraStreamStateTokens.All)
        .Map("idle", CameraStreamStateTokens.Idle)
        .Map("streaming", CameraStreamStateTokens.Streaming)
        .Map("unavailable", CameraStreamStateTokens.Unavailable)
        .Build();

    public static readonly ValueMap<string> VacuumCommand = EnumTokenMap
        .Validated(VacuumCommandTokens.All)
        .Map("start", VacuumCommandTokens.Start)
        .Map("pause", VacuumCommandTokens.Pause)
        .Map("stop", VacuumCommandTokens.Stop)
        .Map("returnToBase", VacuumCommandTokens.ReturnToBase)
        .Map("locate", VacuumCommandTokens.Locate)
        .Build();

    public static readonly ValueMap<string> AlarmControlPanelState = EnumTokenMap
        .Validated(AlarmControlPanelStateTokens.All)
        .Map("disarmed", AlarmControlPanelStateTokens.Disarmed)
        .Map("armed_home", AlarmControlPanelStateTokens.ArmedHome)
        .Map("armed_away", AlarmControlPanelStateTokens.ArmedAway)
        .Map("armed_night", AlarmControlPanelStateTokens.ArmedNight)
        .Map("armed_vacation", AlarmControlPanelStateTokens.ArmedVacation)
        .Map("armed_custom_bypass", AlarmControlPanelStateTokens.ArmedCustomBypass)
        .Map("pending", AlarmControlPanelStateTokens.Pending)
        .Map("arming", AlarmControlPanelStateTokens.Arming)
        .Map("disarming", AlarmControlPanelStateTokens.Disarming)
        .Map("triggered", AlarmControlPanelStateTokens.Triggered)
        .Build();
}
