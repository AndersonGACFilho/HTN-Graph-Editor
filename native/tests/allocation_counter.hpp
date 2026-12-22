// Counts calls of the global operator new in the test binary, to prove that hot paths do not
// allocate after warm-up.
#pragma once

#include <cstdint>

namespace htn_test {

/** Number of global operator new calls (every form) since the program started. */
int64_t allocation_count();

}  // namespace htn_test
