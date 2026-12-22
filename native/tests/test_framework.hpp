// Minimal self-contained test runner: HTN_TEST registers a case, HTN_CHECK records a failure
// and lets the case continue. No third-party dependency.
#pragma once

#include <cstdio>
#include <vector>

namespace htn_test {

struct Case {
    const char* name;
    void (*body)();
};

inline std::vector<Case>& registry() {
    static std::vector<Case> cases;
    return cases;
}

inline int& failures() {
    static int count = 0;
    return count;
}

struct Registrar {
    Registrar(const char* name, void (*body)()) { registry().push_back(Case{name, body}); }
};

inline void fail(const char* file, int line, const char* expression) {
    std::printf("  %s:%d: check failed: %s\n", file, line, expression);
    ++failures();
}

}  // namespace htn_test

#define HTN_TEST(name)                                                    \
    static void name();                                                   \
    static const ::htn_test::Registrar name##_registrar(#name, &name);    \
    static void name()

#define HTN_CHECK(expression)                                             \
    do {                                                                  \
        if (!(expression)) {                                              \
            ::htn_test::fail(__FILE__, __LINE__, #expression);            \
        }                                                                 \
    } while (false)
