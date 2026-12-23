#include "htn/planner.hpp"

namespace htn {

Planner::Planner(const Domain& domain, int32_t max_depth)
    : domain_(domain), max_depth_(max_depth), work_(domain.symbols()) {}

Status Planner::plan(const WorldState& state, std::span<const TaskRef> roots, void* context) {
    if (planning_) {
        error_ = ErrorInfo{};
        error_.code = Status::Reentrant;
        return Status::Reentrant;
    }
    error_ = ErrorInfo{};
    tasks_.clear();
    records_.clear();
    feasible_.clear();
    planned_roots_ = 0;
    if (&state.symbols() != &domain_.symbols()) {
        error_.code = Status::Argument;
        return Status::Argument;
    }
    for (const TaskRef root : roots) {
        if (!domain_.is_task(root)) {
            error_.code = Status::Argument;
            error_.element = root.index;
            error_.element_kind = root.kind == TaskKind::Compound ? ElementKind::Compound : ElementKind::Primitive;
            return Status::Argument;
        }
    }
    planning_ = true;
    context_ = context;
    work_.assign(state);
    Status status = Status::Ok;
    for (const TaskRef root : roots) {
        const Outcome outcome = plan_task(root, 0);
        if (outcome == Outcome::Error) {
            status = error_.code;
            break;
        }
        if (outcome == Outcome::Failed) {
            status = Status::NoPlan;
            break;
        }
        ++planned_roots_;
    }
    planning_ = false;
    context_ = nullptr;
    return status;
}

Planner::Outcome Planner::plan_task(TaskRef task, int32_t depth) {
    return task.kind == TaskKind::Primitive ? plan_primitive(task.index) : plan_compound(task.index, depth);
}

Planner::Outcome Planner::plan_primitive(int32_t primitive) {
    bool satisfied = false;
    if (domain_.primitive_preconditions_satisfied(primitive, work_, context_, satisfied, error_) != Status::Ok) {
        error_.element = primitive;
        error_.element_kind = ElementKind::Primitive;
        return Outcome::Error;
    }
    if (!satisfied) {
        return Outcome::Failed;
    }
    if (domain_.apply_planning_effects(primitive, work_, context_, error_) != Status::Ok) {
        error_.element = primitive;
        error_.element_kind = ElementKind::Primitive;
        return Outcome::Error;
    }
    tasks_.push_back(primitive);
    return Outcome::Planned;
}

Planner::Outcome Planner::plan_compound(int32_t compound, int32_t depth) {
    if (depth >= max_depth_) {
        return Outcome::Failed;
    }
    const std::size_t frame = feasible_.size();
    for (const int32_t id : domain_.compound(compound).methods) {
        bool feasible = false;
        if (domain_.is_feasible(id, work_, context_, feasible, error_) != Status::Ok) {
            error_.element = id;
            error_.element_kind = ElementKind::Method;
            feasible_.resize(frame);
            return Outcome::Error;
        }
        if (feasible) {
            feasible_.push_back(id);
        }
    }
    // Depth-first: the feasible methods in port order.
    const std::size_t frame_end = feasible_.size();
    for (std::size_t k = frame; k < frame_end; ++k) {
        const int32_t id = feasible_[k];
        const Method& method = domain_.method(id);
        const auto start = static_cast<int32_t>(tasks_.size());
        const std::size_t record_count = records_.size();
        Trial trial(work_);
        Outcome outcome = Outcome::Planned;
        for (const TaskRef subtask : method.subtasks) {
            outcome = plan_task(subtask, depth + 1);
            if (outcome != Outcome::Planned) {
                break;
            }
        }
        if (outcome == Outcome::Error) {
            feasible_.resize(frame);
            return outcome;
        }
        if (outcome == Outcome::Planned) {
            static_cast<void>(trial.commit());
            records_.push_back(Decomposition{id, compound, start, static_cast<int32_t>(tasks_.size()), depth});
            feasible_.resize(frame);
            return Outcome::Planned;
        }
        tasks_.resize(static_cast<std::size_t>(start));
        records_.resize(record_count);
    }
    feasible_.resize(frame);
    return Outcome::Failed;
}

}  // namespace htn
