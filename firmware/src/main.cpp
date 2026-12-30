/**
 * MAVC-NG knob box firmware (ESP32).
 *
 * Reads the potentiometers and
 * streams changed values over USB serial as "<letter>,<value>#" frames.
 * See include/protocol.h for the wire format.
 */
#include <Arduino.h>
#include <Preferences.h>
#include <driver/gpio.h>
#include "knob_filter.h"
#include "pin_config.h"
#include "protocol.h"
#include "scan_window.h"
#include "temporal_lock.h"

// How this box is wired: chosen in the app and kept in flash; until then the one it seems to have (see pin_config.h).
int wiring = 0;
int detectedWiring = 0;
pins::Pins usablePins;

// Which pin each knob is on. Chosen in the app, kept in flash, and the wiring's own until then.
int knobPins[pins::MAX_KNOBS];
int knobCount = 0;
Preferences prefs;

constexpr uint32_t SERIAL_BAUD = 115200;
constexpr uint32_t SAMPLE_INTERVAL_MS = 10;     // ~100 Hz sampling
constexpr uint32_t MIN_SEND_INTERVAL_MS = 20;   // cap on frames per second

KnobFilter filters[pins::MAX_KNOBS];
// Same rule as the original MAVC: a move of 2% opens the gate for 2 s, and jitter below 2% is ignored.
TemporalLock locks[pins::MAX_KNOBS];
int lastSent[pins::MAX_KNOBS];

/// Starts every knob afresh: no filtered value yet and nothing sent.
void resetKnobs() {
    for (int i = 0; i < pins::MAX_KNOBS; i++) {
        filters[i] = KnobFilter();
        locks[i] = TemporalLock(2, 2000);
        lastSent[i] = -1;
    }
}

/// Reads the stored pins. Without a valid stored list the defaults are used.
void loadPins() {
    prefs.begin("mavc", true);
    char text[80] = "";
    prefs.getString("pins", text, sizeof(text));
    prefs.end();
    knobCount = pins::parse(text, knobPins, pins::MAX_KNOBS, usablePins);
    if (knobCount == 0) {
        const pins::Pins& knobs = pins::WIRINGS[wiring].knobs;
        knobCount = knobs.count;
        for (int i = 0; i < knobCount; i++) knobPins[i] = knobs.pin[i];
    }
}

/// While the app's pin list is open, it asks ("S,1#", again every second) for a live reading of every pin, so you can
/// turn a knob and see which pin it is on. See scan_window.h: it stops by itself a few seconds after the last request, and
/// never runs longer than a minute at a time.
ScanWindow scan;
uint32_t lastScanMs = 0;

/// Sends the live reading of every allowed pin ("R,36:54,39:0,...#").
void sendReadings() {
    int percent[pins::MAX_KNOBS];
    for (int i = 0; i < usablePins.count; i++)
        percent[i] = analogRead(usablePins.pin[i]) * 100 / 4095;
    char frame[160];
    if (pins::formatReadings(frame, sizeof(frame), usablePins, percent) > 0) Serial.print(frame);
}

/// Sends the pin map ("W,36,39,34,35,32#").
void sendPins() {
    char frame[80];
    if (pins::format(frame, sizeof(frame), knobPins, knobCount) > 0) Serial.print(frame);
}

/// Applies a pin list from the app ("36,39,34"), stores it and answers with the map now in use.
/// A list that is not valid changes nothing; the answer then shows the map still in use.
void setPins(const char* list) {
    int next[pins::MAX_KNOBS];
    int count = pins::parse(list, next, pins::MAX_KNOBS, usablePins);
    if (count > 0) {
        for (int i = 0; i < count; i++) knobPins[i] = next[i];
        knobCount = count;
        prefs.begin("mavc", false);
        prefs.putString("pins", list);
        prefs.end();
        resetKnobs();
    }
    sendPins();
}

/// True when something holds the pin low against the weak pull-up inside the ESP32.
bool pulledLow(int pin) {
    pinMode(pin, INPUT_PULLUP);
    delay(2);   // a pin with nothing on it needs a moment to rise
    bool low = digitalRead(pin) == LOW;
    pinMode(pin, INPUT);
    return low;
}

/// Takes a wiring into use: which pins the knobs can use, and switching on the pins that power them, if any.
/// At the weakest drive strength: a 10 k potentiometer needs only 0.3 mA, and with the wrong wiring chosen it does no harm.
void useWiring(int next) {
    const pins::Pins& before = pins::WIRINGS[wiring].power;
    for (int i = 0; i < before.count; i++) pinMode(before.pin[i], INPUT);
    wiring = next;
    usablePins = pins::usable(pins::WIRINGS[wiring]);
    const pins::Pins& power = pins::WIRINGS[wiring].power;
    for (int i = 0; i < power.count; i++) {
        pinMode(power.pin[i], OUTPUT);
        gpio_set_drive_capability(static_cast<gpio_num_t>(power.pin[i]), GPIO_DRIVE_CAP_0);
        digitalWrite(power.pin[i], HIGH);
    }
    if (power.count > 0) delay(10);   // the filters should not start with a knob that has no power yet
}

/// Sends the wiring in use, the one detected and the name of each.
void sendWirings() {
    char frame[160];
    if (pins::formatWirings(frame, sizeof(frame), wiring, detectedWiring) > 0) Serial.print(frame);
}

/// Applies the wiring chosen in the app and stores it. The knobs go to that wiring's own pins.
void setWiring(int next) {
    if (next >= 0 && next < pins::WIRING_COUNT) {
        prefs.begin("mavc", false);
        prefs.putInt("wiring", next);
        if (next != wiring) prefs.remove("pins");
        prefs.end();
        useWiring(next);
        loadPins();
        resetKnobs();
    }
    sendWirings();
    sendPins();
}

void setup() {
    detectedWiring = pins::detect(pulledLow);
    prefs.begin("mavc", true);
    int stored = prefs.getInt("wiring", -1);
    prefs.end();
    useWiring(stored >= 0 && stored < pins::WIRING_COUNT ? stored : detectedWiring);
    Serial.begin(SERIAL_BAUD);
    analogReadResolution(12);
    resetKnobs();
    loadPins();
}

void loop() {
    static uint32_t lastSampleMs = 0;
    static uint32_t lastSendMs = 0;

    // Commands from the app: "?" asks who we are (used for automatic port detection), "W,<pins>#" sets the pins, "T,<n>#" the wiring.
    static char command[80];
    static int commandLength = 0;
    while (Serial.available() > 0) {
        char c = static_cast<char>(Serial.read());
        if (c == protocol::QUERY_IDENTITY) {
            Serial.print(protocol::IDENTITY_REPLY);
            sendWirings();
            sendPins();
            // A newly connected app has no values yet: send every knob's current position again.
            for (int i = 0; i < pins::MAX_KNOBS; i++) {
                lastSent[i] = -1;
                locks[i] = TemporalLock(2, 2000);
            }
        } else if (c == protocol::FRAME_END) {
            command[commandLength] = '\0';
            if (commandLength > 2 && command[0] == protocol::PINS_FRAME && command[1] == protocol::SEPARATOR) setPins(command + 2);
            else if (commandLength == 3 && command[0] == protocol::WIRING_FRAME && command[1] == protocol::SEPARATOR) setWiring(command[2] - '0');
            else if (commandLength == 3 && command[0] == protocol::SCAN_FRAME && command[1] == protocol::SEPARATOR)
            {
                if (command[2] == '1') scan.request(millis());
                else scan.stop();
            }
            commandLength = 0;
        } else if (commandLength < static_cast<int>(sizeof(command)) - 1) {
            command[commandLength++] = c;
        } else {
            commandLength = 0;   // too long to be a command: start again at the next one
        }
    }

    uint32_t now = millis();
    if (now - lastSampleMs < SAMPLE_INTERVAL_MS) {
        return;
    }
    lastSampleMs = now;

    // Start after the knob that was sent last: raw readings change often, and one knob must not keep the others waiting.
    static int firstKnob = 0;
    const int start = firstKnob;
    for (int n = 0; n < knobCount; n++) {
        const int i = (start + n) % knobCount;
        // The lock judges the percentage; what is sent is the raw reading behind it.
        const int percent = filters[i].update(analogRead(knobPins[i]));
        const int raw = filters[i].rawOutput();
        if (!filters[i].hasOutput() || raw == lastSent[i] || !locks[i].allow(percent, now)) {
            continue;
        }
        if (now - lastSendMs < MIN_SEND_INTERVAL_MS) {
            continue;  // try again on the next sample
        }

        char frame[12];
        protocol::encodeFrame(frame, i, raw);
        Serial.print(frame);
        firstKnob = i + 1;
        lastSent[i] = raw;
        lastSendMs = now;
    }

    if (scan.active(now) && now - lastScanMs >= 100) {
        lastScanMs = now;
        sendReadings();
    }
}
