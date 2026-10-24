# MAVC → MAVC-NG: feature parity and lessons

Source: the MAVC repository on GitHub (`main`, 142 issues and pull requests reviewed, including comments on the ones with discussion).

**Rule for this rewrite:** nothing a user relies on is dropped silently. Each feature is marked as one of:

- **Keep**: works the same way.
- **Improve**: same feature, with a known problem fixed or a better design.
- **Defer**: planned, not in the first release. The reason is written down.
- **Drop**: removed on purpose. The reason is written down.

## 1. Hardware and protocol

| Feature                                      | MAVC                                  | MAVC-NG              | Issues          | Notes                                                                                                                                                                         |
| -------------------------------------------- | ------------------------------------- | -------------------- | --------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Potentiometer reading, smoothing, hysteresis | Yes                                   | **Keep**             | #133            | Same EMA + hysteresis. Filter values stay constants until #133 is planned.                                                                                                    |
| Serial frame format `letter,value#`          | Yes                                   | **Keep**             | #46             | Byte-compatible, so old and new tools talk to the same device.                                                                                                                |
| Baud rate                                    | 9600                                  | **Improve → 115200** | #122, #131      | See section 2.                                                                                                                                                                |
| Five knobs                                   | Fixed in firmware                     | **Keep** (5 default) | #37, #101       | Knob count moves into config in a later step.                                                                                                                                 |
| Configurable pinout                          | Coded, switched off                   | **Defer**            | #100            | Needs a device-side command. See section 4.                                                                                                                                   |
| Configurable transmission interval           | Not done                              | **Defer**            | #131            | 20 ms cap already in firmware.                                                                                                                                                |
| Mixer startup log / device identity          | Not done                              | **Improve**          | #132            | Part of the port detection handshake (section 3).                                                                                                                             |
| Config values sent to mixer                  | Half done, freezes                    | **Defer**            | #46, #134, #138 | The old code was frozen on purpose. Do it only after the protocol has a tested handshake.                                                                                     |
| Flash firmware from the UI                   | Not done                              | **Done**             | #85             | Settings > Hardware > Firmware writes the bundled image (`tools/Build-Firmware.ps1`) with Espressif's esptool, downloaded once and checked by SHA-256.                        |
| Rotary encoder support                       | Not done                              | **Defer**            | #10             | Needs a different input path than the ADC.                                                                                                                                    |
| USB chip support (CH340 vs CP2102)           | Works only with CP2102 out of the box | **Improve**          | #45, #124       | CP2102: Settings > Hardware > USB driver shows the installed driver and installs Silicon Labs' WHQL driver from Windows Update. CH340 boards still need WCH's driver by hand. |
| Parametric enclosure                         | Onshape link only                     | **Keep**             | #117            | Move the model into the repo.                                                                                                                                                 |
| PCB                                          | KiCad files in `hardware/`            | **Keep**             | #58?            | Take over the existing KiCad project unchanged.                                                                                                                               |

## 2. Baud rate: why 115200

At 9600 baud the link carries about 960 bytes per second. A frame such as `A,57#` is 6 bytes. With five knobs moving at 50 frames per second that is about 1,500 bytes per second, so the line saturates. The result is what the issues describe: lag, dropped fast movements (#41), and slow reaction (#134). Old firmware also sends more frames than needed when a value flickers.

115200 baud carries about 11,500 bytes per second, which is enough with a large margin. Both the firmware and the app use 115200 in MAVC-NG. The Windows COM port settings do not need changing. The app sets the baud rate when it opens the port.

Compatibility with the old 9600 firmware: the app's port detection (section 3) probes 115200 first and then 9600, so old hardware still works without any setting.

## 3. COM port: automatic detection

The fixed COM3 is the cause of #135. The design:

1. The app lists all serial ports.
2. For each port (last-used port first) it opens at 115200, sends the identity query `?#`, and waits up to 1.5 s for a reply.
3. The new firmware replies `V,<protocol version>#`. The letter `V` is not a knob letter, so old agents ignore it.
4. The old firmware does not reply. The fallback is to accept a port as the device when it sends valid knob frames within 2 s, at 9600 baud.
5. The chosen port is saved in the config. A background check every 2 s handles unplugging and replugging, which fixes #13 (agent does not reconnect).
6. The user can still choose a port by hand in the UI. The dropdown shows the port name plus the chip name when Windows provides one.

The detection logic is pure code with a fake port, so it can be tested without hardware.

## 4. Knob count and pinout

The protocol gets two commands, both sent from the app. They are designed later, after the handshake works:

- `N,<count>#` sets the active knob count, with a fixed upper limit.
- `P,<pin list>#` sets ADC pins. The device replies with its applied pins, so a mismatch shows up immediately.

Lesson from #46: the reverse-order mapping and the pin list drifted apart. In NG the mapping from physical knob to pin is stored in one place, and the reverse flag is applied in one function only.

## 5. Functions and targets

| Feature                         | MAVC                   | MAVC-NG     | Issues       | Notes                                                                                                                                                 |
| ------------------------------- | ---------------------- | ----------- | ------------ | ----------------------------------------------------------------------------------------------------------------------------------------------------- |
| Application target (by process) | Yes                    | **Keep**    | #7, #8       | Matches all sessions of the process.                                                                                                                  |
| Device master volume            | Yes                    | **Keep**    | #1           | Default device. Choosing a specific output device is **Defer**.                                                                                       |
| Focused function                | Yes                    | **Improve** | #9, #12, #40 | Follows the foreground app, adjusts all its sessions. Blacklist (#141) is planned.                                                                    |
| Other apps function             | Yes                    | **Keep**    | #40          |                                                                                                                                                       |
| Offline targets remembered      | Yes (`discovered.txt`) | **Improve** | #123, #19    | Stored in config instead of a text file. Offline targets are shown in the list, not as "Function (Offline)" (#19).                                    |
| Search in dropdown              | Requested              | **Improve** | #123         | Searchable combo box with online entries first.                                                                                                       |
| Refresh device list             | Yes                    | **Keep**    | #1, #48      | Refresh must never change the saved mapping (#48).                                                                                                    |
| Blacklist of outputs            | Requested              | **Done**    | #125, #141   | Settings > Apps > Other apps blacklist, with an app picker. System sounds are on it by default.                                                       |
| Audio inputs (microphone)       | Requested              | **Done**    | #79          | Default microphone, any single microphone, or all of them. 0 mutes. A lock puts the level back when another program changes it.                       |
| Volume profiles with hotkeys    | Requested              | **Done**    | #136         | Presets: a global hotkey switches a preset on and, pressed again, off. A preset can set whole knobs. One preset can be the default, applied at start. |

## 6. Overlay

| Feature                                  | MAVC         | MAVC-NG                       | Issues        | Notes                                                                                                                                  |
| ---------------------------------------- | ------------ | ----------------------------- | ------------- | -------------------------------------------------------------------------------------------------------------------------------------- |
| Show level on change                     | Yes          | **Keep**                      | #34           |                                                                                                                                        |
| Auto hide and delay                      | Yes          | **Keep**                      | #52, #87, #91 | Delay saved immediately on change (#91).                                                                                               |
| Position presets and absolute position   | Yes          | **Keep**                      | #53, #89      |                                                                                                                                        |
| Semi-transparent background              | Yes          | **Keep**                      | #60, #88      |                                                                                                                                        |
| Frame-rate cap while turning             | Yes (100 ms) | **Keep**                      | #81           |                                                                                                                                        |
| Works in fullscreen and borderless games | Unreliable   | **Improve, limit documented** | #63           | Exclusive fullscreen cannot be overlaid by any normal app. Borderless can be improved with the right window flags. Document the limit. |
| "Ready" message hides after 3 s          | Yes          | **Keep**                      | #118          |                                                                                                                                        |

## 7. Application shell

| Feature                             | MAVC                    | MAVC-NG     | Issues         | Notes                                                                                                                     |
| ----------------------------------- | ----------------------- | ----------- | -------------- | ------------------------------------------------------------------------------------------------------------------------- |
| Tray icon and menu                  | Yes                     | **Keep**    | #18            |                                                                                                                           |
| Start minimized to tray             | Yes                     | **Keep**    | #43            |                                                                                                                           |
| Minimize on close                   | Yes                     | **Keep**    | —              |                                                                                                                           |
| Single instance                     | Yes (mutex)             | **Keep**    | #80            | Second launch shows the existing window.                                                                                  |
| Autostart                           | Yes, named "cursed"     | **Improve** | #11, #42       | Start the UI minimized to tray, not a separate agent. Use a readable name in autostart.                                   |
| Agent and UI as two processes       | Yes                     | **Drop**    | #15, #36, #42  | One process. Removes the 10–20 s restart (#36), the startup-order bug (#15), and the reconnect bug between the two (#13). |
| Dark mode                           | Yes, with bugs          | **Keep**    | #14, #54, #119 | WPF `ThemeMode="Dark"` handles controls. Verify the title bar and dropdowns on first open.                                |
| Adaptive layout                     | Yes                     | **Keep**    | #16            |                                                                                                                           |
| Changelog view                      | Requested               | **Defer**   | #29            |                                                                                                                           |
| Repository link in UI               | Requested               | **Keep**    | #114           | Cheap.                                                                                                                    |
| Unsaved changes warning, undo       | Requested               | **Improve** | #23            | Build it in from the start, not later.                                                                                    |
| Command-line arguments (`--config`) | Requested               | **Keep**    | #126           | Needed for development without touching the real config.                                                                  |
| Config never needs manual creation  | Broken (#17)            | **Keep**    | #17            | Missing file = defaults, created on first save.                                                                           |
| Config data safety                  | Lost on bad input (#48) | **Improve** | #48            | Corrupt files are moved aside, never overwritten. Implemented and tested.                                                 |
| UI startup time                     | Slow (#32, #46)         | **Keep**    | #32, #46       | Load config and devices off the UI thread.                                                                                |

## 8. Updates and installer

| Feature                        | MAVC                        | MAVC-NG         | Issues | Notes                                                                                                                           |
| ------------------------------ | --------------------------- | --------------- | ------ | ------------------------------------------------------------------------------------------------------------------------------- |
| Update check on start          | Yes                         | **Keep**        | —      |                                                                                                                                 |
| Automatic download and install | Yes                         | **Improve**     | #104   | Verify a published SHA-256 before running. Ask the running app to exit cleanly first. Quote every path passed to the installer. |
| Installer                      | Visual Studio Setup project | **Improve**     | #94    | WiX or MSIX. No Visual Studio project type.                                                                                     |
| Release automation             | Manual                      | **Keep** (goal) | #72    | GitHub Actions: build firmware, app and tests, then attach the installer to a release.                                          |

## 9. Reliability issues from the old code

These are the bugs that must not come back. Each one has a test or a check planned.

| Issue    | What went wrong                          | How MAVC-NG avoids it                                                                            |
| -------- | ---------------------------------------- | ------------------------------------------------------------------------------------------------ |
| #39      | No control after sleep or hibernation    | Re-resolve audio sessions on every change. Reconnect the port after resume.                      |
| #40      | Focused and other-apps lost apps         | Sessions are looked up for each change, not cached for long.                                     |
| #41      | Fast knob movements not registered       | Latest-value queue per knob, so the last value always wins. Higher baud rate.                    |
| #38, #96 | CPU and memory creep                     | Single worker thread, no per-event allocation in the hot path, bounded frame buffer.             |
| #134     | Freezes on malformed input               | Parser never blocks. Malformed frames are dropped, and the parser resynchronises at `#`. Tested. |
| #41, #62 | Polling rate tuned by hand               | Firmware sends only on change, rate-limited to 50 frames per second.                             |
| #48      | Refresh deleted the config               | Refresh never writes config. Corrupt configs are kept.                                           |
| #80      | Two instances                            | Named mutex.                                                                                     |
| #81      | Overlay redraw flood                     | Redraw cap.                                                                                      |
| #9, #12  | Focus function double entries and misses | One entry per target kind, adjusts all sessions.                                                 |

## 10. Lessons learned

1. **Never overwrite user data you failed to read.** MAVC lost settings this way (#48).
2. **Baud rate and throughput have to be calculated, not guessed.** 9600 baud cannot carry five knobs.
3. **Hardcoded ports and paths cause support load.** #17, #135, and #124 all come from this.
4. **Two processes that have to start in order cause bugs.** #13, #15, #36, #42. One process removes the whole class.
5. **Mapping logic duplicated in firmware, agent and UI drifts.** #46 reverse-order bug. One source of truth.
6. **Features that were frozen in code rot.** The config-to-mixer work (#138) is still commented out. Ship only what is tested end to end.
7. **Measure startup.** Load in the background, and check the time on a cold start. #32 and #46 both involve startup.
8. **Designer-generated UI code is painful to merge and to review.** The reason for the rewrite; keep the UI in plain XAML.
9. **Dark mode needs the title bar and every dropdown checked on first open.** #14, #54, #119.
10. **Driver and hardware variants need documentation.** #45, #124.

## 11. What is not covered yet

- Whether the chip on the user's current board is CH340 or CP2102 (affects the driver note only).
- Real-hardware tests of the handshake, the port detection, and the knob responsiveness.
- The fullscreen overlay limit, which needs a test on a real game.

## 12. Priorities from the owner (this iteration)

The owner's priorities change the order. UI and UX come first, and the potentiometers must be reliable before anything else.

1. **Blacklist (ignore list).** Set up once, then never think about it again. Examples: Windows system sounds, notification sounds, and apps the user never wants on a knob. Entries are removed from the dropdowns, and optionally from the focused and other-apps functions (#125, #141). Open point: Windows system sounds run in their own audio session, and its process name must be confirmed on a real machine before the rule is written.
2. **Virtual knobs in the UI.** Sliders in the app that control the same targets as the physical knobs, so Windows volumes can be changed without opening the Windows mixer. A virtual knob and a physical knob drive the same target and stay in sync.
3. **Calibration / setup phase.** A guided step per potentiometer: the user turns each knob from minimum to maximum, and the app stores the real minimum and maximum raw reading. This fixes knobs that do not reach 0 or 100 and makes the mapping linear over the full travel. A "dead zone" setting can also remove jitter at the ends. Results are saved per knob in the config.
4. **Reliable potentiometers.** Calibration, filtering and hysteresis are tested with recorded raw data, not only with a live knob. Acceptance: no jitter at rest, no lost movement when turning fast, and a value that reaches 0 and 100 on every knob.
5. **UI and UX.** Clear status for the device (connected, port, firmware), one-click assignment of targets, visible live levels, undo for unsaved changes (#23), and clear error messages instead of silent failures. Parity with the old UI is the minimum, not the goal.

Each item above needs a design step before it is built. The order of work in the next iteration is: calibration data model and tests, blacklist model and tests, virtual knob view model, then the UI pass on top of those.
