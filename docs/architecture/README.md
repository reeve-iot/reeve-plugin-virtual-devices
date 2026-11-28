# Architecture

Virtual Devices gives a Reeve installation a home full of simulated smart devices, so dashboards, scenes,
automations and end-to-end tests run without hardware. Device ids and default states are stable from release to
release. It is a test and demo tool: it has no authentication of its own beyond an optional API key, and its
persistence is a best-effort snapshot.

## Building blocks

Virtual Devices is an external plugin of [Reeve](https://github.com/reeve-iot/reeve). Reeve's plugin host loads the
plugin in-process, and because the manifest declares a `service` workload, Reeve's workload provider also deploys
the simulator container. The two halves talk only through Reeve's workload gateway.

```text
 Reeve backend                          VirtualDevices.App (simulator)
 ┌──────────────────────────┐           ┌───────────────────────────────┐
 │ plugin host              │           │ simulated devices, demo home  │
 │  └ Reeve.Plugins.        │           │ drift, heartbeat, persistence │
 │    VirtualDevices        │           │ REST + SSE + web UI :5179     │
 │ workload provider ───────┼─ deploys ─►                               │
 │ workload gateway ◄───────┼─ session (opened by the simulator) ───────┤
 └──────────────────────────┘           └───────────────────────────────┘
```

| Part | Path | Role |
|---|---|---|
| Plugin | `src/Reeve.Plugins.VirtualDevices` | An `IInputPlugin` and `IAdapterTelemetryIngestor`. Turns the simulator's discovery and state frames into canonical devices and translates commands back. It makes no HTTP requests. |
| Simulator | `adapters/VirtualDevices.App` | An ASP.NET service that stores the devices, serves REST, a Server-Sent Events stream and a web UI, and drives the workload session. The demo home is in `Services/VirtualDeviceSeeds.cs`. |
| Manifest | `reeve-plugin.json` | The plugin identity, the permissions and the single `simulator` workload. It becomes the OCI artifact's config. |
| Tests | `tests/` | Descriptor, parser and command-translator suites, session ingest and command tests, and simulator tests. |

In the plugin, `VirtualDevicesPlugin` handles discovery, ingest, health and commands. `VirtualDeviceMapper` builds
device descriptors, `VirtualDeviceStateParser` reads state, `VirtualDevicesCommandTranslator` writes commands, and
`VirtualDevicesCanonicalMaps` holds the vendor-to-canonical tables. In the simulator, `VirtualDeviceStore` holds the
devices, `VirtualDeviceSessionWorker` runs the session, `VirtualDeviceHeartbeatService` re-publishes and drifts state,
and `VirtualDeviceFilePersistence` with `VirtualDevicePersistenceService` saves and restores the store.

## Runtime

1. Reeve installs the plugin and deploys the simulator as a `service` workload, passing `REEVE_GATEWAY_URL`,
   `REEVE_WORKLOAD_TOKEN`, `REEVE_SPEC_HASH` and `REEVE_INSTANCE_ID`.
2. With a gateway URL, the simulator opens a workload session to Reeve and publishes every device, discovery first and
   then state. Without one it serves only its REST API and web UI.
3. Telemetry travels over the session, and Reeve hands it to the plugin's ingestor. Commands go the other way through
   `IWorkloadCommandSender.SendAdapterCommandAndAwaitAsync("simulator", …)`.
4. On every heartbeat the simulator re-publishes the state of each online device that is not tagged `silent`, and
   moves the values of devices tagged `drift` (see [Drift and live meters](#drift-and-live-meters)).
5. A momentary scene-controller action is published once and never stored, so a heartbeat never fires it again.
6. With a data path configured, the store is saved to disk and restored on start, before seed-on-start runs.

The session belongs to one Reeve replica, and only that replica ingests the simulator's telemetry. A reconnect sends
a fresh snapshot read from the store, so Reeve ends up with the current state rather than a queue of past events.
Plugin resync requests therefore do nothing.

### Discovery and state

Each discovery frame carries the device's full descriptor, the same JSON the REST API returns, under a reserved
metadata key. The plugin builds the canonical descriptor from it. State frames carry no device type, so the plugin
remembers each device's type from discovery. A state frame for a device it has not seen takes Reeve's raw state path
instead.

Availability travels with the telemetry: each state frame carries `online`. A frame with `online: false` marks the
device unavailable and writes no state, because a state update implies the device is online. A device created
offline therefore has no state until it comes online.

A command or seed applied over the session is published on the simulator's event bus like the equivalent REST call,
so Reeve learns of the change at once.

A malformed frame (missing metadata, invalid JSON, no `deviceType` or `sourceId`, an unknown device type) is logged
and skipped, and never ends the session. A session error never stops the simulator's REST API and web UI.

### Commands

The plugin waits 10 seconds for the simulator to answer a command.

| Outcome | Result |
|---|---|
| The simulator rejects the command (`unknown_device`, `handler_error`, …) | `InvalidOperationException("<errorCode>: <message>")`, or only the message when the reply has no code |
| No answer within 10 s | `TimeoutException`. The command may still have run. |
| No session to deliver to (`NoSession`, `NoTarget`, `SendFailed`) | `InvalidOperationException("VirtualDevices '<kind>' command was not delivered to the simulator (outcome=<outcome>).")` |
| The caller cancelled | `OperationCanceledException` |
| No command channel, because the `workloads.command` grant is missing | `InvalidOperationException`; nothing is sent |
| A raw command whose JSON payload is blank, not an object or malformed | `ArgumentException`; nothing is sent |

A rejected or undelivered command is never reported as accepted.

The simulator records a command by merging its payload into the device's state, so every key a command writes is a
state key the parser reads back. The command envelope is `{"sourceId": <target>, "patch": {…}}`, with camelCase keys.

### Health

Health is reported per replica and says which replica holds the session. The plugin asks Reeve who owns the session
at most every 10 seconds and treats an answer older than 30 seconds as unknown. It reports `Healthy` on every replica,
with a text that says the session is on another replica, that no replica has a session, that the owner is unknown, or,
on the owner, how many frames it has ingested. Without a command channel it reports `Degraded`.

### Persistence

When `VIRTUAL_DEVICES_DATA_PATH` is set, the store is saved 2 seconds after the last change and once more on
shutdown. Each save writes a temporary file and moves it into place, and a failed save is logged. On start the
snapshot is restored first, then seed-on-start adds only the demo devices the snapshot does not have, so devices you
changed keep their state.

## Rules for contributors

The repository depends only on the Reeve SDK packages on nuget.org (`Reeve.PluginAbstractions`,
`Reeve.PluginAuthoring`, `Reeve.Contracts`, `Reeve.Adapters.Protocol`, and for tests
`Reeve.Adapters.Protocol.MockGateway` and `Reeve.PluginAuthoring.TestKit`).

Reeve learns of every device from the simulator through the plugin. The demo home's device ids and default states
stay the same from release to release, because end-to-end tests depend on them.

Some names must match between the manifest and the code: `pluginTypeId` `virtual-devices`, `dllAssetName` and the
plugin's `AssemblyName`, the workload id `simulator` and the plugin's `SimulatorWorkloadId`, and port `5179` in the
manifest, the simulator's default `Urls` and the plugin's `SimulatorPort`.

The plugin and the simulator share no assembly. The command verbs, the session metadata keys and the scene-controller
action grammar are written out on both sides and must match.

Canonical tokens are compile-time constants from the SDK, so the plugin carries the values of the SDK it was built
against. When Reeve changes a token, the plugin needs a release built against the new SDK. The tests compile the
plugin and the SDK together and cannot catch this.

The simulator builds with the trim and AOT analyzers as errors. Its HTTP JSON goes through the source-generated
`VirtualJsonContext`, so every type that reaches the simulator's JSON, including each value type stored in a default
state, must be registered there. `WireGoldenTests` fails when one is missing.

## Mapping

One set of tables, `VirtualDevicesCanonicalMaps`, serves discovery and state parsing and is checked against the SDK's
token sets. A vendor value with no canonical mapping is dropped, so no vendor string reaches a descriptor. Commands
use separate outbound tables rather than inverting the inbound ones, because an inbound table can fold several vendor
spellings into one token. Adding a canonical token needs an entry in both.

### Canonical coverage

The mapper, parser and command translator cover every canonical device type: light, switch, outlet, sensor, climate,
cover, lock, fan, smoke and CO detectors, gas detector, valve, siren, humidifier, water heater, vacuum, media player,
alarm control panel, scene controller and camera. A coordinator is recognised at discovery (`software_build_id`,
`network_address`), and its state takes the raw path. A router is any ordinary device, or `Unknown` for one that
reports only link quality.

### Capabilities

A device advertises an optional capability when its vendor state key is present at discovery, or when its features
opt a write-only one in with `{"<key>": {"enabled": true}}`. `{"enabled": false}` always hides it, and
`{"<key>": {"values": […]}}` sets the allowed values of an enum for that device.

`backlight`, `power_on_behavior`, `child_lock` and `indicator_mode` are advertised when their state key is present,
even with a `null` value, which is how a device that has not reported the setting looks. `indicator_mode` takes its
options from `features.indicator_mode.values`.

### Switch and outlet channels

The channel count and labels come from `features.channels.labels`. A device whose state has contiguous `state`,
`state_l2`, `state_l3`, … keys and fewer labels than those channels gets the missing labels ("State", "Channel 2", …)
when it is created, replaced or imported, and keeps the labels it has. A blank label takes a fallback name, unless
`features.channels.unlabelled` is `true`, in which case it stays blank. Channel indices are 0-based in canonical keys
and 1-based in the vendor `state_l{N+1}` keys. A missing channel state reads as off, and state never adds or removes
channels.

### Cameras

A `Camera` reports `stream_state` (`idle`, `streaming`, `unavailable`), `motion`, `motion_detection`,
`privacy_shutter`, `recording`, and the PTZ values `pan` and `tilt` (degrees), `zoom` (percent) and `ptz_preset`
(names from `features.ptz_preset.values`). All are read-only. Reeve fetches one still per camera from the simulator
at `/media/{sourceId}/snapshot.jpg` through the plugin's declared port. The plugin answers no WebRTC offer, so a live
view stays on "connecting", as it does for a camera whose stream is unreachable.

### Vacuum rooms

`features.areas` lists rooms as `{id, name?}`. A room without a name is shown as `Area {id}`. Two rooms with the same
name or id make discovery refuse the device. `state.selected_areas` holds the selected room names (absent means not
reported, empty means the whole home), and `state.current_area` is the room being cleaned.

### Value transforms

Most tokens are the same on both sides. These are not:

| Capability | Simulator value | Canonical value |
|---|---|---|
| `climate.mode` | `off` | `system_off` |
| `climate.runningState` | `off`, `heating`, `cooling` | `idle`, `heat`, `cool` |
| `climate.preset` | `none` | `manual` |
| `climate.childLock` | `LOCK`, `UNLOCK` | `locked`, `unlocked` |
| climate feature switches | `"ON"`, `"OFF"` | `enabled`, `disabled` |
| `cover.state` | `OPEN`, `CLOSE`, `STOP` | lowercase |
| `lock.lockState` | `LOCKED`, `UNLOCKED`, `JAMMED` | lowercase |
| `fan.mode` | `off` | `stopped` |
| `power_on_behavior` | `off`, `on` | `stay_off`, `turn_on` |
| `light.colorTemperature` | mireds | kelvin (`1e6 / mireds`, so the range bounds swap) |
| `outlet` and `sensor` energy | kWh | watt-hours (×1000) |
| `vacuum.command` | `returnToBase` | `return_to_base` |

An unknown or missing `lock.lockState` reads as `unknown`, and an unknown alarm panel state as `disarmed`, because
those canonical fields cannot be empty. An unknown `cover.state` reads as no state.

Values a device can report but not be commanded to have no outbound mapping, so commanding one fails: the lock's
`unknown`, the alarm panel's `pending`, `arming`, `disarming` and `triggered`, climate `dry` and `fan_only`, and fan
`stopped`.

Switches, outlets and covers send on and off as the strings `"ON"` and `"OFF"`, while lights and fans send a JSON
boolean.

### Scene controllers

A scene-controller payload with an `action` becomes a canonical device event (`button.singleClick`, `scene.*`).
A payload without one is a heartbeat and is dropped. Scene controllers never take the state path, so an action is
never stored and replayed. The raw payload serves as the event's identity, so two replicas do not fire it twice.

## Drift and live meters

On every heartbeat, a `drift` device's numeric values take a small random step within a fixed range:

| Keys | Range |
|---|---|
| `temperature` | -10 to 40 |
| `local_temperature` | 5 to 35 |
| `humidity`, `current_humidity` | 20 to 85 |
| `pressure` | 980 to 1040 |
| `co2` | 400 to 1600 |
| `voc` | 0 to 500 |
| `pm1`, `pm25`, `pm10` | 0 to 100, 150 and 200 |
| `noise` | 20 to 85 |
| `illuminance` | 0 to 80000 |
| `uv_index` | 0 to 12 |
| `soil_moisture` | 0 to 100 |
| `power` | 0 to 5000 W |
| `voltage` | 210 to 245 V |
| `current` | 0 to 32 A |

`power`, `illuminance` and `current` move relative to a level and are pulled back towards it, so they do not decay
towards zero over a long run. The level is the value the heartbeat first saw, or a value written since its last beat
by a REST call or a command. The device's metadata keeps the levels under `driftLevels`, so they survive a restart and
a scenario export and import. A device whose metadata is not a JSON object keeps no levels, and its values walk freely.

A `drift` device that reports both `power` (W) and `energy` (kWh) is a live meter:

- Each beat adds the published power times the time since the previous beat to `energy`, rounded to 9 decimals. The
  counter never goes down and continues from the restored value after a restart, without counting the downtime.
- A meter whose `state` is `OFF` publishes 0 W and its counter stops. Switched on again, it returns to its level.
- A meter with `power` and `voltage` publishes `current` as power divided by voltage, to 3 decimals.
- A meter also tagged `mains` publishes at least the summed power of the live meters not tagged `mains`, plus a 50 W
  base load, so its counter always grows faster than theirs together. The demo home's Mains Energy Meter carries the
  tag.

The heartbeat never changes devices without the `drift` tag, so fixtures that set power and energy by hand stay
exact.

## Known limitation

Deleting a device in the simulator does not remove it from Reeve, because the session has no removal frame. The
device stays in Reeve's inventory until it is removed there.

## Testing

`tests/Reeve.Plugins.VirtualDevices.ParityTests` holds the descriptor, parser and command-translator suites and the
session ingest and command tests. `DescriptorParityHelper` builds descriptors the way Reeve does, using only the
public SDK; update it when Reeve's canonical model changes. `tests/Reeve.Plugins.VirtualDevices.Tests` covers the
simulator's store, heartbeat and the notices generator, and `tests/VirtualDevices.App.SessionTests` runs the simulator
against the mock workload gateway and compares its wire output with golden files.
