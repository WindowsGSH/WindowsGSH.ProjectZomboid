# Project Zomboid Dedicated Server

[![WindowsGSH](.github/assets/windowsgsh-badge.svg)](https://windowsgsh.com)
[![Status](https://img.shields.io/badge/status-needs_live_test-F59E0B)](#status)
[![Module version](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fraw.githubusercontent.com%2FWindowsGSH%2FWindowsGSH.ProjectZomboid%2Fmain%2FProjectZomboid.mod%2Fmodule.json&query=%24.version&prefix=v&label=module&color=0F766E)](ProjectZomboid.mod/module.json)
[![Requires WindowsGSH](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fraw.githubusercontent.com%2FWindowsGSH%2FWindowsGSH.ProjectZomboid%2Fmain%2FProjectZomboid.mod%2Fmodule.json%3Fbadge%3Dminimum&query=%24.minimumWindowsGshVersion&prefix=v&label=requires%20WindowsGSH&color=2563EB)](ProjectZomboid.mod/module.json)
[![Licence](https://img.shields.io/badge/licence-MIT-64748B)](LICENSE.md)

This module installs, configures, starts, imports, and backs up Project Zomboid dedicated servers.

## Status
**NEEDS LIVE TEST.** Static host loading, paths, configuration, and import contracts pass. Stable Build 41 and unstable Build 42 lifecycle behavior still need separate live validation.

## Installation
WindowsGSH installs anonymous SteamCMD app `380870` and launches the vendor-provided `StartServer64.bat`. The default Steam branch remains stable; this module does not silently select Build 42's unstable branch.

## Configuration
WindowsGSH uses `-cachedir=<install>/Zomboid` and `-servername=<profile>`. It preserves unknown keys in `Zomboid/Server/<profile>.ini` while managing `PublicName`, `Password`, `DefaultPort`, `MaxPlayers`, and `Public`. Profile names accept only letters, numbers, hyphens, and underscores.

## Networking
| Purpose | Default | Protocol | Exposure |
| --- | ---: | --- | --- |
| Game traffic | `16261` | UDP | Public; eligible for firewall/UPnP guidance |
| Steam service | `8766` | UDP | Public; eligible for firewall/UPnP guidance |

Build 42 may require additional per-player or service ports; capture current listening sockets before expanding declarations.

## Query, console, and administration
WindowsGSH currently reports supervised process state. A2S/RCON is not claimed. Output is redirected, but interactive command delivery and save-safe `quit` handling remain unproven.

## Files and backups
- Launcher: `StartServer64.bat`
- Managed configuration: `Zomboid/Server/<profile>.ini`
- Databases, saves, logs, and workshop state: below `Zomboid`
- Backup target: complete managed `Zomboid` directory

## Known limitations
- Legacy installs using `%USERPROFILE%\Zomboid` need that directory copied into the managed install before first start.
- Import does not execute or trust historical batch-file arguments.
- Forced termination may be required until console shutdown is proven.
- Build 42 remains an explicitly selected unstable Steam branch and is not configured by this first version.

## Beta verification checklist
- [ ] Install and update the current stable depot and verify `StartServer64.bat`.
- [ ] Round-trip managed INI values while preserving unknown keys.
- [ ] Start, attach, restart WindowsGSH, stop, and confirm save integrity.
- [ ] Verify remote joining and capture stable/Build 42 listening sockets.
- [ ] Test direct and WindowsGSM `serverfiles` imports with Copy and Adopt.
- [ ] Back up and restore a disposable world, database, and modded server.

## Support
Report problems through the [issue tracker](https://github.com/WindowsGSH/WindowsGSH.ProjectZomboid/issues) with sanitized logs and version details. Never post passwords or private player data.

## Support development
If you like the work I do and would like to support continued WindowsGSH and module development, you can contribute here:

- [Ko-fi](https://ko-fi.com/shenniko)
- [PayPal](https://paypal.me/shenniko)

## Trust and source
Modules execute with WindowsGSH's permissions. Review [`ProjectZomboidModule.cs`](ProjectZomboid.mod/ProjectZomboidModule.cs), [`module.json`](ProjectZomboid.mod/module.json), and [SECURITY.md](SECURITY.md). Current Steam identity was checked against [SteamDB](https://steamdb.info/app/380870/config/). The MIT-licensed historical [WindowsGSM plugin](https://github.com/DoctorBeardz/WindowsGSM.ProjectZomboid) was used only to confirm the managed-cache/import convention; this implementation is independent.

