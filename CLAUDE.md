# CLAUDE.md

This file guides Claude Code and contributors working in this repository. [README.md](README.md) introduces the plugin,
[CONTRIBUTING.md](CONTRIBUTING.md) covers building, testing, pull requests and releases, and
[docs/README.md](docs/README.md) indexes the documentation.

## What this repository is

The Virtual Devices integration for Reeve, built and released independently of the platform
([reeve-iot/reeve](https://github.com/reeve-iot/reeve)) as two artefacts under one version: an in-process plugin DLL
that turns the simulator's mock devices into ordinary smart devices, and the simulator, an ASP.NET service shipped as a
container image, for local testing and end-to-end flows rather than production. The simulator opens a workload-gateway
session outward; the plugin never opens a connection to it. It compiles against the published Reeve SDK packages, never
the platform source tree; a cross-repository problem is fixed by releasing a package or raising a minimum version.

## Build and test

```bash
dotnet build ReevePluginVirtualDevices.slnx -c Release
dotnet test tests/Reeve.Plugins.VirtualDevices.ParityTests -c Release
dotnet test tests/Reeve.Plugins.VirtualDevices.Tests -c Release
dotnet test tests/VirtualDevices.App.SessionTests -c Release
dotnet run --project adapters/VirtualDevices.App
```

The last command runs the simulator alone, with no backend. The tests need no Docker. Run what your change can reach,
not every suite. The image command is in [CONTRIBUTING.md](CONTRIBUTING.md#building).

## Rules to read before changing code

[CONTRIBUTING.md](CONTRIBUTING.md#things-to-keep-in-step) lists what has to stay in step and
[docs/architecture/README.md](docs/architecture/README.md#rules-for-contributors) holds the rules. The plugin and the
simulator share no assembly: command verbs, session metadata keys and the scene-controller action grammar are written
out on both sides and change together. The demo home keeps its device ids and default states across releases.

`<ReeveSdkVersion>` in `Directory.Build.props` is the single SDK pin. Canonical tokens are compile-time constants, so a
plugin built against an older SDK ships literals the host may no longer accept and its devices fail while health reads
fine; no test here catches it. Move the pin as the contributing guide describes and release again.

## Engineering principles

Refuse rare cases instead of building mechanisms for them. The code does not have to survive every misuse: whoever
sets out to break an installation will manage it, and what matters is that the damage is noticed early and named in
plain words. Before adding a fallback, recovery path, retry, second check, compatibility shim or tolerant reader, ask
how often the case really occurs. If it is extremely rare, or only hand-crafted input reaches it, detect it, refuse it
with a clear error that says what the operator can do, and document the refusal. Stopping is a valid outcome; the
system does not have to recover from everything. When the choice is between a cheap detection with a refusal and heavy
machinery or a hopeful rescue, choose the refusal.

Source code carries no comments. Do not add any, including the explanatory comments a generated change tends to carry:
names, types and tests carry the meaning, and the documentation carries what code cannot show. The exceptions are tool
and compiler directives, doc comments on the public API of published packages, and licence headers of vendored files.

When review finds a serious defect, fix its cause and every other place that relies on the same assumption, not only the
line that showed it. When a plan disagrees with the code, the code wins.

Never claim a build or a test passed without the output that shows it. If you could not run something, say so.

## Tests

A test proves behaviour, never a value: assert what the code does, not that a constant holds its literal or that a file
contains a line. Never write a test that reads source or project files and matches a pattern. No fixed sleeps and no
wall-clock assertions; use fake time or an awaited signal. Tests use xUnit v3 and AwesomeAssertions, and the session
tests run the simulator against the mock workload gateway from `Reeve.Adapters.Protocol.MockGateway`.

## Documentation

Update the documentation a change affects in the same pull request. Describe the system as it is now, without history.
Use no internal hostnames, private addresses, home paths or credentials, in docs or anywhere else in a diff. Do not
commit plans, task lists, notes or scratch files.

## Pull requests

Open a pull request against `main` when the branch is finished and its tests pass. Use Conventional Commits and push
follow-up commits rather than force-pushing during review. Leave the Claude Code session link out of pull request
descriptions, comments and reviews, and end a description written by Claude with:

`🤖 Generated with [Claude Code](https://claude.com/claude-code)`
