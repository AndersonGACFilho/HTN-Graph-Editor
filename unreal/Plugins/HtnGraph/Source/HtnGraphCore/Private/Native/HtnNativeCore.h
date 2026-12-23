#pragma once

// Every native core header the adapter uses, included in one place: the core declares virtual
// functions named check(), which the engine's check() macro would expand, so the macro is
// suspended around the includes. Code that overrides them does the same.
#pragma push_macro("check")
#undef check
#include "htn/agent.hpp"
#include "htn/builder.hpp"
#include "htn/conditions.hpp"
#include "htn/constraints.hpp"
#include "htn/domain.hpp"
#include "htn/effects.hpp"
#include "htn/events.hpp"
#include "htn/execution.hpp"
#include "htn/free_logic.hpp"
#include "htn/operators.hpp"
#include "htn/planner.hpp"
#include "htn/planning_cost.hpp"
#include "htn/stable_id.hpp"
#include "htn/status.hpp"
#include "htn/strategies.hpp"
#include "htn/string_pool.hpp"
#include "htn/text.hpp"
#include "htn/validation.hpp"
#include "htn/value.hpp"
#include "htn/world_state.hpp"
#pragma pop_macro("check")
