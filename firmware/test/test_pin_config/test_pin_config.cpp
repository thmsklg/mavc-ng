#include <string.h>
#include <unity.h>
#include "pin_config.h"

void setUp() {}
void tearDown() {}

void test_a_valid_list_is_read_in_order() {
    int out[pins::MAX_KNOBS];
    TEST_ASSERT_EQUAL_INT(5, pins::parse("36,39,34,35,32", out, pins::MAX_KNOBS));
    TEST_ASSERT_EQUAL_INT(36, out[0]);
    TEST_ASSERT_EQUAL_INT(32, out[4]);
}

void test_one_pin_is_a_list() {
    int out[pins::MAX_KNOBS];
    TEST_ASSERT_EQUAL_INT(1, pins::parse("4", out, pins::MAX_KNOBS));
    TEST_ASSERT_EQUAL_INT(4, out[0]);
}

void test_bad_lists_are_refused() {
    int out[pins::MAX_KNOBS];
    TEST_ASSERT_EQUAL_INT(0, pins::parse("", out, pins::MAX_KNOBS));
    TEST_ASSERT_EQUAL_INT(0, pins::parse("36,", out, pins::MAX_KNOBS));
    TEST_ASSERT_EQUAL_INT(0, pins::parse(",36", out, pins::MAX_KNOBS));
    TEST_ASSERT_EQUAL_INT(0, pins::parse("36,x", out, pins::MAX_KNOBS));
    TEST_ASSERT_EQUAL_INT(0, pins::parse("36,36", out, pins::MAX_KNOBS));   // a pin twice
    TEST_ASSERT_EQUAL_INT(0, pins::parse("36,0", out, pins::MAX_KNOBS));    // GPIO 0 is a boot pin
    TEST_ASSERT_EQUAL_INT(0, pins::parse("12", out, pins::MAX_KNOBS));      // so is 12
    TEST_ASSERT_EQUAL_INT(0, pins::parse("1000", out, pins::MAX_KNOBS));
    TEST_ASSERT_EQUAL_INT(0, pins::parse("36,39,34", out, 2));              // more than the room
}

void test_every_default_pin_is_allowed_and_different() {
    for (int i = 0; i < pins::DEFAULT_COUNT; i++) {
        TEST_ASSERT_TRUE(pins::isAllowed(pins::DEFAULT_PINS[i]));
        for (int j = 0; j < i; j++) TEST_ASSERT_NOT_EQUAL(pins::DEFAULT_PINS[i], pins::DEFAULT_PINS[j]);
    }
}

// The app takes the first pins of the list as the standard ones.
void test_the_default_pins_come_first() {
    for (int i = 0; i < pins::DEFAULT_COUNT; i++) TEST_ASSERT_EQUAL_INT(pins::DEFAULT_PINS[i], pins::ALLOWED_PINS[i]);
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
    int percent[pins::ALLOWED_COUNT];
    for (int i = 0; i < pins::ALLOWED_COUNT; i++) percent[i] = i * 9;
    percent[0] = 150;   // too big: capped at 100
    char buf[128];
    int length = pins::formatReadings(buf, sizeof(buf), percent);
    TEST_ASSERT_EQUAL_INT(static_cast<int>(strlen(buf)), length);
    TEST_ASSERT_EQUAL_STRING_LEN("R,36:100,39:9,34:18,", buf, 20);
    TEST_ASSERT_EQUAL_CHAR('#', buf[length - 1]);
    TEST_ASSERT_NOT_NULL(strstr(buf, ",4:99#"));
}

void test_readings_need_room() {
    int percent[pins::ALLOWED_COUNT] = {0};
    char buf[20];
    TEST_ASSERT_EQUAL_INT(0, pins::formatReadings(buf, sizeof(buf), percent));
}

int main(int, char**) {
    UNITY_BEGIN();
    RUN_TEST(test_a_valid_list_is_read_in_order);
    RUN_TEST(test_one_pin_is_a_list);
    RUN_TEST(test_bad_lists_are_refused);
    RUN_TEST(test_every_default_pin_is_allowed_and_different);
    RUN_TEST(test_the_default_pins_come_first);
    RUN_TEST(test_a_list_is_written_as_a_frame);
    RUN_TEST(test_a_small_buffer_is_refused);
    RUN_TEST(test_readings_are_written_for_every_pin);
    RUN_TEST(test_readings_need_room);
    return UNITY_END();
}
