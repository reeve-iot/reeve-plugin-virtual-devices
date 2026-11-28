# FAQ

## Problems

### A deleted device is still listed in Reeve

Cause: the workload session has no removal frame. Deleting a device in the simulator, through the REST API or the web
UI, removes it only from the simulator.

Fix: remove the device in Reeve as well.

### A sensor shows as not reporting in Reeve

Cause: Reeve flags a sensor or presence device that has been silent for longer than its reporting window. The
simulator re-publishes state only on its heartbeat. A device tagged `silent` is never re-published, an offline device
is skipped, and `VIRTUAL_DEVICES_HEARTBEAT_SECONDS=0` turns the heartbeat off for every device.

Fix: remove the `silent` tag, bring the device online, or set a heartbeat interval above zero.

### A virtual meter's energy stays flat

Cause: only a device tagged `drift` is a live meter whose counter grows. A device without the tag keeps the state it
was given. A switched-off outlet and a meter at 0 W hold their counter too, and an offline or `silent` device is
skipped.

Fix: tag the meter `drift`, give it a `power` above zero and an `energy` key, and keep it online and switched on.

### A device created offline has no state

Cause: a frame with `online: false` marks the device unavailable and writes no state, because Reeve treats a state
update as a sign that the device is online.

Fix: create the device online, then set it offline, so it keeps a last known state.

### A camera's live view stays on "connecting"

Cause: the simulator serves only a still image. The plugin answers no WebRTC offer, which is how a camera with an
unreachable stream looks.

Fix: none. If the still is missing too, check that `VIRTUAL_DEVICES_API_KEY` is unset (Reeve fetches
`/media/{sourceId}/snapshot.jpg` without an `X-Api-Key` header) and that the camera is online (the still answers `503`
while it is offline).

### Commanding `unknown`, `pending` or another report-only value fails

Cause: values a device can report but not be commanded to have no command mapping: the lock's `unknown`, the alarm
panel's `pending`, `arming`, `disarming` and `triggered`, climate `dry` and `fan_only`, and fan `stopped`.

Fix: command a value the device accepts.

### A command fails with "was not delivered to the simulator"

Cause: the simulator workload is not running, or its session to Reeve is not connected.

Fix: check the simulator workload's health in Reeve and its container logs.

### A command times out but the device changed

Cause: the plugin waits 10 seconds for the simulator's answer, and the command can still run after that.

Fix: read the device's state before you retry.

### Every mapped device fails after a Reeve upgrade

Cause: the plugin was built against a Reeve SDK version other than the one Reeve runs. Canonical tokens are compiled into the plugin, Reeve checks
them when the plugin's mapping tables load, and a value Reeve does not accept takes every mapped device down while the
plugin's health can still read as healthy.

Fix: install the plugin release built for your Reeve version. To build one yourself, set `ReeveSdkVersion` in
`Directory.Build.props`, `minBackendVersion` in `reeve-plugin.json` and `PLUGINDEV_VERSION` in the workflows to your
Reeve version, and release.

### A device shows old data after the simulator restarts

Cause: the simulator restores its saved store on start, and the saved state wins over the demo home's defaults for the
devices you changed.

Fix: `POST /api/reset` (or delete the data volume) before restarting. Empty the simulator before you wipe Reeve's
database, because the store is sent again on every session reconnect.

### The container fails to start with a permission error on /data

Cause: the volume is owned by root (a PVC, or a Docker volume created by a container running as root) and the image
runs as uid 1654.

Fix: make sure the install granted `privileges.fsGroup: 1654`, which gives the volume to that group.

## Questions

### Is this safe to run on a real installation?

No. It is a test and demo tool. Its HTTP API has no authentication by default.

### Why does the plugin have no settings?

Everything travels over the workload session, so there is nothing to configure. The simulator is configured through
the workload parameter `seedOnStart` and its environment.

### Why is there no Helm chart?

The manifest's workload spec is the whole deployment. Reeve deploys the simulator from it.

### Can I run the simulator without Reeve?

Yes. Without a gateway URL it serves only its REST API and web UI: `dotnet run --project adapters/VirtualDevices.App`.

### Why do device ids and default states never change?

End-to-end tests and saved fixtures depend on the demo home's ids and default states.
