#pragma once
#include <stddef.h>
#include <stdio.h>

/**
 * Which GPIO pin each knob is wired to, and how the app sets it.
 *
 * The app sends "W,36,39,34,35,32#" (one pin per knob, in knob order). The board checks it, stores it in flash and
 * answers with the same frame.
 */
namespace pins {

constexpr int MAX_KNOBS = 16;

/// Every pin a knob can be read on: the ones the ESP32 can read as analog inputs without Wi-Fi. GPIO 32-36 and 39 are on
/// ADC1, the others on ADC2 (the firmware does not use Wi-Fi, so ADC2 works). Boot pins (0, 2, 5, 12, 15) are left out on
/// purpose: a knob wired to them can stop the board from starting.
/// This is the only list. The app has none of its own: it takes the pins from the live readings (see usable()).
constexpr int KNOB_PINS[] = {36, 39, 34, 35, 32, 33, 25, 26, 27, 14, 13, 4};
constexpr int KNOB_PIN_COUNT = sizeof(KNOB_PINS) / sizeof(KNOB_PINS[0]);

/// A list of pins.
struct Pins {
    int pin[MAX_KNOBS];
    int count;

    bool has(int wanted) const {
        for (int i = 0; i < count; i++)
            if (pin[i] == wanted) return true;
        return false;
    }
};

/// How a knob box is wired: the pin of each knob, and the pins that power the knobs, if any.
struct Wiring {
    const char* name;   // shown in the app; no commas
    Pins knobs;
    Pins power;
};

/// Every wiring there is, chosen in the app under Settings > Hardware. The app takes this list from the box, so a new one
/// is only added here.
constexpr Wiring WIRINGS[] = {
    // The knobs get their power from the 3.3 V pin.
    {"Standard (3.3 V pin)", {{36, 39, 34, 35, 32}, 5}, {{}, 0}},
    // The four-knob box where each knob gets its 3.3 V from a GPIO pin of its own (see docs/hardware.md).
    // Knob 1 to 4: top left, top right, bottom left, bottom right, seen from the front with the USB socket at the top.
    {"D1 mini (GPIO power)", {{34, 35, 39, 36}, 4}, {{14, 32, 33, 18}, 4}},
};
constexpr int WIRING_COUNT = sizeof(WIRINGS) / sizeof(WIRINGS[0]);

/// Finds out which wiring this box seems to have. pulledLow(pin) tells whether something holds the pin low against the weak
/// pull-up. A supply pin is: it is connected to ground through its potentiometer. On a standard box they never all are,
/// because GPIO 18 cannot read a knob, so nothing is connected to it.
template <typename PulledLow>
int detect(PulledLow pulledLow) {
    for (int w = 1; w < WIRING_COUNT; w++) {
        bool all = true;
        for (int i = 0; i < WIRINGS[w].power.count; i++) all = all && pulledLow(WIRINGS[w].power.pin[i]);
        if (all) return w;
    }
    return 0;
}

/// Writes "T,0,1,Standard (3.3 V pin),D1 mini (GPIO power)#": the wiring in use, the one detected, and the name of each.
/// Returns the length, or 0 when buf is too small.
inline int formatWirings(char* buf, size_t capacity, int used, int detected) {
    int n = snprintf(buf, capacity, "T,%d,%d", used, detected);
    for (int i = 0; i < WIRING_COUNT && n < static_cast<int>(capacity); i++)
        n += snprintf(buf + n, capacity - n, ",%s", WIRINGS[i].name);
    if (n + 1 >= static_cast<int>(capacity)) return 0;
    buf[n++] = '#';
    buf[n] = '\0';
    return n;
}

/// The pins a knob can use on this box. Its own knob pins come first, because the app offers the first ones as the standard
/// pins. A pin that powers a knob is left out: reading it would switch that knob off.
inline Pins usable(const Wiring& box) {
    Pins all = box.knobs;
    for (int pin : KNOB_PINS)
        if (!all.has(pin) && !box.power.has(pin)) all.pin[all.count++] = pin;
    return all;
}

/// Reads "36,39,34" (the text after "W,"). Returns how many pins it holds, or 0 when anything is wrong:
/// empty, not a number, a pin that is not allowed, a pin used twice, or more than MAX_KNOBS.
inline int parse(const char* text, int* out, int maxCount, const Pins& allowed) {
    int count = 0;
    const char* p = text;
    while (true) {
        if (*p < '0' || *p > '9') return 0;
        int value = 0;
        while (*p >= '0' && *p <= '9') {
            value = value * 10 + (*p - '0');
            if (value > 99) return 0;
            p++;
        }
        if (count >= maxCount || !allowed.has(value)) return 0;
        for (int i = 0; i < count; i++)
            if (out[i] == value) return 0;
        out[count++] = value;
        if (*p == '\0') return count;
        if (*p != ',') return 0;
        p++;
    }
}

/// Writes "W,36,39,34#" into buf. Returns the length, or 0 when buf is too small.
inline int format(char* buf, size_t capacity, const int* pinList, int count) {
    size_t n = 0;
    if (capacity < 4) return 0;
    buf[n++] = 'W';
    for (int i = 0; i < count; i++) {
        if (n + 5 >= capacity) return 0;
        buf[n++] = ',';
        if (pinList[i] >= 10) buf[n++] = static_cast<char>('0' + pinList[i] / 10);
        buf[n++] = static_cast<char>('0' + pinList[i] % 10);
    }
    buf[n++] = '#';
    buf[n] = '\0';
    return static_cast<int>(n);
}

/// Writes the live reading of every allowed pin as "R,36:54,39:0,...#" (percent, in the order of the list).
/// The app asks for this while its pin list is open, so you can turn a knob and see which pin it is on.
/// Returns the length, or 0 when buf is too small.
inline int formatReadings(char* buf, size_t capacity, const Pins& allowed, const int* percent) {
    size_t n = 0;
    if (capacity < 4) return 0;
    buf[n++] = 'R';
    for (int i = 0; i < allowed.count; i++) {
        int pin = allowed.pin[i];
        int value = percent[i] < 0 ? 0 : (percent[i] > 100 ? 100 : percent[i]);
        if (n + 11 >= capacity) return 0;
        buf[n++] = ',';
        buf[n++] = static_cast<char>('0' + pin / 10);
        buf[n++] = static_cast<char>('0' + pin % 10);
        if (pin < 10) { buf[n - 2] = buf[n - 1]; n--; }
        buf[n++] = ':';
        if (value >= 100) { buf[n++] = '1'; buf[n++] = '0'; buf[n++] = '0'; }
        else if (value >= 10) { buf[n++] = static_cast<char>('0' + value / 10); buf[n++] = static_cast<char>('0' + value % 10); }
        else { buf[n++] = static_cast<char>('0' + value); }
    }
    buf[n++] = '#';
    buf[n] = '\0';
    return static_cast<int>(n);
}

}  // namespace pins
