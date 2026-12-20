#include <unity.h>
#include "scan_window.h"

void setUp() {}
void tearDown() {}

void test_it_is_off_until_asked() {
    ScanWindow scan;
    TEST_ASSERT_FALSE(scan.active(0));
    TEST_ASSERT_FALSE(scan.active(100000));
}

void test_a_request_starts_it_and_requests_keep_it_going() {
    ScanWindow scan;
    scan.request(1000);
    TEST_ASSERT_TRUE(scan.active(1000));
    for (uint32_t t = 2000; t <= 20000; t += 1000) {
        scan.request(t);
        TEST_ASSERT_TRUE(scan.active(t));
    }
}

void test_it_stops_by_itself_when_the_requests_stop() {
    ScanWindow scan;
    scan.request(1000);
    TEST_ASSERT_TRUE(scan.active(3999));
    TEST_ASSERT_FALSE(scan.active(4001));
    TEST_ASSERT_FALSE(scan.active(10000));   // and stays off
}

void test_stop_ends_it_at_once() {
    ScanWindow scan;
    scan.request(1000);
    scan.stop();
    TEST_ASSERT_FALSE(scan.active(1001));
}

void test_one_scan_never_runs_past_the_cap() {
    ScanWindow scan;
    uint32_t t = 0;
    for (; t < ScanWindow::MAX_MS - 1; t += 1000) {
        scan.request(t);
        TEST_ASSERT_TRUE(scan.active(t));
    }
    // Requests keep arriving past the cap, once a second: it stays off.
    for (t = ScanWindow::MAX_MS; t < ScanWindow::MAX_MS + 30000; t += 1000) {
        scan.request(t);
        TEST_ASSERT_FALSE(scan.active(t));
    }
}

void test_after_the_cap_a_pause_allows_a_fresh_start() {
    ScanWindow scan;
    for (uint32_t t = 0; t <= ScanWindow::MAX_MS + 2000; t += 1000) scan.request(t);
    TEST_ASSERT_FALSE(scan.active(ScanWindow::MAX_MS + 2000));
    uint32_t later = ScanWindow::MAX_MS + 2000 + ScanWindow::KEEPALIVE_MS + 1000;   // a pause in the requests
    scan.request(later);
    TEST_ASSERT_TRUE(scan.active(later));
}

void test_the_clock_wrapping_around_is_fine() {
    ScanWindow scan;
    uint32_t start = 0xFFFFFFFFu - 1000;
    scan.request(start);
    TEST_ASSERT_TRUE(scan.active(start + 1500));   // wrapped past zero
    TEST_ASSERT_FALSE(scan.active(start + 5000));
}

int main(int, char**) {
    UNITY_BEGIN();
    RUN_TEST(test_it_is_off_until_asked);
    RUN_TEST(test_a_request_starts_it_and_requests_keep_it_going);
    RUN_TEST(test_it_stops_by_itself_when_the_requests_stop);
    RUN_TEST(test_stop_ends_it_at_once);
    RUN_TEST(test_one_scan_never_runs_past_the_cap);
    RUN_TEST(test_after_the_cap_a_pause_allows_a_fresh_start);
    RUN_TEST(test_the_clock_wrapping_around_is_fine);
    return UNITY_END();
}
