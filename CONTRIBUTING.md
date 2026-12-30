# Contributing

Thanks for helping with MAVC-NG. Read [docs/patterns.md](docs/patterns.md) before changing the app: it describes how the app is built, its shared controls and its rules.

## Branches

`main` is always working, and nobody pushes to it directly. Every change goes through a pull request:

1. Branch from the latest `main`. Name the branch `type/short-name`: `feat/knob-pins`, `fix/overlay-clipping`, `docs/wiring`, `chore/ci`.
2. Keep the branch small and short-lived: one change, merged within days. Rebase on `main` instead of merging `main` into your branch.
3. Run `powershell -ExecutionPolicy Bypass -File tools\Check.ps1 -Fix` before you push. It formats the files, builds and runs every test. CI runs the same script, and the firmware's native tests.
4. Open a pull request. Say what changed and what you tested. A change to how something looks needs a screenshot.
5. One approval from someone else, and a green CI run, are needed to merge. Maintainers merge with a merge commit, so every commit of your branch stays in the history of `main`, and the branch shows up as a side line. That makes the history detailed, which helps when someone later looks for why a line changed. It only works if the commits are good: small, one change each, and named for what they change ("Show a dot on the pin that is being turned"), not "wip" or "fix typo". Tidy messy commits into meaningful ones before you open the PR. `git log --first-parent --oneline main` shows one line per pull request. The branch is deleted afterwards.

Releases are tags on `main`. A maintainer publishes one like this, after the pull requests for it are merged:

```
git checkout main
git pull
git tag v2026.1220.0
git push origin v2026.1220.0
```

The release workflow (`.github/workflows/release.yml`) then builds the zip with that version, publishes the GitHub release with generated notes, and attaches `MAVC-NG-win-x64.zip` and its `.sha256` file. Installed copies find it through **Settings > General > Updates**, which downloads it, checks the checksum, and swaps the files. Releases are named by date: `v<year>.<month and day>.<number that day>`, so `v2026.1220.0` is the first release of 20 December 2026 and `v2026.1220.1` a second one the same day. A new date is a bigger step than the number after it, so a release with new features can simply wait for its own date. The tag must have exactly three numbers, each below 65535 (Windows limits a version part to that, so the date is written as year and MMDD, not as one long number), and it must be newer than the version in the app, or nobody is offered it. The first release was `v2.0.0`; every date-named one is newer than it. There are no long-lived `develop` or release branches.

## Running it locally

Run a development copy next to the installed MAVC-NG, so you always keep a working one:

```
powershell -ExecutionPolicy Bypass -File tools\Dev.ps1
```

The dev copy has its own settings (`Documents\MAVC-NG\config-dev.json`, next to the real `config.json`), its own tray icon and a window title ending in "(dev)", and it never changes the Windows autostart entry. Closing its window quits it (the normal app goes to the tray). The first start copies your real settings into it (your real file is only read). Add `-CopyConfig` to replace the dev settings with a fresh copy later. Your installed copy keeps running and keeps its settings.

The one shared thing is the knob box's COM port: only one copy can read it, and the one that opened it first wins. To test with the box, close the installed copy first (tray icon > Exit). Without a box, both can run together.

Before you push, run `tools\Check.ps1 -Fix`. To try the real installed experience (the update flow, autostart, the Start Menu entry), `tools\Package.ps1 -Install` replaces your installed copy with your build; install the last release again from its zip when you are done.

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

## Reporting a problem

Open an issue with what you did, what you expected, and what happened. For problems with the knob box, say which board you use and which firmware version the app shows under Settings > Hardware. The log is at `%LOCALAPPDATA%\MAVC-NG\mixer.log`.
