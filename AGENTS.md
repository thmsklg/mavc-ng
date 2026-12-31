# Instructions for coding agents

MAVC-NG is a Windows app (.NET 10, WPF) that sets the volume of programs from a box with knobs (ESP32).

## Read first

- [CONTRIBUTING.md](CONTRIBUTING.md): branches, commits, scripts and where things are.
- [docs/patterns.md](docs/patterns.md): before you change anything in `app/`. It lists the shared controls, styles and rules.
- [docs/protocol.md](docs/protocol.md): before you change `firmware/` or how the app talks to the box.

## If you change this, also do that

A change is not finished until its row is done, in the same pull request.

| You changed                                        | Also do                                                                                                                                                                                                            |
| -------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Anything in `firmware/` that ends up on the box    | Run `tools\Build-Firmware.ps1` and commit `app/src/MavcNg.App/Firmware/mavc-ng-esp32.bin`. The app flashes that file, and nothing builds it for you: CI only notices an old one when the protocol version changed. |
| What the box and the app send each other           | Raise `PROTOCOL_VERSION` and `IDENTITY_REPLY` in `firmware/include/protocol.h`, update `docs/protocol.md`, and keep the app working with older boxes. An older app must not misread the new frames.                |
| A setting in `config.json`                         | Give it a default, add it to `WriteToConfig()` and `Revert()`, and test that an old file still loads.                                                                                                              |
| How something looks                                | Use the brushes, sizes and controls in `docs/patterns.md`, never fixed colours or numbers. Look at it in dark and light and in a narrow window. Say in the pull request that it needs a screenshot.                |
| The overlay                                        | Run `MavcNg.exe --overlay-test <folder>` and look at the pictures. It breaks easily.                                                                                                                               |
| Something that runs on every knob movement or edit | Add a speed budget in `app/tests/MavcNg.Tests/Performance`.                                                                                                                                                        |
| A shared control, a style or a rule                | Update `docs/patterns.md`.                                                                                                                                                                                         |

## Always

- Search for an existing control, style or calculation before you write a new one, and use or extend it.
- Leave `app/src/MavcNg.App/Kit` alone. Its files are copies that other apps share. If something is missing there, say so in the pull request.
- Put logic that needs no window in `MavcNg.Core`, with a test.
- Never test with the user's own settings: start the app with `--config <copy>`, or with `tools\Dev.ps1`.
- Work on a branch, never on `main`. One topic per branch, and never combine open branches.
- Before you hand over, run `powershell -ExecutionPolicy Bypass -File tools\Check.ps1 -Fix`. After a firmware change, also run `python -m platformio test -e native` in `firmware/`.
- Say what you did not check. Only a person can test on a real box, so name what they should try.
- Write plain words in British spelling, in the app, the docs and the commits.
