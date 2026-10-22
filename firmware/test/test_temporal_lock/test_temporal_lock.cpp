#include <unity.h>
#include "temporal_lock.h"

void setUp() {}
void tearDown() {}

void test_first_value_gets_through() {
    TemporalLock lock(2, 2000);
    TEST_ASSERT_TRUE(lock.allow(50, 0));
}

void test_resting_jitter_is_blocked() {
    TemporalLock lock(2, 2000);
    lock.allow(50, 0);
    uint32_t t = 5000;  // well after the hold time
    for (int i = 0; i < 100; i++, t += 20)
        TEST_ASSERT_FALSE(lock.allow((i % 2) ? 51 : 50, t));
}

void test_a_real_move_opens_the_lock() {
    TemporalLock lock(2, 2000);
    lock.allow(50, 0);
    TEST_ASSERT_TRUE(lock.allow(52, 5000));
}

void test_open_lock_follows_small_steps() {
    TemporalLock lock(2, 2000);
    lock.allow(50, 0);
    lock.allow(52, 100);                 // opens
    TEST_ASSERT_TRUE(lock.allow(53, 600));   // within the hold: one percent passes
    TEST_ASSERT_TRUE(lock.allow(54, 1100));
}

void test_lock_closes_after_the_hold() {
    TemporalLock lock(2, 2000);
    lock.allow(50, 0);
    lock.allow(52, 100);                       // open until t=2100
    TEST_ASSERT_FALSE(lock.allow(53, 3000));   // hold expired, one percent is not enough
    TEST_ASSERT_TRUE(lock.allow(55, 3100));    // a real move again
}

int main(int, char**) {
    UNITY_BEGIN();
    RUN_TEST(test_first_value_gets_through);
    RUN_TEST(test_resting_jitter_is_blocked);
    RUN_TEST(test_a_real_move_opens_the_lock);
    RUN_TEST(test_open_lock_follows_small_steps);
    RUN_TEST(test_lock_closes_after_the_hold);
    return UNITY_END();
}
