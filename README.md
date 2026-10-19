# MAVC-NG

![MAVC-NG logo](assets/logo.png)

**Multi App Volume Control, next generation.** A hardware knob box (ESP32 with potentiometers) that controls the Windows volume of individual apps and the master output.

MAVC-NG is a from-scratch rewrite of [MAVC](https://github.com/DavidGitter/multi-app-volume-control). It keeps the same serial frame format, so the hardware is compatible, but the desktop app is rebuilt on .NET 10 WPF with a dark UI and no Visual Studio designer.

## Repository layout

| Folder | Contents |
|---|---|
| `firmware/` | ESP32 firmware (PlatformIO), with native unit tests |
| `app/` | Desktop app (.NET 10, WPF), audio layer, tests |
| `assets/` | Logo and icon sources, plus the script that generates the rasters |
| `docs/` | Wire protocol and hardware notes |

## Build

Requirements: .NET 10 SDK, Python 3 with PlatformIO (`python -m pip install platformio`).

```bash
# Desktop app
dotnet test app/MavcNg.sln
dotnet run --project app/src/MavcNg.App

# Firmware
cd firmware
python -m platformio test -e native
python -m platformio run -e esp32 -t upload
```

Regenerate the icon and logo after changing the design:

```bash
python assets/generate_icons.py
```

## Configuration

The app stores its settings in `Documents\MAVC-NG\config.json`. It is written atomically, and a damaged file falls back to defaults instead of stopping the app.

## Status

Early development. See [docs/protocol.md](docs/protocol.md) for the wire format and [docs/hardware.md](docs/hardware.md) for wiring.
