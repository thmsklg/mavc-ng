#pragma once
#include <stddef.h>

/**
 * Which GPIO pin each knob is wired to, and how the app sets it.
 *
 * The app sends "W,36,39,34,35,32#" (one pin per knob, in knob order). The board checks it, stores it in flash and
 * answers with the same frame. The pins are the ones the ESP32 can read as analog inputs without Wi-Fi: GPIO 32-36
 * and 39 on ADC1, and 25, 26, 27, 14, 13 and 4 on ADC2 (the firmware does not use Wi-Fi, so ADC2 works).
 * Boot pins (0, 2, 5, 12, 15) are left out on purpose: a knob wired to them can stop the board from starting.
 */
namespace pins {

constexpr int MAX_KNOBS = 16;
constexpr int DEFAULT_PINS[] = {36, 39, 34, 35, 32};
constexpr int DEFAULT_COUNT = sizeof(DEFAULT_PINS) / sizeof(DEFAULT_PINS[0]);
/// The only list of the pins a knob can use. The app has none of its own: it takes them from the live readings, in this
/// order, and offers the first ones as the standard pins. So the default pins come first.
constexpr int ALLOWED_PINS[] = {36, 39, 34, 35, 32, 33, 25, 26, 27, 14, 13, 4};

inline bool isAllowed(int pin) {
    for (int allowed : ALLOWED_PINS)
        if (allowed == pin) return true;
    return false;
}

/// Reads "36,39,34" (the text after "W,"). Returns how many pins it holds, or 0 when anything is wrong:
/// empty, not a number, a pin that is not allowed, a pin used twice, or more than MAX_KNOBS.
inline int parse(const char* text, int* out, int maxCount) {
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
        if (count >= maxCount || !isAllowed(value)) return 0;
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

/// How many pins can be offered: the length of ALLOWED_PINS.
constexpr int ALLOWED_COUNT = sizeof(ALLOWED_PINS) / sizeof(ALLOWED_PINS[0]);

/// Writes the live reading of every allowed pin as "R,36:54,39:0,...#" (percent, in ALLOWED_PINS order).
/// The app asks for this while its pin list is open, so you can turn a knob and see which pin it is on.
/// Returns the length, or 0 when buf is too small.
inline int formatReadings(char* buf, size_t capacity, const int* percent) {
    size_t n = 0;
    if (capacity < 4) return 0;
    buf[n++] = 'R';
    for (int i = 0; i < ALLOWED_COUNT; i++) {
        int pin = ALLOWED_PINS[i];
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
