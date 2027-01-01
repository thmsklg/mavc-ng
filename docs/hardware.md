# Build a knob box

A knob box is an ESP32 board with a few potentiometers and a USB cable. You wire it, flash it from the app and it works. Plan an afternoon, plus the time to print or build a case.

![A light blue knob box with four silver knobs](images/box-four-knobs.jpg)

## Parts

| Part                         | Note                                                                                           |
| ---------------------------- | ---------------------------------------------------------------------------------------------- |
| ESP32 board                  | One with the classic ESP32, such as an ESP32-WROOM-32 board. Not an S2, S3 or C3.              |
| Potentiometers, 10 kΩ linear | One per knob, often sold as "B10K". Five is the default, twelve the most a box can read.       |
| Knob caps                    | To fit the potentiometers' shafts.                                                             |
| USB **data** cable           | A cable that only charges does not work.                                                       |
| Wire                         | A breadboard and jumper cables to try it out, then solder.                                     |
| Case                         | Print the [3D model on Onshape][case], or build your own. A metal case must not touch any pin. |

<img src="images/enclosure.jpg" width="420" alt="3D model of the case for five knobs">

The original project also has a [KiCad circuit board](https://github.com/DavidGitter/multi-app-volume-control/tree/main/hardware/pcb) with four potentiometer connectors.

## Wiring

![Wiring: the outer pins of each knob go to 3.3 V and GND, the middle pin to a GPIO](images/wiring.svg)

Each potentiometer has three pins. The two outer ones go to **3.3 V** and **GND**, the middle one (the wiper) to its own pin on the board:

| Knob | GPIO    |
| ---- | ------- |
| 1    | 36 (VP) |
| 2    | 39 (VN) |
| 3    | 34      |
| 4    | 35      |
| 5    | 32      |

Use 3.3 V, never 5 V: more than 3.3 V on a pin can damage the board.

## First start

1. Plug in the box and start MAVC-NG.
2. Open **Settings > Hardware** and click **Flash firmware…** It takes about half a minute. The first time, the app downloads Espressif's flashing tool (about 65 MB).
3. Turn each knob. The table on the same page shows how each one moves.
4. Click **Calibrate knobs…**, then **Quick setup**. Point every knob at its middle and press **Next**, turn them all the way down, then all the way up. The last two steps end by themselves once the knobs stand still.

You can change all of this on the same page later. It is stored in the box or the app, so the code stays as it is.

## Something is off

| What you see                               | What to do                                                                                                                                    |
| ------------------------------------------ | --------------------------------------------------------------------------------------------------------------------------------------------- |
| The app does not find the box              | Try another USB cable, then **USB driver** under **Settings > Hardware**, which installs the CP2102 driver. A CH340 board needs WCH's driver. |
| A knob turns the wrong way                 | Switch on **Reverse** for it.                                                                                                                 |
| The knobs are numbered from the wrong side | Switch on **Number the knobs from the right**.                                                                                                |
| A knob stops below 100%                    | Calibrate it. The ESP32 reads less exactly near 3.3 V, so this is normal.                                                                     |
| A knob in the middle does not show 50%     | Calibrate it and press **Set the middle** while the knob points where its middle should be.                                                   |
| A knob jumps around by itself              | Nothing is wired to its pin, or a wire is loose. Set the number of knobs to what the box really has.                                          |
| You do not know which pin a knob is on     | Open its pin list and turn the knob. A dot shows the pin that moves.                                                                          |

## Other pins

Choose the pin of each knob under **Settings > Hardware > Knobs**. These work:

| GPIO                   | Note                                                                  |
| ---------------------- | --------------------------------------------------------------------- |
| 32, 33, 34, 35, 36, 39 | The best choice (ADC1).                                               |
| 25, 26, 27, 14, 13, 4  | Work too (ADC2), but would stop if the firmware ever used Wi-Fi.      |
| 0, 2, 5, 12, 15        | Not offered: a knob on one of these can stop the board from starting. |

## The D1 mini box

One four-knob box uses an ESP32 D1 mini and powers each knob from a GPIO pin instead of the 3.3 V pin. Choose **D1 mini (GPIO power)** under **Settings > Hardware > Wiring**, and set the app to four knobs.

Seen from the front, with the USB socket at the top:

| Knob             | Middle pin (read) | Power    |
| ---------------- | ----------------- | -------- |
| 1 (top left)     | 34                | 14 (TMS) |
| 2 (top right)    | 35                | 32       |
| 3 (bottom left)  | 39 (SVN)          | 33       |
| 4 (bottom right) | 36 (SVP)          | 18       |

Two of the knobs may turn the wrong way: switch on **Reverse** for them.

A box that was just flashed picks the wiring it seems to have. The app warns you when your choice does not match, but your choice always wins. The check needs potentiometers of about 10 kΩ.

[case]: https://cad.onshape.com/documents/5ffa0c9a4a0624405ba3f11a/w/74ab854dac569970bdac967b/e/eaadf4beddb6a9399efad458?configuration=List_6siHP9dlbs5XRg%3DDefault
