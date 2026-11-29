# Changelog

All notable changes to this project are documented in this file. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/).
The plugin and the simulator image are released together under one version.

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

[1.0.1]: https://github.com/reeve-iot/reeve-plugin-virtual-devices/releases/tag/v1.0.1
[1.0.0]: https://github.com/reeve-iot/reeve-plugin-virtual-devices/releases/tag/v1.0.0
