# Reeve Virtual Devices

A [Reeve](https://github.com/reeve-iot/reeve) plugin that fills a home with simulated smart devices, so you can try
dashboards, scenes and automations, or run end-to-end tests, without any hardware.

Documentation and the product overview: [reeve-iot.dev](https://reeve-iot.dev).

> Virtual Devices is a test and demo tool. Do not install it on a home you rely on.

It has two parts:

| Part | What it is |
|---|---|
| `src/Reeve.Plugins.VirtualDevices` | The plugin. Reeve loads it in-process. It turns the simulated devices into ordinary Reeve devices and sends commands back to them. Published as an OCI artifact. |
| `adapters/VirtualDevices.App` | The simulator. An ASP.NET service in a container image that holds the devices and serves a small web UI, a REST API and an event stream on port `5179`. Reeve deploys it as a workload when the plugin is installed. |

## How it works

The plugin never connects to the simulator. When Reeve deploys the simulator it passes it a gateway URL, and the
simulator opens a workload session back to Reeve. Device discovery and state travel over that session to the plugin,
and commands travel back the other way. The plugin asks only for the `workloads.deploy` and `workloads.command`
permissions and makes no outbound HTTP requests.

```text
 Reeve backend                          Simulator (VirtualDevices.App)
 ┌──────────────────────────┐           ┌───────────────────────────────┐
 │ plugin host              │           │ simulated devices, demo home  │
 │  └ Reeve.Plugins.        │           │ drift, heartbeat, persistence │
 │    VirtualDevices        │           │ REST + SSE + web UI :5179     │
 │ workload provider ───────┼─ deploys ─►                               │
 │ workload gateway ◄───────┼─ session (opened by the simulator) ───────┤
 └──────────────────────────┘           └───────────────────────────────┘
```

Without a gateway URL the simulator runs on its own and serves only its REST API and web UI.

## Requirements

- A Reeve host with Reeve SDK 1.13.0 support.
- A workload provider on the Reeve backend (Docker or Kubernetes) that can run a `linux/amd64` or `linux/arm64`
  container.

## Installation

Install **Virtual Devices** from the plugin marketplace in Reeve. Reeve's first-run onboarding can also install it
for you when you choose to enable demo content.

To add the repository by hand, use the OCI reference `ghcr.io/reeve-iot/reeve-plugin-virtual-devices`. The
simulator image is `ghcr.io/reeve-iot/reeve-plugin-virtual-devices/virtual-devices-app`; the plugin manifest pins it
by digest, so you never deploy it yourself.

The install asks you to approve the workload's `fsGroup` privilege, which gives the simulator write access to its
data volume. Turn on the `seedOnStart` parameter to start with the demo home.

## Running the simulator on its own

With the .NET 11 SDK:

```bash
dotnet run --project adapters/VirtualDevices.App
```

Open `http://localhost:5179` for the web UI, or call the REST API under `/api`. `POST /api/seed` loads the demo home.

## Documentation

- [Operations](docs/operations/README.md): installation, configuration, the simulator's HTTP API, upgrades.
- [Architecture](docs/architecture/README.md): how the plugin and the simulator work.
- [FAQ](docs/faq.md): known problems and common questions.
- [Contributing](CONTRIBUTING.md): building, testing and releasing.

## Licence

MIT, see [LICENSE](LICENSE). The released artefacts carry the notices of the third-party packages they ship, see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
