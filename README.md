# MAVC-NG

![MAVC-NG logo](assets/logo.png)

**Multi App Volume Control, next generation.** A hardware knob box (ESP32 with potentiometers) that controls the Windows volume of individual apps and the master output.

MAVC-NG is a from-scratch rewrite of [MAVC](https://github.com/DavidGitter/multi-app-volume-control). It keeps the same serial frame format, so the hardware is compatible, but the desktop app is rebuilt on .NET 10 WPF with a dark UI and no Visual Studio designer.

## Repository layout

| Folder      | Contents                                                          |
| ----------- | ----------------------------------------------------------------- |
| `firmware/` | ESP32 firmware (PlatformIO), with native unit tests               |
| `app/`      | Desktop app (.NET 10, WPF), audio layer, tests                    |
| `assets/`   | Logo and icon sources, plus the script that generates the rasters |
| `docs/`     | Wire protocol and hardware notes                                  |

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

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for the branch rules and how to check a change.

## Licence

[MIT](LICENSE). MAVC-NG continues the original MAVC by DavidGitter, which is MIT too; both copyright lines are kept.

## Documentation

- [docs/patterns.md](docs/patterns.md): how the app is built, its shared controls and rules. Start here before changing the app.
- [docs/protocol.md](docs/protocol.md): the serial wire format.
- [docs/hardware.md](docs/hardware.md): wiring.
- [docs/migration/parity.md](docs/migration/parity.md): what MAVC-NG keeps, improves or drops from MAVC.

## Tools

| Script                         | What it does                                                                                                                   |
| ------------------------------ | ------------------------------------------------------------------------------------------------------------------------------ |
| `tools/Package.ps1 [-Install]` | Builds the self-contained app; `-Install` installs it for the current user with a Start Menu entry.                            |
| `tools/Build-Firmware.ps1`     | Builds the firmware and merges it into the image the app flashes.                                                              |
| `tools/Check.ps1 [-Fix]`       | Every check before a commit: formatting (Prettier, `dotnet format`), tests, speed budgets, startup time. `-Fix` formats first. |
| `tools/Capture-Window.ps1`     | Saves a screenshot of the app window.                                                                                          |

Run the app on a copy of your settings with `MavcNg.exe --config <file>`, and check the overlay with
`MavcNg.exe --overlay-test <folder>`.
