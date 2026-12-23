#include "htn/planning_cost.hpp"

#include <algorithm>

#include "htn/text.hpp"

namespace htn {

namespace {

void append_count(std::string& out, int64_t count, const char* singular) {
    append_int(out, count);
    out += ' ';
    out += singular;
    if (count != 1) {
        out += 's';
    }
}

// Milliseconds with two decimals from 100 ns ticks: ticks / 10000 rounded half away from zero at the
// second decimal, what the C# core's "{0:0.00}" gives for TimeSpan.TotalMilliseconds.
void append_milliseconds(std::string& out, int64_t ticks) {
    const bool negative = ticks < 0;
    const uint64_t magnitude = negative ? 0 - static_cast<uint64_t>(ticks) : static_cast<uint64_t>(ticks);
    const uint64_t hundredths = (magnitude + 50) / 100;
    if (negative && hundredths != 0) {
        out += '-';
    }
    append_int(out, static_cast<int64_t>(hundredths / 100));
    out += '.';
    const uint64_t fraction = hundredths % 100;
    out += static_cast<char>('0' + fraction / 10);
    out += static_cast<char>('0' + fraction % 10);
}

}  // namespace

std::string PlanningCost::to_string() const {
    std::string out = "Planning: ";
    append_count(out, plans_built, "plan");
    out += " (";
    append_count(out, replans(), "replan");
    out += "), ";
    append_int(out, tried_methods);
    out += " of ";
    append_count(out, feasible_methods, "feasible method");
    out += " tried, ";
    append_count(out, backtracks, "backtrack");
    out += ", depth ";
    append_int(out, max_depth);
    out += ", ";
    append_count(out, decisions, "decision");
    out += ", ";
    append_milliseconds(out, total_duration_ticks);
    out += " ms";
    return out;
}

EventSubscriptionSet PlanningCostRecorder::attach(Planner& planner) {
    EventSubscriptionSet set;
    set.add(planner.plan_built().subscribe([this](const PlanningStats& stats) { on_plan_built(stats); }));
    set.add(planner.plan_decided().subscribe([this](const PlanDecision& decision) { on_plan_decided(decision); }));
    return set;
}

void PlanningCostRecorder::on_plan_built(const PlanningStats& stats) {
    ++cost_.plans_built;
    cost_.total_duration_ticks += stats.duration_ticks;
    cost_.feasible_methods += static_cast<int32_t>(stats.feasible_methods.size());
    cost_.tried_methods += static_cast<int32_t>(stats.tried_methods.size());
    cost_.backtracks += stats.backtracks;
    cost_.max_depth = std::max(cost_.max_depth, stats.max_depth);
}

void PlanningCostRecorder::on_plan_decided(const PlanDecision& decision) {
    for (const Decomposition& record : decision.records) {
        if (record.candidate_count > 1) {
            ++cost_.decisions;
        }
    }
}

void PlanningCostRecorder::reset() { cost_ = PlanningCost{}; }

}  // namespace htn
