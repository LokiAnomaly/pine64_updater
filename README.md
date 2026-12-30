# Pinecil Updater (community fork)

A Windows 11 app that updates the original **Pinecil V1** with IronOS.
Forked from [pine64/pine64_updater](https://github.com/pine64/pine64_updater). Not an official PINE64 app.

**Status:** tested on Windows 11 with a real Pinecil V1: IronOS v2.23 (EN) flashed successfully with dfu-util 0.11.

![Pinecil Updater after a successful update](screenshots/update.webp)

## What changed
| Before | Now |
| --- | --- |
| Flutter, Windows and macOS (plus an unused Android folder) | Avalonia on .NET 11, Windows 11 only |
| Custom dfu-util DLL | Official dfu-util 0.11 program |
| Downloads and runs `zadic.exe` to install the driver | You run [Zadig](https://zadig.akeo.ie/) once |
| `.bin` or `.dfu`, unchecked | `.dfu` checked for checksum, device ID and flash range; `.bin` for size and start only |
| Self-update prompt | Removed |

## Build
**On GitHub:** push to your fork, open **Actions**, download one of:

| Download | .NET |
| --- | --- |
| `Pinecil-Updater` | Smaller. Needs the [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) |
| `Pinecil-Updater-standalone` | Includes the runtime |

**Locally:** install the .NET 11 SDK and run `build.cmd` (or `build.cmd standalone`).
The first build downloads dfu-util 0.11 into `tools\` and embeds it in the exe. To build offline,
put `dfu-util.exe` and `libusb-1.0.dll` (win64) there yourself. Licence texts are under **About** in the app.

## Use
1. Unplug the DC jack. Hold **(-)**, connect USB-C to the PC, wait about 10 s, release.
2. First time only, if the app asks for a driver: in Zadig pick the device `28E9:0189`, select **WinUSB**, install. Check the ID so you don't replace another device's driver.
3. Choose a language and press **Update**.

**Use a file** takes an IronOS release `.zip` (choose a language from it), or a single `.dfu` or `.bin`.

## Tests
`dotnet run --project tests`

## Licence
GPL-3.0, see `LICENSE`. © 2026 LokiAnomaly.

Based on PINE64 Updater, © 2022 Marek Kraus and the PINE64 community, whose MIT notice is in `LICENSE.MIT`.
The bundled dfu-util is GPL-2.0 and libusb is LGPL-2.1.
