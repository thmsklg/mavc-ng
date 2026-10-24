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

Only ADC1 pins are used. ADC2 pins stop working while Wi-Fi is active, and the firmware does not use Wi-Fi.

## Wiring per potentiometer

- Outer pin 1 → 3.3 V
- Outer pin 2 → GND
- Wiper → the GPIO from the table above

## Open questions

- The number of knobs and their pins are fixed in `firmware/src/main.cpp`. They will move to a configuration once the protocol supports it.
