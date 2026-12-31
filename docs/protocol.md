# Wire protocol

The knob box streams ASCII frames over USB serial at 115200 baud.

```
<letter>,<value>#
```

| Part     | Meaning                                               |
| -------- | ----------------------------------------------------- |
| `letter` | Knob index: `a` = knob 1, `b` = knob 2, ... up to `p` |
| `,`      | Separator                                             |
| `value`  | Raw ADC reading 0–4095, no padding, no sign           |
| `#`      | Frame end                                             |

Example stream: `a,2314#b,0#c,4095#`

Before protocol version 4 the letters were uppercase and the value was a percentage, 0–100 (`A,57#`). The app reads both.
An app from before version 4 ignores the lowercase frames, so it does not mistake a raw reading for a percentage.

## Behaviour

- The firmware smooths each reading and ignores changes of less than 8 counts. It sends a frame when the result
  changes, but only after a move of 2% of the travel, and then for two seconds.
- Frames are rate-limited to one every 20 ms.
- The desktop app ignores malformed frames and resynchronises at the next `#`. A frame longer than 16 characters is discarded.

## Commands and replies (protocol version 4)

The app can also write to the knob box. Commands are ASCII and end with `#`; the box ignores anything it does not know, and
the app ignores replies it does not know, so an older box works with a newer app. An app from before version 4 ignores the knob frames of a version 4 box.

| App sends          | Box answers                                  | Meaning                                                                                                                                                                                      |
| ------------------ | -------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `?#`               | `V,4#`, `T,...#` then `W,36,39,34,35,32#`    | Who are you: protocol version, the wiring, then the pin of each knob in knob order                                                                                                           |
| `W,36,39,34#`      | `W,36,39,34#`                                | Set the pins. The box checks them, stores them in flash and answers with the map it uses (the old one when refused)                                                                          |
| `S,1#` (every 1 s) | `R,36:54,39:0,...#` about ten times a second | Scan mode: the live position (percent) of every allowed pin. `S,0#` stops it                                                                                                                 |
| `T,1#`             | `T,1,1,Standard,D1 mini#` then `W,...#`      | Choose the wiring by its number. The box stores it and goes to that wiring's own pins. The answer has the wiring in use, the one the box seems to have, and the name of each, counted from 0 |

`?#` also makes the box send every knob's position again. `V`, `T`, `W`, `S` and `R` are not knob letters (`A` to `P`), so they never
clash with knob frames. A pin list is refused when it is empty, has a pin that is not allowed or one twice, or is longer than 16.
The allowed pins and the wiring are in [hardware.md](hardware.md).

The box alone decides which pins are allowed (`firmware/include/pin_config.h`). The app asks for one live reading after it
connects and takes the pins from it: the list in Settings, and the first ones as the standard pins. The names of
the wirings come from the box too. A box with other pins or another wiring needs no change in the app.

Scan mode is safe by design. It only runs while `S,1#` keeps arriving: the box stops by itself three seconds after the last
one, so a closed app, a pulled cable or a crashed program cannot leave it streaming. One scan never runs longer than a minute,
however many requests arrive; after that it stays off until the requests have paused for a moment. The app asks only while a
pin list is open, stops with `S,0#` when it closes, and ends the scan itself after a minute. A frame is about 90 bytes, ten a
second, which is under a tenth of the serial line; knob frames are sent as usual in between.

When the box reports an older version than the firmware image in the app, the app reminds the user to flash it. So a change that users should flash needs a new protocol version.

Firmware older than version 2 answers `?#` with `V,1#` only; the app then shows that pins cannot be changed. Version 2 has no `T`; the wiring cannot be chosen then.

## Compatibility

The original MAVC firmware sends uppercase frames with percentages, at 9600 baud. A MAVC box therefore has
to be flashed once (see [Coming from MAVC](from-mavc.md)).
