# Coming from MAVC

MAVC-NG is a rewrite of [MAVC](https://github.com/DavidGitter/multi-app-volume-control). Your box stays; the software is new.

## Switch over

1. Uninstall or close the old MAVC. Only one program can read the box.
2. [Install MAVC-NG](../README.md#get-started) and plug in the box.
3. Flash it once under **Settings > Hardware**. The old firmware talks more slowly (9600 baud), so the app cannot read it.
4. Put your apps on the knobs again. MAVC-NG has its own settings file, in `Documents\MAVC-NG`.

A box with other pins than [the default ones](hardware.md#wiring) needs them chosen on the same page.

## What is different

| MAVC                                         | MAVC-NG                                                         |
| -------------------------------------------- | --------------------------------------------------------------- |
| Fixed COM port                               | Finds the box by itself and reconnects when you plug it back in |
| Knob count and pins set in the code          | Set in the app                                                  |
| Firmware flashed with VS Code and PlatformIO | Flashed from the app                                            |
| A separate background service and window     | One app in the tray                                             |
| Apps and output volume                       | Microphones too                                                 |
| Reversed order only                          | Reverse the order, or a single knob, and calibrate each one     |
| -                                            | Presets with hotkeys, on-screen sliders, undo                   |
| "Other apps" turns everything else           | You choose which apps it leaves alone                           |

## Not there yet

- Rotary encoders instead of potentiometers.
- A knob for one certain output device. The master volume is always the default device.
- The overlay cannot show over a game in exclusive fullscreen. Borderless works.

## What we learned from MAVC

These bugs came up in the old code. Keep them in mind when you change the app:

- **Never overwrite settings you could not read.** A damaged file is moved aside and kept.
- **Work out the serial speed, do not guess it.** Five knobs send about 1,500 bytes a second and 9600 baud carries 960, so fast turns got lost.
- **Keep one source of truth.** The pin list and the reversed order lived in several places and drifted apart.
- **Do not fix ports or paths in the code.** They differ on every PC.
- **One program instead of two.** Two that must start in the right order sometimes do not.
