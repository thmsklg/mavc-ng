#pragma once
#include <stdint.h>

/**
 * When the live pin readings may run (the app's "scan mode").
 *
 * The app asks with "S,1#" when its pin list opens and again every second while it stays open. The scan only runs
 * while those requests keep coming: it stops KEEPALIVE_MS after the last one, so a closed app, a pulled cable or a
 * crashed program never leaves the box streaming. One scan also never runs longer than MAX_MS, however many requests
 * arrive; after that it stays off until the requests have stopped for a moment and a new one starts afresh.
 * "S,0#" stops it at once. Times are milliseconds from millis(); wrap-around is handled.
 */
class ScanWindow {
public:
    static constexpr uint32_t KEEPALIVE_MS = 3000;
    static constexpr uint32_t MAX_MS = 60000;

    /// A scan request arrived at time `now`.
    void request(uint32_t now) {
        active(now);   // brings the state up to date first: a scan that ran too long is capped now
        if (capped_) {
            // Too long already: only a pause in the requests starts it again.
            bool paused = (now - lastRequest_) > KEEPALIVE_MS;
            lastRequest_ = now;
            if (!paused) return;
            capped_ = false;
            running_ = false;
        }
        lastRequest_ = now;
        if (!active(now)) {
            running_ = true;
            started_ = now;
        }
    }

    /// "S,0#": stop at once.
    void stop() {
        running_ = false;
        capped_ = false;
    }

    /// Whether readings may be sent at time `now`.
    bool active(uint32_t now) {
        if (!running_) return false;
        if ((now - started_) >= MAX_MS) {
            running_ = false;
            capped_ = true;
            return false;
        }
        if ((now - lastRequest_) > KEEPALIVE_MS) {
            running_ = false;
            return false;
        }
        return true;
    }

private:
    bool running_ = false;
    bool capped_ = false;
    uint32_t started_ = 0;
    uint32_t lastRequest_ = 0;
};
