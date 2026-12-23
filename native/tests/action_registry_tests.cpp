// #21 and #68: the registry tests of the C# ActionRegistryTests on the core's registry (one engine callback per
// action ID). `Throws<X>Exception` reads as the status the core returns. Type, attribute, discovery,
// delegate and inline registrations and Create are C#-only (the engine keeps the action instances).
#include <cstdint>
#include <string>

#include "htn/agent.hpp"
#include "test_framework.hpp"

namespace {

int32_t noop(const htn::ActionCall& /*call*/, void* /*user*/, void* /*context*/, int32_t* /*out_status*/) { return 0; }

const htn::ActionCallback kCallback{&noop, nullptr};

}  // namespace

HTN_TEST(Register_ValidId_ContainsReturnsTrue) {
    htn::ActionRegistry registry;
    int32_t index = -1;
    htn::ErrorInfo error;
    registry.add("test.aim", kCallback, index, error);

    HTN_CHECK(registry.contains("test.aim") && index == 0 && registry.id(index) == "test.aim");
}

HTN_TEST(Register_MalformedId_ThrowsArgumentException) {
    htn::ActionRegistry registry;
    int32_t index = -1;
    htn::ErrorInfo error;
    const htn::Status status = registry.add("Aim", kCallback, index, error);
    const std::string prefix = "Action id 'Aim' must match " + std::string(htn::ActionRegistry::kActionIdPattern) + ".";

    HTN_CHECK(status == htn::Status::Argument && error.argument == htn::ArgumentKind::ActionId
              && error.message.rfind(prefix, 0) == 0 && registry.size() == 0);
}

HTN_TEST(Register_DuplicateId_ThrowsInvalidOperationException) {
    htn::ActionRegistry registry;
    int32_t index = -1;
    htn::ErrorInfo error;
    registry.add("test.aim", kCallback, index, error);
    const htn::Status status = registry.add("test.aim", kCallback, index, error);

    HTN_CHECK(status == htn::Status::InvalidOperation && error.message == "Action id 'test.aim' is already registered."
              && registry.size() == 1);
}
