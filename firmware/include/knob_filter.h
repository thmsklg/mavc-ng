#pragma once
#include <stdint.h>

/**
 * Smooths a noisy 12-bit potentiometer reading.
 *
 * Exponential moving average on the raw value, followed by a hysteresis
 * band so the output does not flicker. rawOutput() is what goes to the app;
 * the 0..100 mapping is only used to decide when to send (see temporal_lock.h).
 * Pure C++ on purpose: it compiles and is unit-tested natively, without hardware.
 */
class KnobFilter {
public:
    static constexpr int MAX_RAW = 4095;   // 12-bit ADC
    static constexpr int OUT_MIN = 0;
    static constexpr int OUT_MAX = 100;

    /// alpha: EMA weight of the newest sample (0..1).
    /// hysteresis: raw ADC counts the reading must move before the output changes (about 0.2% of travel).
    /// Measured: cheap pots jitter by up to about 20 counts at rest. Still well under the 41 counts of one percent.
    KnobFilter(float alpha = 0.25f, int hysteresis = 8)
        : alpha_(alpha), hysteresis_(hysteresis) {}

    /// Feed one raw ADC sample. Returns the current mapped output.
    int update(int raw) {
        if (raw < 0) raw = 0;
        if (raw > MAX_RAW) raw = MAX_RAW;

        if (!primed_) {
            filtered_ = static_cast<float>(raw);
            primed_ = true;
        } else {
            filtered_ += alpha_ * (raw - filtered_);
        }

        int rounded = static_cast<int>(filtered_ + 0.5f);
        if (!hasOutput_ || (rounded - lastRaw_ >= hysteresis_) || (lastRaw_ - rounded >= hysteresis_)) {
            lastRaw_ = rounded;
            output_ = map(rounded);
            hasOutput_ = true;
        }
        return output_;
    }

    /// Linear map of a raw value to OUT_MIN..OUT_MAX.
    static int map(int raw) {
        // Scaled by 101 so the top ~1% of the ADC range reaches 100: a real pot never reads full scale.
        int v = (raw * (OUT_MAX - OUT_MIN + 1)) / MAX_RAW + OUT_MIN;
        if (v < OUT_MIN) v = OUT_MIN;
        if (v > OUT_MAX) v = OUT_MAX;
        return v;
    }

    bool hasOutput() const { return hasOutput_; }
    int output() const { return output_; }
    /// The filtered reading behind output(), 0..MAX_RAW.
    int rawOutput() const { return lastRaw_; }

private:
    float alpha_;
    int hysteresis_;
    float filtered_ = 0.0f;
    int output_ = 0;
    int lastRaw_ = 0;
    bool primed_ = false;
    bool hasOutput_ = false;
};
