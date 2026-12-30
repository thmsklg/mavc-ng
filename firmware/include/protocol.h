#pragma once
#include <stdint.h>

/**
 * Wire protocol between the knob box and the desktop app.
 *
 * Frames are ASCII and '#'-terminated:   <letter>,<value>#
 *   letter : 'a' + knob index  (a = knob 0, b = knob 1, ...)
 *   value  : 0..4095           (the filtered 12-bit ADC reading, decimal, no padding)
 * Example stream:  a,2314#b,0#c,4095#
 *
 * The frames look like those of the original MAVC firmware, which sends 0..100 with uppercase letters
 * (as did versions 1 to 3 here). The lowercase letters keep an app that expects percent from misreading raw readings.
 */
namespace protocol {

constexpr char FRAME_END = '#';
constexpr char SEPARATOR = ',';
constexpr char FIRST_KNOB = 'a';
constexpr int MAX_KNOBS = 16;  // 'a'..'p'

/// Identity query sent by the app ("?#") and the reply the firmware sends back.
/// "V" is not a knob letter, so older tools ignore the reply.
constexpr char QUERY_IDENTITY = '?';
constexpr const char* IDENTITY_REPLY = "V,4#";
constexpr int PROTOCOL_VERSION = 4;

/// Version 4 sends the raw ADC reading in knob frames instead of percent, with lowercase knob letters.

/// Version 2 adds the pin map: the reply to "?#" is followed by "W,36,39,34,35,32#", and the app can send the same
/// kind of frame to set the pins (see pin_config.h). "W" is not a knob letter, so older tools ignore it.
constexpr char PINS_FRAME = 'W';

/// "S,1#" asks for a live reading of every pin ("R,36:54,39:0,...#", about ten a second, for three seconds); "S,0#" stops it.
constexpr char SCAN_FRAME = 'S';
constexpr char READINGS_FRAME = 'R';

/// Version 3 adds the wiring: the reply to "?#" also has "T,<used>,<detected>,<name>,<name>...#", and "T,1#" chooses one.
constexpr char WIRING_FRAME = 'T';

/// Writes one frame into buf (must hold at least 12 bytes). Returns length written.
inline int encodeFrame(char* buf, int knobIndex, int value) {
    int n = 0;
    buf[n++] = static_cast<char>(FIRST_KNOB + knobIndex);
    buf[n++] = SEPARATOR;
    int divisor = 1;
    while (value / divisor >= 10) divisor *= 10;
    for (; divisor > 0; divisor /= 10) buf[n++] = static_cast<char>('0' + value / divisor % 10);
    buf[n++] = FRAME_END;
    buf[n] = '\0';
    return n;
}

}  // namespace protocol
