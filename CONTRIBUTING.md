# Contributing

Thanks for helping with MAVC-NG. Four steps from idea to pull request:

**1. Branch from `main`.** Name it `feat/…`, `fix/…`, `docs/…` or `chore/…`, and keep it to one change.

```
git switch main
git pull
git switch -c feat/short-name
```

**2. Try it in a dev copy**, which runs next to your installed MAVC-NG and never touches its settings.

```
tools\Dev.ps1
```

**3. Check it, then push.**

```
tools\Check.ps1 -Fix
git push -u origin feat/short-name
```

**4. Open a pull request** on GitHub and fill in the template. It needs one approval from someone else and a green CI run.

Before changing the app, read [docs/patterns.md](docs/patterns.md): how it is built, its shared controls and its rules.

## Releasing (maintainers)

After the pull requests for a release are merged:

```
git switch main
git pull
git tag v2026.1220.0
git push origin v2026.1220.0
```

The tag is `v<year>.<MMDD>.<number that day>`. GitHub builds the zip and publishes the release; installed copies then show an update button under **Settings > General > Updates**.

---

# Advanced

## Branches and merging

- `main` is always working and nobody pushes to it directly. Every change is a pull request.
- Branch from the latest `main`, never from another unmerged branch. Keep branches short-lived. Rebase on `main` instead of merging `main` into your branch.
- Maintainers merge with a merge commit, so every commit of your branch stays in the history of `main` and the branch shows up as a side line. That keeps the history detailed, which helps when someone later looks for why a line changed. It only works if the commits are good: small, one change each, named for what they change ("Show a dot on the pin that is being turned"), not "wip" or "fix typo". Tidy messy commits before you open the pull request. `git log --first-parent --oneline main` shows one line per pull request. The branch is deleted after the merge.
- A change to how something looks needs a screenshot in the pull request.

## Commits

- Write the title in the present tense and say what it does: "Add pin choice to the Hardware page".
- Explain why in the description when it is not obvious.
- Use your GitHub no-reply address for commits if you do not want your email in the public history.

## The dev copy

`tools\Dev.ps1` builds and starts a development copy. It has its own settings in `Documents\MAVC-NG\config-dev.json`, next to the real `config.json`, its own tray icon and a window title ending in "(dev)". It never changes the Windows autostart entry and never checks for updates.

- The first start copies your real settings into it. Your real file is only read. `tools\Dev.ps1 -CopyConfig` replaces the dev settings with a fresh copy.
- The knob box's COM port can be used by one copy at a time, and the one that opened it first wins. To test with the box, close the installed copy first (tray icon > Exit). Without the box, both can run together.
- To try the real installed experience (the update flow, autostart, the Start Menu entry), `tools\Package.ps1 -Install` replaces your installed copy with your build. Install the last release again from its zip when you are done.
- If PowerShell refuses to run a script, use `powershell -ExecutionPolicy Bypass -File tools\Dev.ps1` (the same for `Check.ps1`).

## What the check does

`tools\Check.ps1 -Fix` formats the files, builds and runs every test. CI runs the same script, plus the firmware's native tests. A pull request cannot be merged until both are green.

## Releases in detail

- The release workflow (`.github/workflows/release.yml`) builds the zip with the version from the tag, publishes the GitHub release with generated notes, and attaches `MAVC-NG-win-x64.zip` and its `.sha256` file.
- Installed copies download it, check the checksum and swap the files. The update button is how everyone gets new versions.
- Releases are named by date: `v2026.1220.0` is the first release of 20 December 2026, and `v2026.1220.1` a second one the same day. A release with new features can simply wait for its own date.
- The tag has exactly three numbers, each below 65535 (Windows limits a version part to that, so the date is written as year and MMDD, not as one long number). It must be newer than the version in the app, or nobody is offered it. The first release was `v2.0.0`; every date-named one is newer than it.
- There are no long-lived `develop` or release branches.

## Rules that are easy to miss

- **Old settings keep working.** `config.json` files from earlier versions must load. A new setting needs a default, and a test that an old file still loads.
- **Hardware changes travel together.** A change to the wire format means: update [docs/protocol.md](docs/protocol.md), raise the protocol version, rebuild the firmware image with `tools\Build-Firmware.ps1`, and keep the app working with the older firmware (it shows what it cannot do instead of failing).
- **UI follows the house style.** Do not invent colours, sizes or components. The shared theme files are copies; change the style at its source first, then copy it over.
- **The overlay is fragile.** After touching it, run `MavcNg.exe --overlay-test <folder>` and look at the screenshots.
- **Plain words.** British spelling, short labels, hints as full sentences ending with a full stop.

## Reporting a problem

Open an issue with what you did, what you expected, and what happened. For problems with the knob box, say which board you use and which firmware version the app shows under Settings > Hardware. The log is at `%LOCALAPPDATA%\MAVC-NG\mixer.log`.
