// Planning cost (C# PlanningCost and PlanningCostRecorder, #18): the cost of the plans built by the
// planners a recorder is attached to, summed from their plan-built and plan-decided events, and its
// one-line text.
#pragma once

#include <cstdint>
#include <string>

#include "htn/api.hpp"
#include "htn/events.hpp"
#include "htn/planner.hpp"

namespace htn {

/** Planning cost accumulated over several plan calls (C# PlanningCost). */
struct HTN_CORE_API PlanningCost {
    /** Plan calls recorded, the first included. */
    int32_t plans_built = 0;
    /** Sum of the durations, in 100 ns ticks. */
    int64_t total_duration_ticks = 0;
    /** Feasible methods counted across every call. */
    int32_t feasible_methods = 0;
    /** Methods attempted across every call. */
    int32_t tried_methods = 0;
    /** Failed attempts across every call. */
    int32_t backtracks = 0;
    /** Deepest compound expanded in any call. */
    int32_t max_depth = 0;
    /** Kept records whose compound had more than one feasible method. */
    int32_t decisions = 0;

    /** Plan calls after the first: max(plans_built - 1, 0). */
    int32_t replans() const { return plans_built > 1 ? plans_built - 1 : 0; }

    /**
     * The C# core's one-line summary, for example `Planning: 3 plans (2 replans), 4 of 7 feasible methods
     * tried, 0 backtracks, depth 1, 2 decisions, 0.12 ms`: the singular noun when a count is exactly 1,
     * milliseconds with two decimals rounded half away from zero, independent of any locale.
     */
    std::string to_string() const;

    friend bool operator==(const PlanningCost&, const PlanningCost&) = default;
};

/**
 * Sums the cost of the plans built by the planners it is attached to (C# PlanningCostRecorder). Single
 * owner; it must outlive the subscriptions attach() returns.
 */
class HTN_CORE_API PlanningCostRecorder {
public:
    /** Subscribes to plan_built and plan_decided of `planner`; resetting or destroying the set unsubscribes both. */
    [[nodiscard]] EventSubscriptionSet attach(Planner& planner);

    /** Records the cost of one call. */
    void on_plan_built(const PlanningStats& stats);

    /** Counts the decisions kept in one plan: the records with more than one candidate. */
    void on_plan_decided(const PlanDecision& decision);

    /** Forgets everything recorded. */
    void reset();

    /** The cost summed so far (does not reset). */
    PlanningCost snapshot() const { return cost_; }

private:
    PlanningCost cost_;
};

}  // namespace htn
