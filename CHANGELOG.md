# Changelog

All notable changes to this project are documented in this file. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/).
The plugin and the simulator image are released together under one version.

## [1.1.0] - 2026-12-01

### Security

- The simulator no longer accepts cross-origin requests from any site. A change that a browser sends from another site
  answers `403`, and no answer carries a CORS grant, so a web page open in a browser that can reach the simulator can
  no longer change or read its devices. Origins that need browser access can be listed in
  `VIRTUAL_DEVICES_ALLOWED_ORIGINS`.
- The web UI escapes device names, ids, states and recorded commands, so a device value can no longer run script in
  the page.
- The API key is compared in constant time.
- A request body larger than 1 MiB answers `413`, and an event-stream client that stops reading keeps at most 256
  events instead of growing the simulator's memory.

### Fixed

- Firing a scene-controller action from the web UI no longer logs a JSON error in the browser.

### Changed

- The simulator image's base images are named directly in the Dockerfile, so Renovate can pin them by digest, and
  Renovate pins GitHub Actions to commit digests.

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

[1.1.0]: https://github.com/reeve-iot/reeve-plugin-virtual-devices/releases/tag/v1.1.0
[1.0.1]: https://github.com/reeve-iot/reeve-plugin-virtual-devices/releases/tag/v1.0.1
[1.0.0]: https://github.com/reeve-iot/reeve-plugin-virtual-devices/releases/tag/v1.0.0
