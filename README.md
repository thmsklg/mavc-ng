<div align="center">

![MAVC-NG](assets/logo.png)

**A knob for every app.** Turn down the game, the music or that one friend, without leaving what you are doing.

[![CI](https://github.com/thmsklg/mavc-ng/actions/workflows/ci.yml/badge.svg)](https://github.com/thmsklg/mavc-ng/actions/workflows/ci.yml)
[![Latest release](https://img.shields.io/github/v/release/thmsklg/mavc-ng?label=release&color=76b900)](https://github.com/thmsklg/mavc-ng/releases/latest)
[![Licence: MIT](https://img.shields.io/badge/licence-MIT-76b900)](LICENSE)

[Download](https://github.com/thmsklg/mavc-ng/releases/latest) · [Build the box](docs/hardware.md) · [Contribute](CONTRIBUTING.md)

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/images/app-light.png">
  <img src="docs/images/app-dark.png" alt="The app: five knobs, each with its volume, the sound that is playing and the apps it controls">
</picture>

</div>

You are in the middle of a game, and your mate joins the voice channel with a brand-new soundboard. With MAVC-NG you mute them for all eternity with a single turn of a knob.

It has two parts: a small USB box with real knobs that you build yourself, and a Windows app that decides what each knob does.

<p align="center">
  <img src="docs/images/box-four-knobs.jpg" width="49%" alt="A light blue knob box with four silver knobs">
  <img src="docs/images/box-five-knobs.jpg" width="49%" alt="A black knob box with five knobs under a desk">
</p>

## What it does

- **Any app on any knob.** One app, several apps, the app in front, all other apps, the master volume or a microphone.
- **See what is loud.** A thin line in each slider moves with the sound of its apps, so you know which knob to turn.
- **Presets.** One hotkey turns the game down for a call. Press it again and everything goes back.
- **Your box, your layout.** Up to 12 knobs. Choose the pins, reverse a knob or calibrate it in the app, without touching code.
- **Your look.** Dark or light, six styles and any accent colour.
- **Easy to keep up to date.** The app updates itself when you click, and flashes the box over USB.

### The overlay

Turn a knob and its level shows up on the screen, also over a game in borderless mode. Pick a dial, a slim ring, a bar or a large number, give it your own colours, and show one knob or all of them, with or without a background.

![Overlay examples: dials, a slim ring, bars and a large number in several colours, and all five knobs at once](docs/images/overlay.png)

## Get started

You need Windows 10 or 11 (64-bit) and a [knob box](docs/hardware.md). No box yet? The sliders in the app work without one.

1. Download `MAVC-NG-Setup.exe` from the [latest release](https://github.com/thmsklg/mavc-ng/releases/latest) and open it. If Windows warns about an unknown publisher, choose **More info > Run anyway**.
2. Click **Install**. MAVC-NG opens by itself and is in the Start menu from then on. No administrator rights are needed.
3. Plug in the box. If it is new, open **Settings > Hardware** and click **Flash firmware…**
4. On **Home**, click **Add target** on a knob and pick an app. Press **Ctrl+S** to save.

An app missing from the list? It appears once it has played a sound.

Want new features first? Choose **Preview** under **Settings > Updates**. Otherwise you get the stable versions.

To remove MAVC-NG, uninstall it in the Windows settings like any other app. Your settings stay in `Documents\MAVC-NG`.

## Build the box

An ESP32 board, a few 10 kΩ potentiometers, some wire and a case. No programming needed.

The [hardware guide](docs/hardware.md) has the parts, the wiring and a 3D model of the case.

## How it works

```mermaid
flowchart LR
    box["Knob box<br/>(ESP32)"] -- "USB: knob 1 is at 57%" --> app["MAVC-NG<br/>(Windows app)"]
    app -- "sets the volume" --> audio["Your apps and<br/>microphones"]
    app -- "shows the level" --> overlay["Overlay"]
```

## Documentation

| Guide                                    | For                                                 |
| ---------------------------------------- | --------------------------------------------------- |
| [Hardware](docs/hardware.md)             | Building, wiring and fixing a knob box              |
| [Coming from MAVC](docs/from-mavc.md)    | What changes when you switch from the original      |
| [Contributing](CONTRIBUTING.md)          | Running the code, branches, pull requests, releases |
| [How the app is built](docs/patterns.md) | Changing the desktop app                            |
| [Wire protocol](docs/protocol.md)        | What the box and the app say to each other          |

Found a bug or have an idea? [Tell us](https://github.com/thmsklg/mavc-ng/issues/new/choose).

## Credits

MAVC-NG is a rewrite of [MAVC](https://github.com/DavidGitter/multi-app-volume-control) by [DavidGitter](https://github.com/DavidGitter) and [thmsklg](https://github.com/thmsklg). The idea, the case and the photos come from there.

[MIT licence](LICENSE). Provided as is, without warranty.
