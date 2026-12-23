// #16: every test of the C# PlannerOptionsTests (Constructor_ reads as PlannerOptions::make).
#include "htn/planner.hpp"
#include "test_framework.hpp"

HTN_TEST(Constructor_Default_MaxDepthIsSixtyFour) { HTN_CHECK(htn::PlannerOptions().max_depth == 64); }

HTN_TEST(Constructor_Zero_ThrowsArgumentOutOfRangeException) {
    htn::PlannerOptions options;
    htn::ErrorInfo error;
    HTN_CHECK(htn::PlannerOptions::make(0, options, error) == htn::Status::Argument
              && error.argument == htn::ArgumentKind::MaxDepth && error.a == 0
              && error.message == "MaxDepth must lie in [1, 1024], got 0.");
}

HTN_TEST(Constructor_AboveMaxSupportedDepth_ThrowsArgumentOutOfRangeException) {
    htn::PlannerOptions options;
    htn::ErrorInfo error;
    HTN_CHECK(htn::PlannerOptions::make(htn::PlannerOptions::kMaxSupportedDepth + 1, options, error)
                  == htn::Status::Argument
              && error.message == "MaxDepth must lie in [1, 1024], got 1025.");
}

HTN_TEST(Constructor_MaxSupportedDepth_IsAccepted) {
    htn::PlannerOptions options;
    htn::ErrorInfo error;
    HTN_CHECK(htn::PlannerOptions::make(1024, options, error) == htn::Status::Ok && options.max_depth == 1024);
}
