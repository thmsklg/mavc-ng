#pragma once
#include <stdint.h>

/**
 * Port of the original MAVC TemporalTresholdLock.
 *
 * The lock opens when a knob moves by at least `unlockDiff` from the last value that got through.
 * While it is open, every change passes, so a slow turn is followed closely. It closes again after
 * `holdMs` without a new opening move, and from then on only moves of `unlockDiff` or more get through.
 * This is what keeps resting jitter off the wire without making the knob feel sticky.
 */
class TemporalLock {
public:
    TemporalLock(int unlockDiff = 2, uint32_t holdMs = 2000)
        : unlockDiff_(unlockDiff), holdMs_(holdMs) {}

    /// Returns true if `value` may be sent at time `nowMs`.
    bool allow(int value, uint32_t nowMs) {
        if (open_ && nowMs - openedAt_ < holdMs_) {
            anchor_ = value;
            return true;
        }
        open_ = false;
        int diff = value - anchor_;
        if (diff >= unlockDiff_ || diff <= -unlockDiff_) {
            anchor_ = value;
            openedAt_ = nowMs;
            open_ = true;
            return true;
        }
        return false;
    }

    bool isOpen() const { return open_; }

private:
    int unlockDiff_;
    uint32_t holdMs_;
    int anchor_ = -999;   // as in the original: the first value always gets through
    uint32_t openedAt_ = 0;
    bool open_ = false;
};
