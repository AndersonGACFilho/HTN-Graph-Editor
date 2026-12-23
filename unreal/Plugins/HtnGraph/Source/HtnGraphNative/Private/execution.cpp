#include "htn/execution.hpp"

#include <algorithm>
#include <string>
#include <utility>

#include "htn/text.hpp"

namespace htn {

namespace {

Status unworded_argument(ErrorInfo& error) {
    error = ErrorInfo{};
    error.code = Status::Argument;
    return Status::Argument;
}

Status no_current_task(ErrorInfo& error) {
    error = ErrorInfo{};
    error.code = Status::InvalidOperation;
    error.message = "The plan has no current task.";
    return Status::InvalidOperation;
}

// `Decomposition of method '<id>' spans [<start>,<end>) outside a <plan> of <count> tasks.`
Status span_outside(const Domain& domain, int32_t method, int32_t start, int32_t end, std::size_t count,
                    std::string_view plan, ArgumentKind kind, std::size_t position, ErrorInfo& error) {
    error = ErrorInfo{};
    error.code = Status::Argument;
    error.argument = kind;
    error.a = static_cast<int64_t>(position);
    error.message.append("Decomposition of method '").append(domain.method(method).id).append("' spans [");
    append_int(error.message, start);
    error.message.append(",");
    append_int(error.message, end);
    error.message.append(") outside a ").append(plan).append(" of ");
    append_int(error.message, static_cast<int64_t>(count));
    error.message.append(" tasks.");
    return Status::Argument;
}

bool is_compound(const Domain& domain, int32_t compound) {
    return compound >= 0 && static_cast<std::size_t>(compound) < domain.compounds().size();
}

bool are_primitives(const Domain& domain, std::span<const int32_t> tasks) {
    for (const int32_t task : tasks) {
        if (!domain.is_task(TaskRef{TaskKind::Primitive, task})) {
            return false;
        }
    }
    return true;
}

// Fills `order` with 0..n-1 sorted by (start, depth) ascending, ties in input order: the records grouped by
// the position where they open, outer methods first (#20 rule 2). A stable bottom-up merge sort into the
// reused `scratch`, so ordering allocates nothing after warm-up.
void order_openings(std::span<const RemainingDecomposition> records, std::vector<int32_t>& order,
                    std::vector<int32_t>& scratch) {
    const std::size_t count = records.size();
    order.resize(count);
    scratch.resize(count);
    for (std::size_t i = 0; i < count; ++i) {
        order[i] = static_cast<int32_t>(i);
    }
    const auto before = [&records](int32_t left, int32_t right) {
        const RemainingDecomposition& l = records[static_cast<std::size_t>(left)];
        const RemainingDecomposition& r = records[static_cast<std::size_t>(right)];
        return l.start != r.start ? l.start < r.start : l.depth < r.depth;
    };
    int32_t* from = order.data();
    int32_t* to = scratch.data();
    for (std::size_t width = 1; width < count; width *= 2) {
        for (std::size_t low = 0; low < count; low += 2 * width) {
            const std::size_t middle = std::min(low + width, count);
            const std::size_t high = std::min(low + 2 * width, count);
            std::size_t left = low;
            std::size_t right = middle;
            std::size_t next = low;
            while (left < middle && right < high) {
                // The right run wins only when strictly before, which keeps ties in input order.
                to[next++] = before(from[right], from[left]) ? from[right++] : from[left++];
            }
            while (left < middle) {
                to[next++] = from[left++];
            }
            while (right < high) {
                to[next++] = from[right++];
            }
        }
        std::swap(from, to);
    }
    if (from != order.data()) {
        std::copy(from, from + count, order.data());
    }
}

// The compound of the deepest record containing `index` (the first in list order on a tie), or -1 (#20 rule 3.2).
int32_t innermost_containing(std::span<const RemainingDecomposition> records, int32_t index) {
    const RemainingDecomposition* innermost = nullptr;
    for (const RemainingDecomposition& record : records) {
        if (record.start <= index && index < record.end && (innermost == nullptr || record.depth > innermost->depth)) {
            innermost = &record;
        }
    }
    return innermost == nullptr ? -1 : innermost->compound;
}

Status with_element(Status status, int32_t element, ElementKind kind, ErrorInfo& error) {
    error.element = element;
    error.element_kind = kind;
    return status;
}

}  // namespace

Status ExecutablePlan::make(const Domain& domain, std::vector<int32_t> tasks, std::vector<Decomposition> records,
                            std::vector<int32_t> candidates, ExecutablePlan& out, ErrorInfo& error) {
    if (!are_primitives(domain, tasks)) {
        return unworded_argument(error);
    }
    for (std::size_t i = 0; i < records.size(); ++i) {
        const Decomposition& record = records[i];
        if (!domain.is_method(record.method) || !is_compound(domain, record.compound) || record.candidates_start < 0
            || record.candidate_count < 0
            || static_cast<std::size_t>(record.candidates_start) + static_cast<std::size_t>(record.candidate_count)
                   > candidates.size()) {
            return unworded_argument(error);
        }
        const Status status =
            check_decomposition(record.start, record.end, record.depth,
                                static_cast<std::size_t>(record.candidate_count), record.failed_count, error);
        if (status != Status::Ok) {
            return status;
        }
        if (static_cast<std::size_t>(record.end) > tasks.size()) {
            return span_outside(domain, record.method, record.start, record.end, tasks.size(), "plan",
                                ArgumentKind::Decompositions, i, error);
        }
    }
    auto data = std::make_shared<Data>();
    data->domain = &domain;
    data->tasks = std::move(tasks);
    data->records = std::move(records);
    data->candidates = std::move(candidates);
    out.data_ = std::move(data);
    out.executed_ = 0;
    out.started_ = false;
    return Status::Ok;
}

Status ExecutablePlan::make(const Domain& domain, std::vector<int32_t> tasks,
                            std::span<const MethodDecomposition> records, ExecutablePlan& out, ErrorInfo& error) {
    std::vector<Decomposition> flat;
    flat.reserve(records.size());
    std::vector<int32_t> pool;
    for (const MethodDecomposition& record : records) {
        const auto start = static_cast<int32_t>(pool.size());
        pool.insert(pool.end(), record.candidates().begin(), record.candidates().end());
        flat.push_back(Decomposition{record.method(), record.compound(), record.start(), record.end(), record.depth(),
                                     start, static_cast<int32_t>(record.candidates().size()),
                                     static_cast<int32_t>(record.failed().size())});
    }
    return make(domain, std::move(tasks), std::move(flat), std::move(pool), out, error);
}

Status ExecutablePlan::from_planner(const Planner& planner, ExecutablePlan& out, ErrorInfo& error) {
    return make(planner.domain(), planner.tasks(), planner.records(), planner.candidates(), out, error);
}

std::span<const int32_t> ExecutablePlan::tasks() const {
    return data_ ? std::span<const int32_t>(data_->tasks) : std::span<const int32_t>();
}

std::span<const Decomposition> ExecutablePlan::records() const {
    return data_ ? std::span<const Decomposition>(data_->records) : std::span<const Decomposition>();
}

std::span<const int32_t> ExecutablePlan::candidates() const {
    return data_ ? std::span<const int32_t>(data_->candidates) : std::span<const int32_t>();
}

std::span<const int32_t> ExecutablePlan::candidates(const Decomposition& record) const {
    return candidates().subspan(static_cast<std::size_t>(record.candidates_start),
                                static_cast<std::size_t>(record.candidate_count));
}

std::span<const int32_t> ExecutablePlan::failed(const Decomposition& record) const {
    return candidates(record).first(static_cast<std::size_t>(record.failed_count));
}

int32_t ExecutablePlan::current() const { return is_complete() ? -1 : tasks()[static_cast<std::size_t>(executed_)]; }

std::span<const int32_t> ExecutablePlan::remaining_tasks() const {
    const std::span<const int32_t> all = tasks();
    return all.subspan(std::min(all.size(), static_cast<std::size_t>(executed_)));
}

void ExecutablePlan::remaining_records(std::vector<RemainingDecomposition>& out) const {
    out.clear();
    const std::span<const Decomposition> all = records();
    const int32_t cursor = executed_;
    for (std::size_t i = 0; i < all.size(); ++i) {
        const Decomposition& record = all[i];
        if (record.end > cursor || (record.start == cursor && record.end == cursor)) {
            out.push_back(RemainingDecomposition{record.method, record.compound, std::max(record.start - cursor, 0),
                                                 record.end - cursor, record.depth, is_opened(record),
                                                 static_cast<int32_t>(i)});
        }
    }
}

Status ExecutablePlan::advance(ExecutablePlan& out, ErrorInfo& error) const {
    if (is_complete()) {
        return no_current_task(error);
    }
    ExecutablePlan next;
    next.data_ = data_;
    next.executed_ = executed_ + 1;
    next.started_ = false;
    out = std::move(next);
    return Status::Ok;
}

Status ExecutablePlan::start_current(ExecutablePlan& out, ErrorInfo& error) const {
    if (is_complete()) {
        return no_current_task(error);
    }
    ExecutablePlan started;
    started.data_ = data_;
    started.executed_ = executed_;
    started.started_ = true;
    out = std::move(started);
    return Status::Ok;
}

bool ExecutablePlan::is_opened(int32_t start, int32_t end) const {
    return start < executed_ || (started_ && start == executed_ && executed_ < end);
}

void PlanValidation::reset() {
    valid_ = true;
    violation_ = PlanViolation{};
    conditions_.clear();
    keys_.clear();
}

namespace {

// One validation walk over the result's buffers (#20 rules 3 to 5).
class Walk {
public:
    Walk(const Domain& domain, std::span<const RemainingDecomposition> records, void* context, WorldState& simulated,
         std::span<const int32_t> order, std::vector<ConstraintId>& checked, std::vector<Unsatisfied>& conditions,
         std::vector<KeyId>& keys, PlanViolation& violation, bool& valid, ErrorInfo& error)
        : domain_(domain),
          records_(records),
          context_(context),
          simulated_(simulated),
          order_(order),
          checked_(checked),
          conditions_(conditions),
          keys_(keys),
          violation_(violation),
          valid_(valid),
          error_(error) {}

    Status run(std::span<const int32_t> tasks) {
        const auto count = static_cast<int32_t>(tasks.size());
        for (int32_t i = 0; i < count; ++i) {
            const Status opened = check_openings(i);
            if (opened != Status::Ok || !valid_) {
                return opened;
            }
            const int32_t task = tasks[static_cast<std::size_t>(i)];
            bool satisfied = false;
            Status status = domain_.primitive_preconditions_satisfied(task, simulated_, context_, satisfied, error_);
            if (status != Status::Ok) {
                return with_element(status, task, ElementKind::Primitive, error_);
            }
            if (!satisfied) {
                const std::span<const ConstraintId> preconditions = domain_.primitive(task).preconditions;
                status = report(preconditions);
                if (status != Status::Ok) {
                    return with_element(status, task, ElementKind::Primitive, error_);
                }
                violation_ =
                    PlanViolation{PlanViolationKind::InfeasibleTask, i, innermost_containing(records_, i), -1, task};
                valid_ = false;
                return Status::Ok;
            }
            status = domain_.apply_planning_effects(task, simulated_, context_, error_);
            if (status != Status::Ok) {
                return with_element(status, task, ElementKind::Primitive, error_);
            }
        }
        // Records opening after the last task: empty spans at the end of the plan (#20 rule 4).
        return check_openings(count);
    }

private:
    // The records opening at `index`, in group order: opened ones by their invariants only, the others by
    // their preconditions and then their invariants; the first failure is an unjustified method.
    Status check_openings(int32_t index) {
        while (next_ < order_.size()) {
            const RemainingDecomposition& record = records_[static_cast<std::size_t>(order_[next_])];
            if (record.start != index) {
                break;
            }
            ++next_;
            bool holds = false;
            Status status = record.opened
                                ? domain_.are_invariants_satisfied(record.method, simulated_, context_, holds, error_)
                                : domain_.is_feasible(record.method, simulated_, context_, holds, error_);
            if (status != Status::Ok) {
                return with_element(status, record.method, ElementKind::Method, error_);
            }
            if (holds) {
                continue;
            }
            const Method& method = domain_.method(record.method);
            checked_.clear();
            if (!record.opened) {
                checked_.insert(checked_.end(), method.preconditions.begin(), method.preconditions.end());
            }
            checked_.insert(checked_.end(), method.invariants.begin(), method.invariants.end());
            status = report(checked_);
            if (status != Status::Ok) {
                return with_element(status, record.method, ElementKind::Method, error_);
            }
            violation_ = PlanViolation{PlanViolationKind::UnjustifiedMethod, index, record.compound, record.method, -1};
            valid_ = false;
            return Status::Ok;
        }
        return Status::Ok;
    }

    // The report of the checked list: every failed condition, then the distinct keys (C# FindUnsatisfied and
    // FindUnsatisfiedKeys over the same list, in that order).
    Status report(std::span<const ConstraintId> constraints) {
        const ConstraintLibrary& library = domain_.constraints();
        const Status status = find_unsatisfied(library, constraints, simulated_, context_, conditions_, error_);
        if (status != Status::Ok) {
            return status;
        }
        return find_unsatisfied_keys(library, constraints, simulated_, context_, keys_, error_);
    }

    const Domain& domain_;
    std::span<const RemainingDecomposition> records_;
    void* context_;
    WorldState& simulated_;
    std::span<const int32_t> order_;
    std::vector<ConstraintId>& checked_;
    std::vector<Unsatisfied>& conditions_;
    std::vector<KeyId>& keys_;
    PlanViolation& violation_;
    bool& valid_;
    ErrorInfo& error_;
    std::size_t next_ = 0;
};

}  // namespace

Status PlanValidator::validate(const Domain& domain, std::span<const int32_t> remaining_tasks,
                               std::span<const RemainingDecomposition> remaining_records, const WorldState& state,
                               void* context, PlanValidation& out, ErrorInfo& error) const {
    out.reset();
    if (&state.symbols() != &domain.symbols() || &out.symbols() != &domain.symbols()
        || !are_primitives(domain, remaining_tasks)) {
        return unworded_argument(error);
    }
    for (std::size_t i = 0; i < remaining_records.size(); ++i) {
        const RemainingDecomposition& record = remaining_records[i];
        if (!domain.is_method(record.method) || !is_compound(domain, record.compound)) {
            return unworded_argument(error);
        }
        const Status status = check_decomposition(record.start, record.end, record.depth, 0, 0, error);
        if (status != Status::Ok) {
            return status;
        }
        if (static_cast<std::size_t>(record.end) > remaining_tasks.size()) {
            return span_outside(domain, record.method, record.start, record.end, remaining_tasks.size(),
                                "remaining plan", ArgumentKind::RemainingDecompositions, i, error);
        }
    }
    order_openings(remaining_records, out.order_, out.scratch_);
    // One copy of the state (#20 rule 1); the given state is never written.
    out.simulated_.assign(state);
    Walk walk(domain, remaining_records, context, out.simulated_, out.order_, out.checked_, out.conditions_, out.keys_,
              out.violation_, out.valid_, error);
    const Status status = walk.run(remaining_tasks);
    if (status != Status::Ok) {
        out.reset();
    }
    return status;
}

Status PlanValidator::validate(const ExecutablePlan& plan, const WorldState& state, void* context, PlanValidation& out,
                               ErrorInfo& error) const {
    const Domain* domain = plan.domain();
    if (domain == nullptr) {
        // The empty plan: no remaining task and no record (#20 rule 9).
        out.reset();
        return Status::Ok;
    }
    plan.remaining_records(out.records_);
    return validate(*domain, plan.remaining_tasks(), out.records_, state, context, out, error);
}

}  // namespace htn
