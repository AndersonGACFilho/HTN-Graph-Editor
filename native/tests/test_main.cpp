#include <cstdio>
#include <cstring>

#include "test_framework.hpp"

// Runs every registered case, or only those whose name contains argv[1].
int main(int argc, char** argv) {
    const char* filter = argc > 1 ? argv[1] : nullptr;
    int run = 0;
    int failed = 0;
    for (const htn_test::Case& test : htn_test::registry()) {
        if (filter != nullptr && std::strstr(test.name, filter) == nullptr) {
            continue;
        }
        const int before = htn_test::failures();
        test.body();
        ++run;
        if (htn_test::failures() != before) {
            ++failed;
            std::printf("FAIL %s\n", test.name);
        } else {
            std::printf("ok   %s\n", test.name);
        }
    }
    std::printf("%d tests, %d failed\n", run, failed);
    return failed == 0 && run > 0 ? 0 : 1;
}
