#include "htn/planner.hpp"

#include <algorithm>
#include <chrono>
#include <string>
#include <utility>

#include "htn/text.hpp"

namespace htn {

namespace {

Status argument(ArgumentKind kind, int64_t value, std::string message, ErrorInfo& error) {
    error = ErrorInfo{};
    error.code = Status::Argument;
    error.argument = kind;
    error.a = value;
    error.message = std::move(message);
    return Status::Argument;
}

bool contains(std::span<const int32_t> items, int32_t item) {
    return std::find(items.begin(), items.end(), item) != items.end();
}

}  // namespace

Status check_decomposition(int32_t start, int32_t end, int32_t depth, std::size_t candidates, int32_t failed_count,
                           ErrorInfo& error) {
    if (start < 0) {
        return argument(ArgumentKind::StartIndex, start, "The start index must not be negative.", error);
    }
    if (end < start) {
        return argument(ArgumentKind::EndIndex, end, "The end index must not be below the start index.", error);
    }
    if (depth < 0) {
        return argument(ArgumentKind::Depth, depth, "The depth must not be negative.", error);
    }
    if (failed_count < 0 || static_cast<std::size_t>(failed_count) > candidates) {
        std::string message = "The failed count must lie in [0, ";
        append_int(message, static_cast<int64_t>(candidates));
        message += "], got ";
        append_int(message, failed_count);
        message += ".";
        return argument(ArgumentKind::Failed, failed_count, std::move(message), error);
    }
    return Status::Ok;
}

Status PlannerOptions::make(int32_t max_depth, PlannerOptions& out, ErrorInfo& error) {
    if (max_depth < 1 || max_depth > kMaxSupportedDepth) {
        std::string message = "MaxDepth must lie in [1, ";
        append_int(message, kMaxSupportedDepth);
        message += "], got ";
        append_int(message, max_depth);
        message += ".";
        return argument(ArgumentKind::MaxDepth, max_depth, std::move(message), error);
    }
    out = PlannerOptions{max_depth};
    return Status::Ok;
}

Status MethodDecomposition::make(int32_t method, int32_t compound, int32_t start, int32_t end, int32_t depth,
                                 std::vector<int32_t> candidates, int32_t failed_count, bool opened,
                                 MethodDecomposition& out, ErrorInfo& error) {
    const Status status = check_decomposition(start, end, depth, candidates.size(), failed_count, error);
    if (status != Status::Ok) {
        return status;
    }
    MethodDecomposition made;
    made.method_ = method;
    made.compound_ = compound;
    made.start_ = start;
    made.end_ = end;
    made.depth_ = depth;
    made.candidates_ = std::move(candidates);
    made.failed_count_ = failed_count;
    made.opened_ = opened;
    out = std::move(made);
    return Status::Ok;
}

Status MethodDecomposition::rebased(int32_t start, int32_t end, bool opened, MethodDecomposition& out,
                                    ErrorInfo& error) const {
    return make(method_, compound_, start, end, depth_, candidates_, failed_count_, opened, out, error);
}

Planner::Planner(const Domain& domain, int32_t max_depth) : Planner(domain, nullptr, PlannerOptions{max_depth}) {}

Planner::Planner(const Domain& domain, MethodSelectionStrategy* strategy, PlannerOptions options)
    : domain_(domain),
      strategy_(strategy != nullptr ? strategy : &depth_first_),
      options_(options),
      work_(domain.symbols()) {}

void Planner::abort_plan(int32_t code) {
    if (planning_ && !aborted_) {
        aborted_ = true;
        abort_code_ = code;
    }
}

Status Planner::plan(const WorldState& state, std::span<const TaskRef> roots, void* context) {
    if (planning_) {
        error_ = ErrorInfo{};
        error_.code = Status::Reentrant;
        return Status::Reentrant;
    }
    error_ = ErrorInfo{};
    tasks_.clear();
    records_.clear();
    candidates_.clear();
    feasible_.clear();
    ordered_.clear();
    feasible_ids_.clear();
    tried_ids_.clear();
    planned_roots_ = 0;
    backtracks_ = 0;
    deepest_ = 0;
    aborted_ = false;
    abort_code_ = 0;
    if (&state.symbols() != &domain_.symbols()) {
        error_.code = Status::Argument;
        return Status::Argument;
    }
    for (const TaskRef root : roots) {
        // Index -1 is a root of an unknown type, reported when reached (C# UnknownTaskTypeException).
        if (!domain_.is_task(root) && root.index != -1) {
            error_.code = Status::Argument;
            error_.element = root.index;
            error_.element_kind = root.kind == TaskKind::Compound ? ElementKind::Compound : ElementKind::Primitive;
            return Status::Argument;
        }
    }
    const auto started = std::chrono::steady_clock::now();
    // Subscribers are read once, at the start of the call (#18 rule 6).
    stats_on_ = plan_built_.has_subscribers();
    const bool decided_on = plan_decided_.has_subscribers();
    trace_on_ = trace_recorded_.has_subscribers();
    planning_ = true;
    context_ = context;
    work_.assign(state);
    Status status = Status::Ok;
    bool failed = false;
    for (const TaskRef root : roots) {
        if (trace_on_ && trace(PlanningTraceKind::RootStarted, root, 0) == Outcome::Error) {
            failed = true;
            break;
        }
        const Outcome outcome = plan_task(root, 0);
        if (outcome == Outcome::Error) {
            failed = true;
            break;
        }
        if (outcome == Outcome::Failed) {
            if (trace_on_ && trace(PlanningTraceKind::RootUnplanned, root, 0) == Outcome::Error) {
                failed = true;
                break;
            }
            status = Status::NoPlan;
            break;
        }
        ++planned_roots_;
    }
    if (!failed && stats_on_) {
        const auto elapsed = std::chrono::steady_clock::now() - started;
        const int64_t ticks = std::chrono::duration_cast<std::chrono::nanoseconds>(elapsed).count() / 100;
        plan_built_.invoke(PlanningStats{ticks, feasible_ids_, tried_ids_, backtracks_, deepest_});
        failed = aborted();
    }
    if (!failed && decided_on) {
        plan_decided_.invoke(PlanDecision{records_, candidates_});
        failed = aborted();
    }
    if (failed) {
        status = error_.code;
        tasks_.clear();
        records_.clear();
        candidates_.clear();
    }
    planning_ = false;
    context_ = nullptr;
    return status;
}

bool Planner::aborted() {
    if (!aborted_) {
        return false;
    }
    error_ = ErrorInfo{};
    error_.code = Status::Callback;
    error_.a = abort_code_;
    return true;
}

Planner::Outcome Planner::fail(const ErrorInfo& error, int32_t element, ElementKind kind) {
    if (&error != &error_) {
        error_ = error;
    }
    error_.element = element;
    error_.element_kind = kind;
    return Outcome::Error;
}

Planner::Outcome Planner::plan_task(TaskRef task, int32_t depth) {
    if (task.index < 0) {
        error_ = ErrorInfo{};
        error_.code = Status::UnknownTaskType;
        return Outcome::Error;
    }
    return task.kind == TaskKind::Primitive ? plan_primitive(task.index, depth) : plan_compound(task.index, depth);
}

Planner::Outcome Planner::plan_primitive(int32_t primitive, int32_t depth) {
    bool satisfied = false;
    if (domain_.primitive_preconditions_satisfied(primitive, work_, context_, satisfied, error_) != Status::Ok) {
        return fail(error_, primitive, ElementKind::Primitive);
    }
    if (!satisfied) {
        return trace_on_ ? trace_rejected(primitive, depth) : Outcome::Failed;
    }
    if (domain_.apply_planning_effects(primitive, work_, context_, error_) != Status::Ok) {
        return fail(error_, primitive, ElementKind::Primitive);
    }
    tasks_.push_back(primitive);
    if (trace_on_) {
        const auto index = static_cast<int32_t>(tasks_.size()) - 1;
        if (trace(PlanningTraceKind::PrimitivePlanned, TaskRef{TaskKind::Primitive, primitive}, depth, -1, index)
            == Outcome::Error) {
            return Outcome::Error;
        }
    }
    return Outcome::Planned;
}

Planner::Outcome Planner::plan_compound(int32_t compound, int32_t depth) {
    if (depth >= options_.max_depth) {
        // Not expanded: no filtering, no strategy call, no counter (#16 rule 8, #18 rule 10).
        if (trace_on_
            && trace(PlanningTraceKind::DepthLimitReached, TaskRef{TaskKind::Compound, compound}, depth)
                   == Outcome::Error) {
            return Outcome::Error;
        }
        return Outcome::Failed;
    }
    deepest_ = std::max(deepest_, depth);
    // A fresh slice of the feasible stack per expansion (#16 rule 9); nested expansions push above it.
    const std::size_t feasible_frame = feasible_.size();
    for (const int32_t method : domain_.compound(compound).methods) {
        bool feasible = false;
        if (domain_.is_feasible(method, work_, context_, feasible, error_) != Status::Ok) {
            feasible_.resize(feasible_frame);
            return fail(error_, method, ElementKind::Method);
        }
        if (feasible) {
            feasible_.push_back(method);
        }
    }
    const std::size_t count = feasible_.size() - feasible_frame;
    const std::size_t ordered_frame = ordered_.size();
    Outcome outcome = order(compound, depth, feasible_frame, ordered_frame, count);
    if (outcome == Outcome::Planned) {
        outcome = try_methods(compound, depth, ordered_frame, count);
    }
    feasible_.resize(feasible_frame);
    ordered_.resize(ordered_frame);
    return outcome;
}

Planner::Outcome Planner::order(int32_t compound, int32_t depth, std::size_t feasible_frame, std::size_t ordered_frame,
                                std::size_t count) {
    if (stats_on_) {
        feasible_ids_.insert(feasible_ids_.end(), feasible_.begin() + static_cast<std::ptrdiff_t>(feasible_frame),
                             feasible_.end());
    }
    ordered_.resize(ordered_frame + count);
    const std::span<const int32_t> feasible(feasible_.data() + feasible_frame, count);
    const std::span<int32_t> ordered(ordered_.data() + ordered_frame, count);
    // Called exactly once per expansion, also with no feasible method (#16 rule 10).
    if (strategy_->order_methods(domain_, compound, feasible, depth, work_, context_, ordered, error_) != Status::Ok) {
        return Outcome::Error;
    }
    if (!is_permutation_of(feasible, ordered, used_)) {
        method_ordering_error(strategy_->name(), domain_, compound, feasible, ordered, error_);
        return Outcome::Error;
    }
    if (trace_on_) {
        return trace_expanded(compound, depth, feasible_frame, ordered_frame, count);
    }
    return Outcome::Planned;
}

Planner::Outcome Planner::try_methods(int32_t compound, int32_t depth, std::size_t ordered_frame, std::size_t count) {
    for (std::size_t k = 0; k < count; ++k) {
        const int32_t method = ordered_[ordered_frame + k];
        const auto start = static_cast<int32_t>(tasks_.size());
        const std::size_t record_count = records_.size();
        const std::size_t candidate_count = candidates_.size();
        if (stats_on_) {
            tried_ids_.push_back(method);
        }
        Outcome outcome = Outcome::Planned;
        {
            Trial trial(work_);
            for (const TaskRef subtask : domain_.method(method).subtasks) {
                outcome = plan_task(subtask, depth + 1);
                if (outcome != Outcome::Planned) {
                    break;
                }
            }
            if (outcome == Outcome::Error) {
                return outcome;
            }
            if (outcome == Outcome::Planned) {
                static_cast<void>(trial.commit());
            }
        }
        if (outcome == Outcome::Planned) {
            const auto candidates_start = static_cast<int32_t>(candidates_.size());
            candidates_.insert(candidates_.end(), ordered_.begin() + static_cast<std::ptrdiff_t>(ordered_frame),
                               ordered_.begin() + static_cast<std::ptrdiff_t>(ordered_frame + count));
            const auto end = static_cast<int32_t>(tasks_.size());
            records_.push_back(Decomposition{method, compound, start, end, depth, candidates_start,
                                             static_cast<int32_t>(count), static_cast<int32_t>(k)});
            if (trace_on_
                && trace(PlanningTraceKind::MethodApplied, TaskRef{TaskKind::Compound, compound}, depth, method, start,
                         end)
                       == Outcome::Error) {
                return Outcome::Error;
            }
            return Outcome::Planned;
        }
        // The trial rolled back every write of the attempt, committed inner trials included; the
        // abandoned branch's tasks, records and candidates go too (#16 rule 11.5).
        tasks_.resize(static_cast<std::size_t>(start));
        records_.resize(record_count);
        candidates_.resize(candidate_count);
        ++backtracks_;
        if (trace_on_
            && trace(PlanningTraceKind::MethodFailed, TaskRef{TaskKind::Compound, compound}, depth, method)
                   == Outcome::Error) {
            return Outcome::Error;
        }
    }
    return Outcome::Failed;
}

Planner::Outcome Planner::trace_expanded(int32_t compound, int32_t depth, std::size_t feasible_frame,
                                         std::size_t ordered_frame, std::size_t count) {
    const std::span<const int32_t> feasible(feasible_.data() + feasible_frame, count);
    infeasible_.clear();
    conditions_.clear();
    const ConstraintLibrary& library = domain_.constraints();
    for (const int32_t method : domain_.compound(compound).methods) {
        if (contains(feasible, method)) {
            continue;
        }
        // Its failed preconditions, then its failed invariants (#18 rule 4).
        const Method& m = domain_.method(method);
        const auto start = static_cast<int32_t>(conditions_.size());
        if (append_unsatisfied(library, m.preconditions, work_, context_, conditions_, error_) != Status::Ok
            || append_unsatisfied(library, m.invariants, work_, context_, conditions_, error_) != Status::Ok) {
            return fail(error_, method, ElementKind::Method);
        }
        infeasible_.push_back(InfeasibleMethod{method, start, static_cast<int32_t>(conditions_.size()) - start});
    }
    PlanningTraceEntry entry;
    entry.kind = PlanningTraceKind::CompoundExpanded;
    entry.task = TaskRef{TaskKind::Compound, compound};
    entry.depth = depth;
    entry.feasible = std::span<const int32_t>(feasible_.data() + feasible_frame, count);
    entry.offered = std::span<const int32_t>(ordered_.data() + ordered_frame, count);
    entry.infeasible = infeasible_;
    entry.conditions = conditions_;
    return emit(entry);
}

Planner::Outcome Planner::trace_rejected(int32_t primitive, int32_t depth) {
    conditions_.clear();
    if (append_unsatisfied(domain_.constraints(), domain_.primitive(primitive).preconditions, work_, context_,
                           conditions_, error_)
        != Status::Ok) {
        return fail(error_, primitive, ElementKind::Primitive);
    }
    PlanningTraceEntry entry;
    entry.kind = PlanningTraceKind::PrimitiveRejected;
    entry.task = TaskRef{TaskKind::Primitive, primitive};
    entry.depth = depth;
    entry.conditions = conditions_;
    return emit(entry) == Outcome::Error ? Outcome::Error : Outcome::Failed;
}

Planner::Outcome Planner::trace(PlanningTraceKind kind, TaskRef task, int32_t depth, int32_t method, int32_t start,
                                int32_t end) {
    PlanningTraceEntry entry;
    entry.kind = kind;
    entry.task = task;
    entry.depth = depth;
    entry.method = method;
    entry.start = start;
    entry.end = end;
    return emit(entry);
}

Planner::Outcome Planner::emit(const PlanningTraceEntry& entry) {
    PlanningTraceEntry with_state = entry;
    with_state.state = &work_;
    trace_recorded_.invoke(with_state);
    return aborted() ? Outcome::Error : Outcome::Planned;
}

}  // namespace htn
