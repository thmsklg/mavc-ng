# Wire protocol

The knob box streams ASCII frames over USB serial at 115200 baud.

```
<letter>,<value>#
```

| Part     | Meaning                                               |
| -------- | ----------------------------------------------------- |
| `letter` | Knob index: `A` = knob 1, `B` = knob 2, ... up to `P` |
| `,`      | Separator                                             |
| `value`  | Decimal integer 0–100, no padding, no sign            |
| `#`      | Frame end                                             |

Example stream: `A,57#B,0#C,100#`

## Behaviour

- The firmware sends a frame only when a knob's smoothed, mapped value changes.
- Frames are rate-limited to one every 20 ms.
- The desktop app ignores malformed frames and resynchronises at the next `#`. A frame longer than 16 characters is discarded.

## Commands and replies (protocol version 2)

The app can also write to the knob box. Commands are ASCII and end with `#`; the box ignores anything it does not know, and
the app ignores replies it does not know, so old and new tools can share the hardware.

| App sends          | Box answers                                  | Meaning                                                                                                             |
| ------------------ | -------------------------------------------- | ------------------------------------------------------------------------------------------------------------------- |
| `?#`               | `V,2#` then `W,36,39,34,35,32#`              | Who are you: protocol version, then the pin of each knob in knob order                                              |
| `W,36,39,34#`      | `W,36,39,34#`                                | Set the pins. The box checks them, stores them in flash and answers with the map it uses (the old one when refused) |
| `S,1#` (every 1 s) | `R,36:54,39:0,...#` about ten times a second | Live position (percent) of every allowed pin, for three seconds; `S,0#` stops it                                    |

`?#` also makes the box send every knob's position again. `V`, `W`, `S` and `R` are not knob letters (`A` to `P`), so they never
clash with knob frames. A pin list is refused when it is empty, has a pin that is not allowed or one twice, or is longer than 16.
The allowed pins and the wiring are in [hardware.md](hardware.md).

Firmware older than version 2 answers `?#` with `V,1#` only; the app then shows that pins cannot be changed.

## Compatibility

The knob frames match the original MAVC firmware. Old and new tools can talk to the same hardware.
