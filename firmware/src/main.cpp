/**
 * MAVC-NG knob box firmware (ESP32).
 *
 * Reads up to five potentiometers on ADC1 pins (safe with Wi-Fi enabled) and
 * streams changed values over USB serial as "<letter>,<value>#" frames.
 * See include/protocol.h for the wire format.
 */
#include <Arduino.h>
#include "knob_filter.h"
#include "protocol.h"
#include "temporal_lock.h"

// ADC1 pins only (see Espressif note: ADC2 is unusable while Wi-Fi is active).
constexpr int KNOB_PINS[] = {36, 39, 34, 35, 32};
constexpr int KNOB_COUNT = sizeof(KNOB_PINS) / sizeof(KNOB_PINS[0]);

constexpr uint32_t SERIAL_BAUD = 115200;
constexpr uint32_t SAMPLE_INTERVAL_MS = 10;     // ~100 Hz sampling
constexpr uint32_t MIN_SEND_INTERVAL_MS = 20;   // cap on frames per second

KnobFilter filters[KNOB_COUNT];
// Same rule as the original MAVC: a move of 2% opens the gate for 2 s, and jitter below 2% is ignored.
TemporalLock locks[KNOB_COUNT] = {TemporalLock(2, 2000), TemporalLock(2, 2000), TemporalLock(2, 2000), TemporalLock(2, 2000), TemporalLock(2, 2000)};
int lastSent[KNOB_COUNT];

void setup() {
    Serial.begin(SERIAL_BAUD);
    analogReadResolution(12);
    for (int i = 0; i < KNOB_COUNT; i++) {
        lastSent[i] = -1;
    }
}

void loop() {
    static uint32_t lastSampleMs = 0;
    static uint32_t lastSendMs = 0;

    // Answer identity queries from the app (used for automatic port detection).
    while (Serial.available() > 0) {
        if (Serial.read() == protocol::QUERY_IDENTITY) {
            Serial.print(protocol::IDENTITY_REPLY);
            // A newly connected app has no values yet: send every knob's current position again.
            for (int i = 0; i < KNOB_COUNT; i++) {
                lastSent[i] = -1;
                locks[i] = TemporalLock(2, 2000);
            }
        }
    }

    uint32_t now = millis();
    if (now - lastSampleMs < SAMPLE_INTERVAL_MS) {
        return;
    }
    lastSampleMs = now;

    for (int i = 0; i < KNOB_COUNT; i++) {
        int value = filters[i].update(analogRead(KNOB_PINS[i]));
        if (!filters[i].hasOutput() || value == lastSent[i] || !locks[i].allow(value, now)) {
            continue;
        }
        if (now - lastSendMs < MIN_SEND_INTERVAL_MS) {
            continue;  // try again on the next sample
        }

        char frame[12];
        protocol::encodeFrame(frame, i, value);
        Serial.print(frame);
        lastSent[i] = value;
        lastSendMs = now;
    }
}
