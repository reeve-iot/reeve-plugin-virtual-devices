# Contributing

## Building

You need the .NET 11 SDK. Every project targets `net11.0`.

```bash
dotnet build ReevePluginVirtualDevices.slnx -c Release
```

The Reeve SDK packages come from nuget.org. Their version is `<ReeveSdkVersion>` in `Directory.Build.props`, and the
TestKit's is `<ReeveTestKitVersion>`.

To build the simulator image, run Docker with BuildKit from the repository root:

```bash
docker buildx build -f adapters/VirtualDevices.App/Dockerfile --load -t virtual-devices-app:dev .
```

## Testing

```bash
dotnet test tests/Reeve.Plugins.VirtualDevices.ParityTests -c Release
dotnet test tests/Reeve.Plugins.VirtualDevices.Tests -c Release
dotnet test tests/VirtualDevices.App.SessionTests -c Release
sh tools/third-party-notices/test-os-packages.sh
```

The tests need no Docker and no Reeve backend. The session tests run the simulator against the mock workload gateway
from `Reeve.Adapters.Protocol.MockGateway`.

## Things to keep in step

- The demo home in `adapters/VirtualDevices.App/Services/VirtualDeviceSeeds.cs` keeps its device ids and default
  states from release to release. End-to-end tests and saved fixtures rely on them, and `SeedGoldenTests` fails when
  they change.
- The plugin and the simulator share no assembly. The command verbs, the session metadata keys and the scene
  controller action grammar are written out on both sides and must match.
- `reeve-plugin.json` and the code agree on four names: `pluginTypeId` `virtual-devices`, `dllAssetName` equal to the
  plugin's `AssemblyName`, the workload id `simulator` (the plugin's `SimulatorWorkloadId`) and port `5179` (the
  simulator's default `Urls` and the plugin's `SimulatorPort`).
- Canonical tokens from the SDK are compiled into the plugin. When you move `ReeveSdkVersion`, set
  `minBackendVersion` in `reeve-plugin.json` to the same version, and release again. `PLUGINDEV_VERSION` in the
  workflows moves on its own, with the `Reeve.PluginDev` release the plugin is packed with: `pack` writes the
  manifest's `declared` section, which Reeve 1.3.0 and later require.
- `<EnableDynamicLoading>true</EnableDynamicLoading>` stays on the plugin project. Without it the build emits no
  `.deps.json` and Reeve cannot resolve the plugin's dependencies.

## Pull requests

Open pull requests against `main`. The CI workflow (`.github/workflows/ci.yml`) builds and tests every pull request
and every push to `main` on `linux/amd64` and `linux/arm64` runners, builds the simulator image for both
architectures and packs the plugin without a signature. Add a CHANGELOG entry for user-visible changes.

Renovate keeps NuGet packages, the Dockerfile base images and GitHub Actions up to date. The Reeve SDK version and
.NET major versions are bumped by hand.

## Releasing

1. Move the changes under a new version heading in `CHANGELOG.md`.
2. Merge to `main`, then push the tag `vX.Y.Z`. The tag sets the version of both artefacts.

The Release workflow (`.github/workflows/release.yml`) runs CI and, at the same time, builds the simulator image
natively on an amd64 and an arm64 runner. `tools/image-index.sh` joins the two images into an OCI image index, and the
workflow packs the plugin with `reeve-plugindev pack`, stamping the index digest into the manifest and signing the
build with the `REEVE_PLUGIN_SIGNING_KEY` secret of the GitHub Environment `release`, which the build job runs in,
under the `reeve` signer label. The secret must hold the Reeve
publisher key; the workflow checks its public half. Only when CI and the build have both passed does it push each
architecture's image by digest and the index as
`ghcr.io/reeve-iot/reeve-plugin-virtual-devices/virtual-devices-app:X.Y.Z`, so the registry holds no
per-architecture tags, then the plugin to `ghcr.io/reeve-iot/reeve-plugin-virtual-devices:X.Y.Z`, and then create
the GitHub Release with that version's `CHANGELOG.md` section as its notes. The plugin and the image always share a version. A version that is already on
ghcr is not pushed again, so do not move a published tag; to correct a bad release, publish the next version.

The signing key is an environment secret only, with no repository-level copy. A maintainer creates the `release`
environment once, with the secret and a deployment rule that admits only release tags (`v*`), as a tag rule rather than
a branch rule, so no other workflow or branch can read the key.
