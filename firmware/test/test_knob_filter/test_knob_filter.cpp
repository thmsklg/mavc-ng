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
    KnobFilter f(1.0f, 2);  // no smoothing, need 2 steps to change
    TEST_ASSERT_EQUAL(50, f.update(2048));
    // one step of jitter should not change the output
    TEST_ASSERT_EQUAL(50, f.update(2048 + 30));  // +0.7 steps
    // a real move should
    TEST_ASSERT_EQUAL(80, f.update(KnobFilter::MAX_RAW * 4 / 5));
}

void test_smoothing_moves_gradually() {
    KnobFilter f(0.25f, 1);
    f.update(0);
    int after = f.update(KnobFilter::MAX_RAW);
    TEST_ASSERT_TRUE(after > 0 && after < 100);
}

void test_resting_knob_does_not_flicker() {
    // Real pots at rest jitter by about one ADC step, which maps to ±1 on the output.
    KnobFilter f;  // default hysteresis
    f.update(2048);
    int first = f.output();
    for (int i = 0; i < 200; i++) {
        f.update((i % 2) ? 2048 + 40 : 2048 - 40);
        TEST_ASSERT_EQUAL(first, f.output());
    }
}

void test_frame_encoding() {
    char buf[12];
    protocol::encodeFrame(buf, 0, 57);
    TEST_ASSERT_EQUAL_STRING("A,57#", buf);

    protocol::encodeFrame(buf, 4, 0);
    TEST_ASSERT_EQUAL_STRING("E,0#", buf);

    protocol::encodeFrame(buf, 1, 100);
    TEST_ASSERT_EQUAL_STRING("B,100#", buf);

    protocol::encodeFrame(buf, 2, 9);
    TEST_ASSERT_EQUAL_STRING("C,9#", buf);
}

int main(int, char**) {
    UNITY_BEGIN();
    RUN_TEST(test_map_bounds);
    RUN_TEST(test_first_sample_is_taken_directly);
    RUN_TEST(test_out_of_range_input_is_clamped);
    RUN_TEST(test_hysteresis_suppresses_jitter);
    RUN_TEST(test_smoothing_moves_gradually);
    RUN_TEST(test_resting_knob_does_not_flicker);
    RUN_TEST(test_frame_encoding);
    return UNITY_END();
}
