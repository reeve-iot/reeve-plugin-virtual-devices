# Security policy

Virtual Devices is a test and demo tool. Its simulator has no authentication by default, so anything on the network
that can reach its port can read and change its devices. Do not run it on a network you do not trust. The simulator
refuses changes that a browser sends from another site and grants no cross-origin reads, unless the origin is listed in
`VIRTUAL_DEVICES_ALLOWED_ORIGINS`. It does not check the `Host` header unless you set `AllowedHosts`, so a page that
uses DNS rebinding can still reach a simulator on your own machine.

## Reporting a vulnerability

Report privately through GitHub private vulnerability reporting: use **Report a vulnerability** on this repository's
**Security** tab. Do not open a public issue or pull request.

Include the affected version, the steps to reproduce the problem, and what an attacker gains. A problem in Reeve
itself belongs in the [Reeve repository](https://github.com/reeve-iot/reeve/security).

## Supported versions

Security fixes go into the newest release.
