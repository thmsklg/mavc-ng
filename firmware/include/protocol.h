#pragma once
#include <stdint.h>

/**
 * Wire protocol between the knob box and the desktop app.
 *
 * Frames are ASCII and '#'-terminated:   <letter>,<value>#
 *   letter : 'A' + knob index  (A = knob 0, B = knob 1, ...)
 *   value  : 0..100            (decimal, no padding)
 * Example stream:  A,57#B,0#C,100#
 *
 * The format is identical to the original MAVC firmware so that the old and new
 * tools can talk to the same hardware while the migration is in progress.
 */
namespace protocol {

constexpr char FRAME_END = '#';
constexpr char SEPARATOR = ',';
constexpr char FIRST_KNOB = 'A';
constexpr int MAX_KNOBS = 16;  // 'A'..'P'

/// Identity query sent by the app ("?#") and the reply the firmware sends back.
/// "V" is not a knob letter, so older tools ignore the reply.
constexpr char QUERY_IDENTITY = '?';
constexpr const char* IDENTITY_REPLY = "V,3#";
constexpr int PROTOCOL_VERSION = 3;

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
    if (value >= 100) { buf[n++] = '1'; buf[n++] = '0'; buf[n++] = '0'; }
    else if (value >= 10) { buf[n++] = static_cast<char>('0' + value / 10); buf[n++] = static_cast<char>('0' + value % 10); }
    else { buf[n++] = static_cast<char>('0' + value); }
    buf[n++] = FRAME_END;
    buf[n] = '\0';
    return n;
}

}  // namespace protocol
