# Operations

Virtual Devices is a test and demo tool. Do not install it on a home you rely on.

## Requirements

- A Reeve host with Reeve SDK 1.13.0 support. Reeve refuses to install a release whose `minSdkVersion` is above its own
  SDK version or in another major version, unless the operator has set compatibility enforcement to `Warn`.
- A workload provider on the Reeve backend (Docker or Kubernetes) that can run a `linux/amd64` or `linux/arm64`
  container and apply `privileges.fsGroup`. Installing the plugin asks the operator to approve that privilege.
- Access to `ghcr.io`: the backend pulls the plugin artifact and the workload provider pulls the simulator image.
- To build from source: the .NET 11 SDK, and Docker with BuildKit for the image.

## Installation

Install **Virtual Devices** from the plugin marketplace in Reeve, or let first-run onboarding install it when you
enable demo content. Reeve pulls the plugin, loads it and deploys the simulator as the plugin's `simulator` workload.
The plugin then discovers the simulator's devices.

Each release publishes two artefacts under the same version:

- The plugin, `ghcr.io/reeve-iot/reeve-plugin-virtual-devices:<version>`, an OCI artifact built by
  `reeve-plugindev pack` and signed with the Reeve publisher key (signer label `reeve`), which Reeve trusts out of the
  box. The layer leaves out the assemblies Reeve provides to plugins (`Reeve.PluginAbstractions`,
  `ReeveWorkflow.Abstractions`, `Reeve.Contracts`, `Reeve.Adapters.Protocol`,
  `Microsoft.Extensions.Logging.Abstractions`).
- The simulator image, `ghcr.io/reeve-iot/reeve-plugin-virtual-devices/virtual-devices-app:<version>`, a
  multi-architecture index for `linux/amd64` and `linux/arm64`. The plugin manifest pins the index by digest.

Each artefact carries a generated third-party notices file: `/app/THIRD-PARTY-NOTICES.md` in the image and
`net11.0/THIRD-PARTY-NOTICES.md` in the plugin layer. See [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md).

The simulator's web UI and REST API listen on port 5179 of the workload. Reeve reaches it inside the cluster or the
Docker network; to open the UI yourself, forward that port, for example with `kubectl port-forward` on Kubernetes.

To build the image yourself, run from the repository root:

```bash
docker buildx build -f adapters/VirtualDevices.App/Dockerfile --load -t virtual-devices-app:dev .
```

To run the simulator alone, with no Reeve:

```bash
dotnet run --project adapters/VirtualDevices.App
```

## Configuration

The plugin itself has no settings. It asks for exactly two permissions, `workloads.deploy` and `workloads.command`.

### Workload parameter

| Parameter | Type | Default | Effect |
|---|---|---|---|
| `seedOnStart` | boolean | `false` | Adds the demo home's devices on start, keeping any device already in the store. Sets `VIRTUAL_DEVICES_SEED_ON_START`. |

### Simulator environment

| Variable | Default | Effect |
|---|---|---|
| `Urls` | `http://localhost:5179` (the manifest sets `http://+:5179`) | Listen address. |
| `VIRTUAL_DEVICES_DATA_PATH` | unset | Path of the JSON snapshot of the store. Unset turns persistence off. The manifest sets `/data/devices.json`. |
| `VIRTUAL_DEVICES_SEED_ON_START` | `false` | `true` or `1` adds the demo home's devices on start. |
| `VIRTUAL_DEVICES_HEARTBEAT_SECONDS` | `60` | Heartbeat interval. `0` or a negative value turns the heartbeat off; a value that is not an integer means 60. |
| `VIRTUAL_DEVICES_API_KEY` | unset | Requires an `X-Api-Key` header with this value on every request except `/`; others get `401`. See [API key](#api-key). |
| `VIRTUAL_DEVICES_ALLOWED_ORIGINS` | unset | Origins, such as `https://tools.example`, separated by commas, that may call the API from a browser. See [Browser access](#browser-access). |
| `AllowedHosts` | unset (any host) | ASP.NET host filtering: semicolon-separated host names the simulator answers to. Set it, for example to `localhost`, to block DNS rebinding when you run the simulator on your own machine. |
| `REEVE_GATEWAY_URL`, `REEVE_WORKLOAD_TOKEN`, `REEVE_SPEC_HASH`, `REEVE_INSTANCE_ID` | set by Reeve | A non-blank gateway URL makes the simulator open the workload session. |

### Workload

| Item | Value |
|---|---|
| Workload id and kind | `simulator`, `service` |
| Port | `5179/tcp` (web UI and REST API) |
| Health | `adapter-session`, heartbeat every 30 s |
| Volume | `data`, 1 Gi, `rwo`, mounted at `/data`, criticality `recoverable` |
| Privileges | `fsGroup: 1654` |
| Platform | `linux/amd64`, `linux/arm64` |

The image runs as uid 1654, and `fsGroup: 1654` makes `/data` writable for it.

### Browser access

A change (`POST`, `PUT`, `PATCH`, `DELETE`) that a browser sends from another page answers `403`: the browser marks it
with `Sec-Fetch-Site: cross-site` or `same-site`, or, in a browser too old to send that header, with an `Origin` that
is not the simulator's own. No answer carries a CORS grant, and every answer forbids framing, so another site can
neither read the API nor load the web UI in a frame. Clients that are not browsers, such as curl, scripts and Reeve,
send neither header and are not affected. To drive the simulator from a web tool on another origin, list that origin in
`VIRTUAL_DEVICES_ALLOWED_ORIGINS`; the simulator then grants it CORS and accepts its changes. A value that is not an
`http` or `https` origin stops the simulator at start.

The web UI works in current browsers from any address. Behind a reverse proxy that changes the `Host` header, a browser
that does not send `Sec-Fetch-Site` (Safari before 16.4, for example) gets `403` on changes, because its `Origin` no
longer matches.

### Limits

| Limit | Value | Answer when exceeded |
|---|---|---|
| Request body | 4 MiB | `413` |
| One device, as JSON | 64 KiB | `413` to the request, and a failed command to Reeve; the device keeps its previous value. A scenario import changes nothing. A device above it in the snapshot file is skipped on start. |
| Events buffered for one `/api/events` client | 256 | The oldest are dropped. The web UI reloads the whole list on every event, so it loses nothing. |

The device limit keeps every device within the gateway's 1 MiB frame, so one large device cannot stop the snapshot that
carries all the others to Reeve.

### API key

The simulator has no authentication by default. The API key exists
for a standalone simulator driven by scripts. When it is set, the built-in web UI stops working, because the page sends
no key, and so do camera stills, which Reeve fetches without one. Reeve's demo content seeder sends the key only when
the backend has `VIRTUAL_DEVICES_API_KEY` set as well. The manifest never sets it.

## HTTP API

The simulator serves its web UI at `/` and a REST API under `/api`. Devices are addressed by `sourceId`; an unknown
id answers `404`.

| Endpoint | Body | Answer |
|---|---|---|
| `GET /api/devices` | | `200` with every device |
| `GET /api/devices/{sourceId}` | | `200` with the device |
| `POST /api/devices` | a device (below) | `201` with the device; `409` when the `sourceId` is taken |
| `PUT /api/devices/{sourceId}` | a device | `200`; replaces the whole device |
| `DELETE /api/devices/{sourceId}` | | `204` |
| `PATCH /api/devices/{sourceId}/state` | a state object, or `{"state": {…}}` | `200`; merges the keys into the state, `400` when not an object |
| `PATCH /api/devices/{sourceId}/availability` | `{"online": true}` | `200` |
| `POST /api/devices/{sourceId}/commands` | `{"commandName": "set", "payloadJson": {…}, "clientId": "…"}` | `202`; merges the payload into the state and records the command |
| `POST /api/devices/{sourceId}/actions` | `{"action": "1_single"}` | `202`; fires a scene-controller event once, never stored. `400` when the action is blank |
| `POST /api/seed` | | `200`; adds the demo home's devices that are missing |
| `POST /api/reset` | | `200`; empties the store. `?seed=true` then loads the demo home |
| `GET /api/scenarios/export` | | `200` with `{"devices": […]}` |
| `POST /api/scenarios/import` | `{"devices": […]}` | `200`; replaces the whole store. `400` without a `devices` array; on any error the store is left as it was |
| `GET /api/events` | | Server-Sent Events stream of device changes |
| `GET /media/{sourceId}/snapshot.jpg` | | The camera still; `404` for a device that is not a camera, `503` while the camera is offline |

A device body has `deviceType` (required, for example `Light`, `Outlet`, `Sensor`, `Camera`; a body without it answers
`500`) and optionally `sourceId` (generated when left out), `friendlyName`, `online` (default `true`), `state`,
`features`, `room`, `tags` and `metadata`. Without `state` a device gets the default state of its type.

```bash
curl -X POST http://localhost:5179/api/devices -H 'Content-Type: application/json' \
  -d '{"sourceId":"desk-plug","friendlyName":"Desk Plug","deviceType":"Outlet","tags":["drift"],
       "state":{"state":"ON","power":60,"energy":0,"voltage":230}}'
curl -X PATCH http://localhost:5179/api/devices/desk-plug/state -H 'Content-Type: application/json' \
  -d '{"power":120}'
```

Every change is published to Reeve and saved to the snapshot. Devices removed by a delete, an import or a reset stay
in Reeve; see [Removing devices](#removing-devices).

## Behaviour

### Persistence

With a data path, the store is saved to disk 2 seconds after the last change, written atomically, and restored on
start before seed-on-start runs. If the volume is lost, the simulator starts empty, or with the demo home when
`seedOnStart` is on; devices you created or changed are gone. After `POST /api/reset` the saved store is empty, and
with `seedOnStart` on the next start seeds the demo home again.

### The demo home

The demo home has 44 devices in nine rooms: lights, switches, outlets, a mains energy meter, sensors, climate devices,
covers, a lock, fans, detectors, valves, a siren, humidifiers, a water heater, a vacuum, media players, an alarm panel
and a scene controller. It has no camera; create one in the web UI or with `POST /api/devices`.

### Drift, silent devices and live meters

On every heartbeat the simulator re-publishes the state of each online device. A device tagged `silent`, or offline,
is skipped, so a silent sensor eventually shows as not reporting in Reeve. A device tagged `drift` also gets small
random changes to its numeric values; the keys and ranges are listed in the
[architecture](../architecture/README.md#drift-and-live-meters).

A `drift` device with `power` and `energy` is a live meter: its energy counter grows by power times the elapsed time,
which gives Reeve's energy history, "Used today" and tariff previews data to show. An outlet switched `OFF` reads 0 W
and its counter stops. A meter also tagged `mains` always reads at least the other live meters' power plus a base
load. To give the tag to another meter, `PUT /api/devices/{sourceId}` the meter with `mains` added to its tags. A PUT
replaces the whole device, so send its current state and metadata with it.

A `drift` device keeps its drift levels in its metadata under `driftLevels`; leave that key alone. To change a meter's
level, patch `power` to the value you want.

### Starting over

Empty the simulator before you wipe Reeve's database. The simulator sends its whole store on every session reconnect,
so a store left from the previous run arrives in the new database.

### Removing devices

Deleting a device in the simulator does not remove it from Reeve, because the session has no removal frame. Remove it
in Reeve as well. The web UI's Delete button says so.

## Upgrade

Install the new plugin version. Reeve replaces the plugin and redeploys the simulator at the new image digest, and the
`data` volume is kept. When a release raises `minSdkVersion`, upgrade Reeve first.

## Backup

The `data` volume holds only the simulator's device store. The demo home can always be seeded again. To keep devices
you created, export them with `GET /api/scenarios/export` and import them later with `POST /api/scenarios/import`.

## Troubleshooting

See the [FAQ](../faq.md).
