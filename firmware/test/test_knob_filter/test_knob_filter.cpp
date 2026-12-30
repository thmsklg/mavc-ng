#include <unity.h>
#include "knob_filter.h"
#include "protocol.h"
#include <string.h>

void setUp() {}
void tearDown() {}

void test_map_bounds() {
    TEST_ASSERT_EQUAL(0, KnobFilter::map(0));
    TEST_ASSERT_EQUAL(100, KnobFilter::map(KnobFilter::MAX_RAW));
    TEST_ASSERT_EQUAL(50, KnobFilter::map(2048));  // 2048*100/4095 = 50
}

void test_first_sample_is_taken_directly() {
    KnobFilter f;
    TEST_ASSERT_FALSE(f.hasOutput());
    TEST_ASSERT_EQUAL(100, f.update(KnobFilter::MAX_RAW));
    TEST_ASSERT_TRUE(f.hasOutput());
}

void test_out_of_range_input_is_clamped() {
    KnobFilter f;
    TEST_ASSERT_EQUAL(0, f.update(-500));
    KnobFilter g;
    TEST_ASSERT_EQUAL(100, g.update(99999));
}

void test_hysteresis_suppresses_jitter() {
    KnobFilter f(1.0f, 8);  // no smoothing; a move must be at least 8 raw counts
    TEST_ASSERT_EQUAL(50, f.update(2048));
    TEST_ASSERT_EQUAL(50, f.update(2048 + 4));   // jitter: no change
    TEST_ASSERT_EQUAL(50, f.update(2048 - 4));
    TEST_ASSERT_EQUAL(51, f.update(2048 + 50));  // a real move: about one percent
}

void test_one_percent_steps_are_visible() {
    // One percent of travel is about 41 raw counts: every percent must be reachable.
    KnobFilter f(1.0f, 8);
    int last = f.update(0);
    for (int raw = 0; raw <= KnobFilter::MAX_RAW; raw += 40) {
        int v = f.update(raw);
        TEST_ASSERT_TRUE(v == last || v == last + 1);
        last = v;
    }
    last = f.update(KnobFilter::MAX_RAW);
    TEST_ASSERT_EQUAL(100, last);
}

void test_smoothing_moves_gradually() {
    KnobFilter f(0.25f, 1);
    f.update(0);
    int after = f.update(KnobFilter::MAX_RAW);
    TEST_ASSERT_TRUE(after > 0 && after < 100);
}

void test_resting_knob_does_not_flicker() {
    // A resting pot jitters by a few counts; the output must not move.
    KnobFilter f;  // default hysteresis
    f.update(2048);
    int first = f.output();
    for (int i = 0; i < 200; i++) {
        f.update((i % 2) ? 2048 + 5 : 2048 - 5);
        TEST_ASSERT_EQUAL(first, f.output());
    }
}

void test_frame_encoding() {
    char buf[12];
    protocol::encodeFrame(buf, 0, 57);
    TEST_ASSERT_EQUAL_STRING("a,57#", buf);

    protocol::encodeFrame(buf, 4, 0);
    TEST_ASSERT_EQUAL_STRING("e,0#", buf);

    protocol::encodeFrame(buf, 1, 100);
    TEST_ASSERT_EQUAL_STRING("b,100#", buf);

    protocol::encodeFrame(buf, 2, 9);
    TEST_ASSERT_EQUAL_STRING("c,9#", buf);

    protocol::encodeFrame(buf, 3, 4095);
    TEST_ASSERT_EQUAL_STRING("d,4095#", buf);

    protocol::encodeFrame(buf, 15, 1005);
    TEST_ASSERT_EQUAL_STRING("p,1005#", buf);
}

void test_raw_output_is_the_reading_behind_the_percentage() {
    KnobFilter f(1.0f, 8);
    f.update(2048);
    f.update(2052);  // inside the hysteresis band: unchanged
    TEST_ASSERT_EQUAL(2048, f.rawOutput());
    f.update(2060);
    TEST_ASSERT_EQUAL(2060, f.rawOutput());
    TEST_ASSERT_EQUAL(KnobFilter::map(2060), f.output());
}

int main(int, char**) {
    UNITY_BEGIN();
    RUN_TEST(test_map_bounds);
    RUN_TEST(test_first_sample_is_taken_directly);
    RUN_TEST(test_out_of_range_input_is_clamped);
    RUN_TEST(test_hysteresis_suppresses_jitter);
    RUN_TEST(test_one_percent_steps_are_visible);
    RUN_TEST(test_smoothing_moves_gradually);
    RUN_TEST(test_resting_knob_does_not_flicker);
    RUN_TEST(test_frame_encoding);
    RUN_TEST(test_raw_output_is_the_reading_behind_the_percentage);
    return UNITY_END();
}
