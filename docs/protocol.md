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

## Compatibility

The format matches the original MAVC firmware. Old and new tools can talk to the same hardware.
