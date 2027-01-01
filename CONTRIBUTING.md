# Contributing

Thanks for helping with MAVC-NG. Read [docs/patterns.md](docs/patterns.md) before changing the app: it describes how the app is built, its shared controls and its rules.

Coding agents start at [AGENTS.md](AGENTS.md). Its table of what belongs together is worth a look for people too.

## Branches

`main` is always working, and nobody pushes to it directly. Every change goes through a pull request:

1. Branch from the latest `main`. Name the branch `type/short-name`: `feat/knob-pins`, `fix/overlay-clipping`, `docs/wiring`, `chore/ci`.
2. Keep the branch small and short-lived: one change, merged within days. Rebase on `main` instead of merging `main` into your branch.
3. Run `powershell -ExecutionPolicy Bypass -File tools\Check.ps1 -Fix` before you push. It formats the files, builds and runs every test. CI runs the same script, and the firmware's native tests.
4. Open a pull request. Say what changed and why. A change to how something looks needs a screenshot.
5. It needs a green CI run and one approval from someone else. It is merged with a merge commit, so your commits stay in the history: keep them small, one change each, and named for what they change ("Show a dot on the pin that is being turned", not "wip").

## Running it locally

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). For the firmware also Python 3 with PlatformIO (`python -m pip install platformio`).

```powershell
powershell -ExecutionPolicy Bypass -File tools\Dev.ps1
```

This starts a development copy next to your installed one. It has its own settings (`Documents\MAVC-NG\config-dev.json`), which start as a copy of your real ones; `-CopyConfig` copies them again.

Only one program can read the knob box. To test with the box, close the installed copy first (tray icon > **Exit**).

| Script or command                     | What it does                                                                                                                                |
| ------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------- |
| `tools\Check.ps1 [-Fix]`              | Every check: formatting, tests, speed and start-up time                                                                                     |
| `tools\Package.ps1 [-Install]`        | Builds the installer and the release zip (needs [Inno Setup 6](https://jrsoftware.org/isinfo.php)); `-Install` replaces your installed copy |
| `tools\Build-Firmware.ps1`            | Builds the firmware image that the app flashes                                                                                              |
| `tools\Capture-Window.ps1`            | Saves a picture of the app window                                                                                                           |
| `python -m platformio test -e native` | Tests the firmware without a board (run it in `firmware/`)                                                                                  |
| `python assets/generate_icons.py`     | Draws the icons and the logo again                                                                                                          |

## Where things are

| Folder      | Contents                                  |
| ----------- | ----------------------------------------- |
| `app/`      | Windows app (.NET 10, WPF) and its tests  |
| `firmware/` | ESP32 firmware (PlatformIO) and its tests |
| `docs/`     | Guides and their pictures                 |
| `assets/`   | Logo and icons                            |
| `tools/`    | The scripts above                         |

## Commits and pull requests

- Write the title in the present tense and say what it does: "Add pin choice to the Hardware page".
- Explain why in the description when it is not obvious.
- Use your GitHub no-reply address for commits if you do not want your email in the public history.

## Rules that are easy to miss

- **Old settings keep working.** `config.json` files from earlier versions must load. A new setting needs a default, and a test that an old file still loads.
- **Hardware changes travel together.** A change to the wire format means: update [docs/protocol.md](docs/protocol.md), raise the protocol version, rebuild the firmware image with `tools\Build-Firmware.ps1`, and keep the app working with the older firmware (it shows what it cannot do instead of failing).
- **One look everywhere.** Use the colours, sizes and controls that are already there; [docs/patterns.md](docs/patterns.md) lists them. If something is missing, or `Theme.xaml` has to change, say so in the pull request.
- **The overlay is fragile.** After touching it, run `MavcNg.exe --overlay-test <folder>` and look at the screenshots.
- **Plain words.** British spelling, short labels, hints as full sentences ending with a full stop.

## Releases

There are two kinds:

- **Preview:** every merge into `main` makes one on its own once CI has passed. Only people who chose **Preview** in the app are offered it.
- **Stable:** what everyone else gets. When a preview has proved itself, open **Actions > Make stable > Run workflow**. Leave the version empty for the newest preview. Nothing is built again: it becomes stable as it is, with notes on everything since the last stable release.

The name is the date (UTC) and a number for that day: `v<year>.<month and day>.<number>`. `v2026.1220.1` is the second release of 20 December 2026, `v2027.0105.0` the first of 5 January 2027.

The release workflow builds the installer for new users and the zip for updates inside the app, and publishes them with generated notes. Installed copies then find it under **Settings > General > Updates**. If several pull requests are merged quickly, the newest one is published with all of them in it.

## Reporting a problem

Open an issue with what you did, what you expected, and what happened. For problems with the knob box, say which board you use and which firmware version the app shows under Settings > Hardware. The log is at `%LOCALAPPDATA%\MAVC-NG\mixer.log`.
