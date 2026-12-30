# Hardware

## Bill of materials (defaults)

- ESP32 development board: _upesy_wroom_ (ESP32-WROOM-32), or another board with the classic ESP32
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

## Pin types and odd readings

The ESP32 has two analogue converters, and a few facts about them explain most odd readings:

- **ADC1 is the safe choice.** Prefer pins 32, 33, 34, 35, 36 and 39. ADC2 pins (25, 26, 27, 14, 13, 4) also work here, but they are
  less proven on some boards, and they stop working altogether if Wi-Fi is ever added to the firmware.
- **Input-only pins have no pull resistors.** Pins 34, 35, 36 and 39 cannot pull themselves up or down. A pin with nothing wired to it
  floats and shows random values. That is why a box with fewer knobs than pins should only use the pins that really have a knob.
- **A knob may not reach 100%.** The ESP32's converter is not linear, and it flattens near the top of its range. With the default
  setting it reads about 0.1 V to 3.1 V correctly, so a knob wired between 0 V and 3.3 V can top out below 100%. A supply that is
  not exactly 3.3 V, or a knob wired to something else, moves the range further.
- **The fix is calibration**: the app's Calibrate page records each knob's real minimum and maximum, so 100% matches that knob.
- **Finding out what a pin does:** open a pin list in Settings > Hardware > Knob pins (needs the current firmware). It shows the live
  position of every pin; turn a knob to see which pin moves, and turn it to both ends to see the range it really covers.

## Wiring per potentiometer

- Outer pin 1 → 3.3 V
- Outer pin 2 → GND
- Wiper → the GPIO from the table above

## ESP32 D1 mini, knobs powered by GPIO pins

One four-knob box uses an ESP32 D1 mini and does not take the potentiometers' supply from the 3.3 V pin: each one gets it
from a GPIO pin of its own. Choose **D1 mini (GPIO power)** under Settings > Hardware > Wiring; the box then switches those pins on.

Seen from the front, with the USB socket at the top:

| Knob             | Wiper (read)  | Supply (switched on) |
| ---------------- | ------------- | -------------------- |
| 1 (top left)     | GPIO 34       | GPIO 14 (TMS)        |
| 2 (top right)    | GPIO 35       | GPIO 32              |
| 3 (bottom left)  | GPIO 39 (SVN) | GPIO 33              |
| 4 (bottom right) | GPIO 36 (SVP) | GPIO 18              |

- Use exactly four knobs in the app. The supply pins are not offered for a knob.
- Two knobs may turn the wrong way round. Switch on **Reverse** for them under Settings > Hardware.
- A box nobody has chosen a wiring for (a new one, or one just flashed) starts with the wiring it seems to have. The app warns
  when your choice does not match it. The check needs potentiometers of about 10 kΩ; your choice always wins.

The wire format, including how the app sets the pins and reads the live pin positions, is in [protocol.md](protocol.md).
