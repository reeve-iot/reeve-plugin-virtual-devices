# Contributing

## Building

You need the .NET 11 SDK. Every project targets `net11.0`.

```bash
dotnet build ReevePluginVirtualDevices.slnx -c Release
```

The Reeve SDK packages come from nuget.org. Their version is `<ReeveSdkVersion>` in `Directory.Build.props`, and the
TestKit uses the same version.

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
  `minSdkVersion` in `reeve-plugin.json` to the same version, and release again. `PLUGINDEV_VERSION` in the
  workflows moves on its own, with the `Reeve.PluginDev` release the plugin is packed with: `pack` writes the
  manifest's `declared` section, which the Reeve host requires.
- `<EnableDynamicLoading>true</EnableDynamicLoading>` stays on the plugin project. Without it the build emits no
  `.deps.json` and Reeve cannot resolve the plugin's dependencies.

## Pull requests

Open pull requests against `main`. The CI workflow (`.github/workflows/ci.yml`) builds and tests every pull request
and every push to `main` on `linux/amd64` and `linux/arm64` runners, builds the simulator image for both
architectures and packs the plugin without a signature. Add a CHANGELOG entry for user-visible changes.

CodeRabbit reviews a pull request once, when it is opened against `main`. Later pushes are not reviewed automatically:
comment `@coderabbitai review` to review the commits since the last review, or `@coderabbitai full review` to review
the whole change again. Renovate's pull requests are skipped. Its settings live in `.coderabbit.yaml`.

### Which jobs run

The first CI job, `changes`, uses `dorny/paths-filter` to tell which areas a change touches, and every other job waits for it
and runs only when its area changed:

| Output | Jobs | Paths that start it |
|---|---|---|
| `test` | Build and test on both architectures, with the SonarQube Cloud analysis and the OS package notices test | `src/`, `adapters/`, `tests/`, `tools/`, `.github/`, the .NET build files, `.editorconfig` |
| `image` | Build the simulator image on both architectures and pack the plugin | `src/`, `adapters/`, `tools/`, the .NET build files, `LICENSE`, `.dockerignore`, `reeve-plugin.json` |

The pack job consumes the images, so both share one output. A change that touches neither list, such as documentation,
`CHANGELOG.md` or `renovate.json`, runs no job.

A change to `ci.yml` runs every job. So does a run started by hand and every release: the Release workflow calls `ci.yml` on
a tag, which the workflow treats as a full run, and its `ci` job grants the `changes` job the read permissions it needs. A push
to `main` is compared with the last green run on `main`, so an area changed by a run that was replaced or failed is tested by
the next one; with no usable green run every job runs. No ruleset requires a status check. A job skipped by the filter reports success, but a skipped matrix job reports one check
under its unexpanded name, so a required check on a single leg would never be reported.

A job that starts reading a new place, such as a new folder, a root file or a file of another job's area, needs that place in
its list in `ci.yml`. When unsure, add the path: an extra run costs minutes, a missed one lets a break through.

### SonarQube Cloud

The `CI` workflow also uploads a SonarQube Cloud analysis when the `SONAR_TOKEN` secret is present. The project uses the
built-in **Sonar way comprehensive** quality profile, and everything else about the analysis lives in
`.github/sonarqube/SonarQube.Analysis.xml`, which the scanner reads through `/s:`: the coverage settings and the rules
the repository turns off. SonarQube Cloud raises only rules scoped to test code in the test projects.

No method may exceed a cognitive complexity of 15 (S3776). The rule is on in SonarQube Cloud and reports on the pull
request; split the method rather than raising the limit.

| Rule | Why it is off |
|---|---|
| S108 empty block | An empty `catch` of a named exception is the deliberate form here, and the rule asks for a comment, which the code does not carry. Swallowing a generic exception is still caught by S2486. |
| S3267 loop to LINQ | A plain loop is kept where it allocates less; the choice is not a defect. |
| S3358 nested ternary | Style only. |
| S2325 could be static | Duplicates CA1822, which the build already reports. |
| S3265 bitwise on a non-flags enum | External APIs, such as Npgsql's `NpgsqlDbType.Array`, compose values of a non-flags enum by bitwise or; that is their API. |
| S1994 loop counter not in the condition | Flags the `for (var attempt = 1; ; attempt++)` retry form. |
| S3871 exception type not public | Internal exceptions that never leave the assembly are deliberate. |
| S1075 hard-coded path | Flags documented default paths and URIs. |
| S2094 empty class | Flags marker types. |
| S2699 test without an assertion | Tests prove behaviour through awaited signals and shared helpers that the rule does not recognise. |
| S3236 caller information passed explicitly | A guard on a member of an argument passes the argument's name, so `ParamName` names a parameter, as S3928 asks. |
| S6667 exception not passed to the log call | An expected condition, such as a timeout the code waits for or a lost race, is logged as a sentence; its stack trace says nothing. |
| S107 too many parameters | Constructors take their injected dependencies, and internal helpers take the state they work on explicitly. A parameter object made only to lower the count adds a type without making the code clearer. |
| S7679 shell function parameters assigned to locals | shell | Style only; short functions read `$1` directly. |

A rule is turned off here, with its reason in this table, never in the SonarQube Cloud quality profile. A single
finding that is wrong, or one the code keeps on purpose, is marked as a false positive or won't fix in SonarQube Cloud.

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
