# Hardware

## Bill of materials (defaults)

- ESP32 development board, _upesy_wroom_ (ESP32-WROOM-32)
- 5 × linear potentiometer, 10 kΩ
- USB cable

## Default pin map

| Knob | GPIO    | ADC  |
| ---- | ------- | ---- |
| 1    | 36 (VP) | ADC1 |
| 2    | 39 (VN) | ADC1 |
| 3    | 34      | ADC1 |
| 4    | 35      | ADC1 |
| 5    | 32      | ADC1 |

These are the defaults. Another layout is chosen in the app under Settings > Hardware > Knob pins: one pin per knob,
stored in the knob box itself. It needs the firmware from protocol version 2 on; an older box keeps its fixed pins until
it is flashed again.

Pins a knob can use (the ones the ESP32 reads as analog inputs):

| ADC  | GPIO                   | Note                                                                                  |
| ---- | ---------------------- | ------------------------------------------------------------------------------------- |
| ADC1 | 32, 33, 34, 35, 36, 39 | 34, 35, 36 and 39 are input-only, which is fine for a knob                            |
| ADC2 | 25, 26, 27, 14, 13, 4  | Usable because the firmware does not use Wi-Fi (ADC2 stops working while Wi-Fi is on) |

The boot pins 0, 2, 5, 12 and 15 are not offered: a knob wired to one of them can stop the board from starting.

## Wiring per potentiometer

- Outer pin 1 → 3.3 V
- Outer pin 2 → GND
- Wiper → the GPIO from the table above

The wire format, including how the app sets the pins and reads the live pin positions, is in [protocol.md](protocol.md).
