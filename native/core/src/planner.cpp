#include "htn/planner.hpp"

namespace htn {

Planner::Planner(const Domain& domain, int32_t max_depth)
    : domain_(domain), max_depth_(max_depth), work_(domain.symbols()) {}

Status Planner::plan(const WorldState& state, std::span<const TaskId> roots, void* context) {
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
    for (const TaskId root : roots) {
        if (!domain_.is_task(root)) {
            error_.code = Status::Argument;
            error_.element = root;
            error_.element_kind = ElementKind::Task;
            return Status::Argument;
        }
    }
    planning_ = true;
    context_ = context;
    work_.assign(state);
    Status status = Status::Ok;
    for (const TaskId root : roots) {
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

Planner::Outcome Planner::plan_task(TaskId task, int32_t depth) {
    return domain_.kind(task) == TaskKind::Primitive ? plan_primitive(task) : plan_compound(task, depth);
}

Planner::Outcome Planner::plan_primitive(TaskId task) {
    const Primitive& primitive = domain_.primitive(task);
    for (const Condition& condition : primitive.conditions) {
        bool satisfied = false;
        if (evaluate(condition, work_, satisfied, error_) != Status::Ok) {
            error_.element = task;
            error_.element_kind = ElementKind::Task;
            return Outcome::Error;
        }
        if (!satisfied) {
            return Outcome::Failed;
        }
    }
    for (const Effect& effect : primitive.effects) {
        if (apply(effect, work_, error_) != Status::Ok) {
            error_.element = task;
            error_.element_kind = ElementKind::Task;
            return Outcome::Error;
        }
    }
    tasks_.push_back(task);
    return Outcome::Planned;
}

Planner::Outcome Planner::method_feasible(const Method& method, bool& feasible) {
    feasible = true;
    for (const Precondition& precondition : method.preconditions) {
        if (precondition.free_logic != nullptr) {
            const int32_t result = precondition.free_logic->check(work_, context_);
            if (result < 0) {
                error_ = ErrorInfo{};
                error_.code = Status::Callback;
                error_.a = result;
                return Outcome::Error;
            }
            feasible = result != 0;
        } else if (evaluate(precondition.condition, work_, feasible, error_) != Status::Ok) {
            return Outcome::Error;
        }
        if (!feasible) {
            return Outcome::Planned;
        }
    }
    return Outcome::Planned;
}

Planner::Outcome Planner::plan_compound(TaskId task, int32_t depth) {
    if (depth >= max_depth_) {
        return Outcome::Failed;
    }
    const Compound& compound = domain_.compound(task);
    const std::size_t frame = feasible_.size();
    for (const MethodId id : compound.methods) {
        bool feasible = false;
        if (method_feasible(domain_.method(id), feasible) == Outcome::Error) {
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
        const MethodId id = feasible_[k];
        const Method& method = domain_.method(id);
        const auto start = static_cast<int32_t>(tasks_.size());
        const std::size_t record_count = records_.size();
        Trial trial(work_);
        Outcome outcome = Outcome::Planned;
        for (const TaskId subtask : method.subtasks) {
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
            records_.push_back(Decomposition{id, task, start, static_cast<int32_t>(tasks_.size()), depth});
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
