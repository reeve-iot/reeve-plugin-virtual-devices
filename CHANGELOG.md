# Changelog

All notable changes to this project are documented in this file. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/).
The plugin and the simulator image are released together under one version.

## [Unreleased]

## [1.5.0] - 2026-12-23

### Changed

- Built on Reeve SDK 1.14.1 and packed with `reeve-plugindev` 1.14.1. It needs a Reeve host with SDK 1.14.1 support.

## [1.4.0] - 2026-12-23

### Changed

- Built on Reeve SDK 1.13.0 and packed with `reeve-plugindev` 1.13.0. It needs a Reeve host with SDK 1.13.0 support.

### Fixed

- The simulator reconnects sooner after the Reeve backend it was connected to is lost. It gives up a connection attempt
  after 5 seconds, and drops a session on which Reeve sends nothing for 60 seconds.

## [1.3.0] - 2026-12-15

Built on Reeve SDK 1.9.0 and packed with `reeve-plugindev` 1.9.0. It needs a Reeve host with SDK 1.9.0 support.

### Changed

- Built on Reeve SDK 1.9.0 and packed with `reeve-plugindev` 1.9.0. It needs a Reeve host with SDK 1.9.0 support.
- The simulator's session worker, heartbeat and snapshot loader and the plugin's command translator are split into
  smaller methods so that none exceeds the cognitive complexity limit of 15, which SonarQube Cloud reports on the pull
  request. Behaviour does not change.

## [1.2.2] - 2026-12-10

### Changed

- The plugin's command and ingest members name their cancellation token as the SDK interfaces do, and the simulator
  image sets up its notices and data directory in one instruction. Behaviour does not change.

## [1.2.1] - 2026-12-10

Built on Reeve SDK 1.4.0 and packed with `reeve-plugindev` 1.4.0. It needs a Reeve host with SDK 1.4.0 support.

### Changed

- The plugin's device mapper and the simulator's seeds and store are reworked internally to meet the Sonar way
  comprehensive quality profile. Behaviour does not change: the demo home keeps its device ids and states, and every
  device maps to the same features as in 1.2.0.

## [1.2.0] - 2026-12-08

Built on Reeve SDK 1.4.0 and packed with `reeve-plugindev` 1.4.0. It needs a Reeve host with SDK 1.4.0 support.

### Changed

- The manifest declares `minSdkVersion` 1.4.0 in place of `minBackendVersion`.
- The release is signed with the new ML-DSA-65 publisher key, which a host that adopts SDK 1.4.0 verifies in place of
  the previous Ed25519 key.
- The Release workflow refuses a packed manifest whose `minSdkVersion` differs from the committed one.

## [1.1.1] - 2026-12-06

Built against the Reeve 1.1.0 SDK. It needs Reeve 1.1.0 or later.

### Changed

- The release is packed with `reeve-plugindev` 1.3.0, and its manifest carries the `declared` section the
  Reeve 1.3.0 platform requires to register a native plugin.

## [1.1.0] - 2026-12-01

Built against the Reeve 1.1.0 SDK. It needs Reeve 1.1.0 or later.

### Security

- The release is signed with `reeve-plugindev` 1.1.0, whose signature covers every file of the build
  (`reeve-build-v1`), not only the plugin DLL. Reeve 1.1.0 treats a multi-file build signed over the DLL alone as
  unsigned.

- The simulator no longer accepts cross-origin requests from any site. A change that a browser sends from another site
  answers `403`, no answer carries a CORS grant, and every answer forbids framing. A web page open in a browser that
  can reach the simulator can no longer change or read its devices, except through DNS rebinding, which `AllowedHosts`
  blocks. Origins that need browser access can be listed in `VIRTUAL_DEVICES_ALLOWED_ORIGINS`.
- The web UI escapes device names, ids, states and recorded commands, so a device value can no longer run script in
  the page.
- A device is limited to 64 KiB of JSON. One larger device used to stop every snapshot to Reeve, for good once it was
  saved. A request body larger than 4 MiB answers `413`, and an event-stream client that stops reading keeps at most
  256 events.
- The API key is compared in constant time.
- The plugin refuses a vacuum with more than 256 areas and checks areas in linear time, so a discovery frame can no
  longer keep the Reeve host busy for seconds.
- The release workflow installs `reeve-plugindev` and downloads the plugin's packages in a step that has no access to
  the signing key, and no workflow keeps the checkout token.

### Fixed

- Firing a scene-controller action from the web UI no longer logs a JSON error in the browser.
- A scenario import that fails no longer empties the store first, and one without a `devices` array answers `400`
  instead of `500`.
- A device in the snapshot file that cannot be restored is skipped with a warning; before, it stopped the simulator
  from starting.

### Changed

- The Reeve SDK packages (`Reeve.PluginAbstractions`, `Reeve.PluginAuthoring`, `Reeve.Contracts`,
  `Reeve.Adapters.Protocol`, `Reeve.Adapters.Protocol.MockGateway`) and `reeve-plugindev` move to 1.1.0, and
  `minBackendVersion` to 1.1.0. The TestKit stays at 1.0.0, its newest release.
- The simulator image's base images are named directly in the Dockerfile, and Renovate is set to pin them and the
  GitHub Actions to digests.

## [1.0.1] - 2026-11-29

### Added

- The simulator image is published for `linux/arm64` as well as `linux/amd64`, as one multi-architecture index.

## [1.0.0] - 2026-11-28

First release, built against the Reeve 1.0.0 SDK. It needs Reeve 1.0.0 or later.

### Added

- The Virtual Devices plugin, published as a signed OCI artifact at `ghcr.io/reeve-iot/reeve-plugin-virtual-devices`.
- The simulator image `ghcr.io/reeve-iot/reeve-plugin-virtual-devices/virtual-devices-app`, deployed by Reeve as the
  plugin's `simulator` workload.
- A demo home of 44 devices with live energy counters and drifting sensor values.
- A web UI and REST API for creating, changing and scripting devices of every canonical type, including cameras that
  serve a still image.

[1.4.0]: https://github.com/reeve-iot/reeve-plugin-virtual-devices/releases/tag/v1.4.0
[1.3.0]: https://github.com/reeve-iot/reeve-plugin-virtual-devices/releases/tag/v1.3.0
[1.2.2]: https://github.com/reeve-iot/reeve-plugin-virtual-devices/releases/tag/v1.2.2
[1.2.1]: https://github.com/reeve-iot/reeve-plugin-virtual-devices/releases/tag/v1.2.1
[1.2.0]: https://github.com/reeve-iot/reeve-plugin-virtual-devices/releases/tag/v1.2.0
[1.1.1]: https://github.com/reeve-iot/reeve-plugin-virtual-devices/releases/tag/v1.1.1
[1.1.0]: https://github.com/reeve-iot/reeve-plugin-virtual-devices/releases/tag/v1.1.0
[1.0.1]: https://github.com/reeve-iot/reeve-plugin-virtual-devices/releases/tag/v1.0.1
[1.0.0]: https://github.com/reeve-iot/reeve-plugin-virtual-devices/releases/tag/v1.0.0
