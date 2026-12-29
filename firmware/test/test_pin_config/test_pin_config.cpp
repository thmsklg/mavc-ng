#include <string.h>
#include <unity.h>
#include "pin_config.h"

static const pins::Pins STANDARD_PINS = pins::usable(pins::WIRINGS[0]);
static const pins::Pins POWERED_PINS = pins::usable(pins::WIRINGS[1]);

void setUp() {}
void tearDown() {}

void test_a_valid_list_is_read_in_order() {
    int out[pins::MAX_KNOBS];
    TEST_ASSERT_EQUAL_INT(5, pins::parse("36,39,34,35,32", out, pins::MAX_KNOBS, STANDARD_PINS));
    TEST_ASSERT_EQUAL_INT(36, out[0]);
    TEST_ASSERT_EQUAL_INT(32, out[4]);
}

void test_one_pin_is_a_list() {
    int out[pins::MAX_KNOBS];
    TEST_ASSERT_EQUAL_INT(1, pins::parse("4", out, pins::MAX_KNOBS, STANDARD_PINS));
    TEST_ASSERT_EQUAL_INT(4, out[0]);
}

void test_bad_lists_are_refused() {
    int out[pins::MAX_KNOBS];
    TEST_ASSERT_EQUAL_INT(0, pins::parse("", out, pins::MAX_KNOBS, STANDARD_PINS));
    TEST_ASSERT_EQUAL_INT(0, pins::parse("36,", out, pins::MAX_KNOBS, STANDARD_PINS));
    TEST_ASSERT_EQUAL_INT(0, pins::parse(",36", out, pins::MAX_KNOBS, STANDARD_PINS));
    TEST_ASSERT_EQUAL_INT(0, pins::parse("36,x", out, pins::MAX_KNOBS, STANDARD_PINS));
    TEST_ASSERT_EQUAL_INT(0, pins::parse("36,36", out, pins::MAX_KNOBS, STANDARD_PINS));   // a pin twice
    TEST_ASSERT_EQUAL_INT(0, pins::parse("36,0", out, pins::MAX_KNOBS, STANDARD_PINS));    // GPIO 0 is a boot pin
    TEST_ASSERT_EQUAL_INT(0, pins::parse("12", out, pins::MAX_KNOBS, STANDARD_PINS));      // so is 12
    TEST_ASSERT_EQUAL_INT(0, pins::parse("1000", out, pins::MAX_KNOBS, STANDARD_PINS));
    TEST_ASSERT_EQUAL_INT(0, pins::parse("36,39,34", out, 2, STANDARD_PINS));              // more than the room
}

void expect_pins(const int* expected, int count, const pins::Pins& actual) {
    TEST_ASSERT_EQUAL_INT(count, actual.count);
    TEST_ASSERT_EQUAL_INT_ARRAY(expected, actual.pin, count);
}

// The box's own knob pins come first: the app takes the first ones as the standard pins.
void test_a_standard_box_can_use_every_pin() {
    int expected[] = {36, 39, 34, 35, 32, 33, 25, 26, 27, 14, 13, 4};
    expect_pins(expected, 12, STANDARD_PINS);
}

// Reading a power pin as an input would switch its knob off, so neither a knob nor the live pin list may use one.
void test_a_power_pin_is_never_read() {
    int expected[] = {34, 35, 39, 36, 25, 26, 27, 13, 4};
    expect_pins(expected, 9, POWERED_PINS);
    int out[pins::MAX_KNOBS];
    TEST_ASSERT_EQUAL_INT(0, pins::parse("34,35,39,32", out, pins::MAX_KNOBS, POWERED_PINS));
    TEST_ASSERT_EQUAL_INT(4, pins::parse("34,35,39,36", out, pins::MAX_KNOBS, POWERED_PINS));
}

void test_every_powered_knob_has_its_own_power_pin() {
    for (const pins::Wiring& w : pins::WIRINGS)
        if (w.power.count > 0) TEST_ASSERT_EQUAL_INT(w.knobs.count, w.power.count);
}

void test_the_wiring_is_recognised() {
    // every supply pin is held low by its potentiometer
    TEST_ASSERT_EQUAL_INT(1, pins::detect([](int) { return true; }));
    // a bare board, or a box without knobs on those pins
    TEST_ASSERT_EQUAL_INT(0, pins::detect([](int) { return false; }));
    // a standard box with knobs on 14, 32 and 33, all turned to zero: nothing is on 18
    TEST_ASSERT_EQUAL_INT(0, pins::detect([](int pin) { return pin != 18; }));
}

void test_the_wirings_are_written_as_a_frame() {
    char buf[160];
    int length = pins::formatWirings(buf, sizeof(buf), 0, 1);
    TEST_ASSERT_EQUAL_STRING("T,0,1,Standard (3.3 V pin),D1 mini (GPIO power)#", buf);
    TEST_ASSERT_EQUAL_INT(static_cast<int>(strlen(buf)), length);
    for (int size = 1; size <= length; size++) TEST_ASSERT_EQUAL_INT(0, pins::formatWirings(buf, size, 0, 1));
}

// The check above rests on this: one supply pin can never be a knob's own pin.
void test_a_supply_pin_cannot_be_a_knob() {
    TEST_ASSERT_TRUE(pins::WIRINGS[1].power.has(18));
    TEST_ASSERT_FALSE(STANDARD_PINS.has(18));
}

void test_a_list_is_written_as_a_frame() {
    char buf[64];
    int list[] = {36, 4, 25};
    TEST_ASSERT_EQUAL_INT(10, pins::format(buf, sizeof(buf), list, 3));
    TEST_ASSERT_EQUAL_STRING("W,36,4,25#", buf);
}

void test_a_small_buffer_is_refused() {
    char buf[6];
    int list[] = {36, 39, 34};
    TEST_ASSERT_EQUAL_INT(0, pins::format(buf, sizeof(buf), list, 3));
}

void test_readings_are_written_for_every_pin() {
    int percent[pins::MAX_KNOBS];
    for (int i = 0; i < STANDARD_PINS.count; i++) percent[i] = i * 9;
    percent[0] = 150;   // too big: capped at 100
    char buf[128];
    int length = pins::formatReadings(buf, sizeof(buf), STANDARD_PINS, percent);
    TEST_ASSERT_EQUAL_INT(static_cast<int>(strlen(buf)), length);
    TEST_ASSERT_EQUAL_STRING_LEN("R,36:100,39:9,34:18,", buf, 20);
    TEST_ASSERT_EQUAL_CHAR('#', buf[length - 1]);
    TEST_ASSERT_NOT_NULL(strstr(buf, ",4:99#"));
}

void test_readings_need_room() {
    int percent[pins::MAX_KNOBS] = {0};
    char buf[20];
    TEST_ASSERT_EQUAL_INT(0, pins::formatReadings(buf, sizeof(buf), STANDARD_PINS, percent));
}

int main(int, char**) {
    UNITY_BEGIN();
    RUN_TEST(test_a_valid_list_is_read_in_order);
    RUN_TEST(test_one_pin_is_a_list);
    RUN_TEST(test_bad_lists_are_refused);
    RUN_TEST(test_a_standard_box_can_use_every_pin);
    RUN_TEST(test_a_power_pin_is_never_read);
    RUN_TEST(test_every_powered_knob_has_its_own_power_pin);
    RUN_TEST(test_the_wiring_is_recognised);
    RUN_TEST(test_the_wirings_are_written_as_a_frame);
    RUN_TEST(test_a_supply_pin_cannot_be_a_knob);
    RUN_TEST(test_a_list_is_written_as_a_frame);
    RUN_TEST(test_a_small_buffer_is_refused);
    RUN_TEST(test_readings_are_written_for_every_pin);
    RUN_TEST(test_readings_need_room);
    return UNITY_END();
}
