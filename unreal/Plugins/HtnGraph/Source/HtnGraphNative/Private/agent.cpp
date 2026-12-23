#include "htn/agent.hpp"

#include <algorithm>
#include <chrono>
#include <cmath>
#include <string>
#include <utility>

#include "htn/text.hpp"

namespace htn {

namespace {

Status unworded(Status code, ErrorInfo& error) {
    error = ErrorInfo{};
    error.code = code;
    return code;
}

Status worded(Status code, std::string message, ErrorInfo& error) {
    error = ErrorInfo{};
    error.code = code;
    error.message = std::move(message);
    return code;
}

Status argument(ArgumentKind kind, int64_t value, std::string message, ErrorInfo& error) {
    worded(Status::Argument, std::move(message), error);
    error.argument = kind;
    error.a = value;
    return Status::Argument;
}

bool is_lower(char c) { return c >= 'a' && c <= 'z'; }

bool is_segment_char(char c) { return is_lower(c) || (c >= '0' && c <= '9') || c == '_'; }

bool is_failure(Status status) { return status != Status::Ok && status != Status::NoPlan; }

constexpr std::string_view kGoalReached = "Goal reached.";
constexpr std::string_view kNoValidPlan = "No valid plan.";

}  // namespace

// --- ActionRegistry ---

bool ActionRegistry::is_valid_id(std::string_view action_id) {
    // .NET's `$` also matches before one final line feed.
    if (!action_id.empty() && action_id.back() == '\n') {
        action_id.remove_suffix(1);
    }
    std::size_t segments = 0;
    std::size_t i = 0;
    while (true) {
        if (i >= action_id.size() || !is_lower(action_id[i])) {
            return false;
        }
        ++i;
        while (i < action_id.size() && is_segment_char(action_id[i])) {
            ++i;
        }
        ++segments;
        if (i == action_id.size()) {
            return segments >= 2;
        }
        if (action_id[i] != '.') {
            return false;
        }
        ++i;
    }
}

Status ActionRegistry::add(std::string_view action_id, ActionCallback callback, int32_t& out, ErrorInfo& error) {
    if (callback.fn == nullptr) {
        return unworded(Status::Argument, error);
    }
    if (!is_valid_id(action_id)) {
        std::string message = "Action id '";
        message.append(action_id).append("' must match ").append(kActionIdPattern).append(".");
        return argument(ArgumentKind::ActionId, 0, std::move(message), error);
    }
    if (find(action_id) >= 0) {
        std::string message = "Action id '";
        message.append(action_id).append("' is already registered.");
        return worded(Status::InvalidOperation, std::move(message), error);
    }
    const int32_t index = size();
    ids_.emplace_back(action_id);
    callbacks_.push_back(callback);
    index_.emplace(ids_.back(), index);
    out = index;
    return Status::Ok;
}

int32_t ActionRegistry::find(std::string_view action_id) const {
    const auto found = index_.find(std::string(action_id));
    return found == index_.end() ? -1 : found->second;
}

// --- SharedFactChannel ---

Status SharedFactChannel::raise(const SharedFact& fact, void* context, ErrorInfo& error) {
    if (trim_whitespace(fact.key).empty()) {
        return argument(ArgumentKind::SharedFactKey, 0, "Key must not be blank", error);
    }
    void* const outer_context = std::exchange(context_, context);
    const bool outer_aborted = std::exchange(aborted_, false);
    const int32_t outer_code = std::exchange(abort_code_, 0);
    fact_raised_.invoke(fact);
    const bool aborted = aborted_;
    const int32_t code = abort_code_;
    context_ = outer_context;
    aborted_ = outer_aborted;
    abort_code_ = outer_code;
    if (aborted) {
        unworded(Status::Callback, error);
        error.a = code;
        return Status::Callback;
    }
    return Status::Ok;
}

void SharedFactChannel::abort_raise(int32_t code) {
    if (!aborted_) {
        aborted_ = true;
        abort_code_ = code;
    }
}

// --- PlanningQueue ---

PlanningQueue::PlanningQueue(int32_t max_plans, double max_milliseconds, QueueClock clock)
    : max_plans_(max_plans), max_milliseconds_(max_milliseconds), clock_(clock) {}

Status PlanningQueue::make(int32_t max_plans_per_frame, double max_milliseconds_per_frame, QueueClock clock,
                           std::unique_ptr<PlanningQueue>& out, ErrorInfo& error) {
    if (max_plans_per_frame < 1) {
        std::string message = "Max plans per frame must be at least 1, got ";
        append_int(message, max_plans_per_frame);
        message.append(".");
        return argument(ArgumentKind::MaxPlansPerFrame, max_plans_per_frame, std::move(message), error);
    }
    if (std::isnan(max_milliseconds_per_frame) || max_milliseconds_per_frame < 0.0) {
        std::string message = "Max milliseconds per frame must be finite and non-negative, got ";
        append_float(message, max_milliseconds_per_frame);
        message.append(".");
        return argument(ArgumentKind::MaxMillisecondsPerFrame, 0, std::move(message), error);
    }
    out.reset(new PlanningQueue(max_plans_per_frame, max_milliseconds_per_frame, clock));
    return Status::Ok;
}

PlanningQueue::~PlanningQueue() {
    for (Agent* agent : attached_) {
        agent->options_.planning_queue = nullptr;
    }
}

int64_t PlanningQueue::now() const {
    if (clock_.fn != nullptr) {
        return clock_.fn(clock_.user);
    }
    const auto since = std::chrono::steady_clock::now().time_since_epoch();
    return std::chrono::duration_cast<std::chrono::duration<int64_t, std::ratio<1, 10000000>>>(since).count();
}

void PlanningQueue::enqueue(Agent& agent) {
    if (tickets_.count(&agent) != 0) {
        return;
    }
    const int64_t ticket = next_ticket_++;
    tickets_.emplace(&agent, ticket);
    order_.push_back(Ticket{&agent, ticket});
}

void PlanningQueue::remove(const Agent& agent) { tickets_.erase(&agent); }

void PlanningQueue::attach(Agent& agent) { attached_.push_back(&agent); }

void PlanningQueue::detach(const Agent& agent) {
    remove(agent);
    attached_.erase(std::remove(attached_.begin(), attached_.end(), &agent), attached_.end());
}

bool PlanningQueue::try_dequeue(Agent*& agent) {
    while (!order_.empty()) {
        const Ticket next = order_.front();
        order_.pop_front();
        const auto found = tickets_.find(next.agent);
        if (found != tickets_.end() && found->second == next.number) {
            tickets_.erase(found);
            agent = next.agent;
            return true;
        }
    }
    agent = nullptr;
    return false;
}

Status PlanningQueue::process_frame(int32_t& built, ErrorInfo& error) {
    failed_agent_ = nullptr;
    aborted_ = false;
    abort_code_ = 0;
    const int64_t start = now();
    built = 0;
    Agent* agent = nullptr;
    while (built < max_plans_ && try_dequeue(agent)) {
        if (agent->disposed_ || agent->is_stopped()) {
            continue;
        }
        bool authority = true;
        Status status = agent->read_authority(authority, error);
        if (status != Status::Ok) {
            failed_agent_ = agent;
            return status;
        }
        if (!authority) {
            continue;
        }
        status = agent->plan_from_queue(error);
        if (status != Status::Ok) {
            failed_agent_ = agent;
            return status;
        }
        ++built;
        if (max_milliseconds_ > 0.0 && static_cast<double>(now() - start) / 10000.0 >= max_milliseconds_) {
            break;
        }
    }
    if (frame_processed_.has_subscribers()) {
        frame_processed_.invoke(PlanningQueueFrame{built, pending_count(), now() - start});
        if (aborted_) {
            unworded(Status::Callback, error);
            error.a = abort_code_;
            return Status::Callback;
        }
    }
    return Status::Ok;
}

void PlanningQueue::abort_frame(int32_t code) {
    if (!aborted_) {
        aborted_ = true;
        abort_code_ = code;
    }
}

// --- Agent ---

Agent::Agent(std::string_view id, Planner& planner, const ActionRegistry& actions, WorldState& blackboard,
             AgentOptions options, void* context, AgentTestHooks hooks)
    : id_(id),
      planner_(planner),
      actions_(actions),
      blackboard_(blackboard),
      options_(std::move(options)),
      hooks_(hooks),
      context_(context),
      snapshot_(planner.domain().symbols()) {}

Status Agent::create(std::string_view id, Planner& planner, const ActionRegistry& actions, WorldState& blackboard,
                     std::span<const TaskRef> roots, AgentOptions options, void* context, std::unique_ptr<Agent>& out,
                     ErrorInfo& error, std::span<PlanValidation* const> validations, AgentTestHooks hooks) {
    if (&blackboard.symbols() != &planner.domain().symbols()) {
        return unworded(Status::Argument, error);
    }
    if (!validations.empty()) {
        if (validations.size() != kValidationBuffers) {
            return unworded(Status::Argument, error);
        }
        for (PlanValidation* buffer : validations) {
            if (buffer == nullptr || &buffer->symbols() != &planner.domain().symbols()) {
                return unworded(Status::Argument, error);
            }
        }
    }
    if (options.stall_limit < 1) {
        std::string message = "Stall limit must be at least 1, got ";
        append_int(message, options.stall_limit);
        message.append(".");
        return argument(ArgumentKind::StallLimit, options.stall_limit, std::move(message), error);
    }
    std::unique_ptr<Agent> agent(new Agent(id, planner, actions, blackboard, std::move(options), context, hooks));
    const Status status = agent->check_roots(roots, agent->action_of_, error);
    if (status != Status::Ok) {
        return status;
    }
    agent->roots_.assign(roots.begin(), roots.end());
    if (validations.empty()) {
        for (std::size_t i = 0; i < kValidationBuffers; ++i) {
            agent->owned_buffers_.push_back(std::make_unique<PlanValidation>(planner.domain().symbols()));
            agent->buffers_[i] = agent->owned_buffers_.back().get();
        }
    } else {
        std::copy(validations.begin(), validations.end(), agent->buffers_.begin());
    }
    if (agent->options_.planning_queue != nullptr) {
        agent->options_.planning_queue->attach(*agent);
    }
    out = std::move(agent);
    return Status::Ok;
}

Agent::~Agent() {
    ErrorInfo ignored;
    dispose(ignored);
    release();
}

void Agent::release() {
    current_.reset();
    plan_ = ExecutablePlan();
    has_stored_ = false;
    if (options_.planning_queue != nullptr) {
        options_.planning_queue->detach(*this);
        options_.planning_queue = nullptr;
    }
    while (!listeners_.empty()) {
        Listener last = std::move(listeners_.back());
        listeners_.pop_back();
        last.subscription.reset();
    }
}

Status Agent::check_roots(std::span<const TaskRef> roots, std::vector<int32_t>& action_of, ErrorInfo& error) const {
    const Domain& domain = planner_.domain();
    for (const TaskRef root : roots) {
        if (root.index != -1 && !domain.is_task(root)) {
            return unworded(Status::Argument, error);
        }
    }
    std::vector<int32_t> resolved(domain.primitives().size(), -1);
    std::vector<uint8_t> seen_primitives(domain.primitives().size(), 0);
    std::vector<uint8_t> seen_compounds(domain.compounds().size(), 0);
    std::vector<int32_t> missing;
    std::vector<TaskRef> pending(roots.rbegin(), roots.rend());
    std::vector<TaskRef> children;
    while (!pending.empty()) {
        const TaskRef task = pending.back();
        pending.pop_back();
        if (task.index < 0) {
            continue;
        }
        const auto index = static_cast<std::size_t>(task.index);
        if (task.kind == TaskKind::Primitive) {
            if (seen_primitives[index] != 0) {
                continue;
            }
            seen_primitives[index] = 1;
            const PrimitiveTask& primitive = domain.primitive(task.index);
            const int32_t action = primitive.has_action ? actions_.find(primitive.action_id) : -1;
            if (action < 0) {
                missing.push_back(task.index);
            }
            resolved[index] = action;
        } else {
            if (seen_compounds[index] != 0) {
                continue;
            }
            seen_compounds[index] = 1;
            children.clear();
            for (const int32_t method : domain.compound(task.index).methods) {
                for (const TaskRef subtask : domain.method(method).subtasks) {
                    children.push_back(subtask);
                }
            }
            pending.insert(pending.end(), children.rbegin(), children.rend());
        }
    }
    if (!missing.empty()) {
        std::string message = "Primitive tasks [";
        for (std::size_t i = 0; i < missing.size(); ++i) {
            message.append(i == 0 ? "" : ", ").append(domain.primitive(missing[i]).id);
        }
        message.append("] have no action or use action ids that are not registered: [");
        for (std::size_t i = 0; i < missing.size(); ++i) {
            const PrimitiveTask& primitive = domain.primitive(missing[i]);
            message.append(i == 0 ? "" : ", ").append(primitive.has_action ? primitive.action_id : "none");
        }
        message.append("].");
        return worded(Status::InvalidOperation, std::move(message), error);
    }
    action_of = std::move(resolved);
    return Status::Ok;
}

bool Agent::is_waiting_for_planning() const {
    return has_stored_ || (options_.planning_queue != nullptr && options_.planning_queue->is_queued(*this));
}

const PlanValidation* Agent::violation_at(int32_t index) const {
    return index < 0 ? nullptr : buffers_[static_cast<std::size_t>(index)];
}

std::string_view Agent::message_for(AgentStopReason reason, int32_t failures) {
    switch (reason) {
        case AgentStopReason::GoalReached: return kGoalReached;
        case AgentStopReason::NoPlan: return kNoValidPlan;
        default:
            message_ = "Stalled after ";
            append_int(message_, failures);
            message_.append(" failing ticks.");
            return message_;
    }
}

void Agent::reset_result() {
    result_.tick_index = tick_count_;
    result_.task = -1;
    result_.has_status = false;
    result_.status = TaskStatus::Running;
    result_.replanned = false;
    result_.trigger = ReplanTrigger::NoPlan;
    result_.new_plan = ExecutablePlan();
    result_.plan_after_tick = ExecutablePlan();
    result_.violation = nullptr;
    result_.aborted_task = -1;
    result_.has_stop_reason = false;
    result_.stop_reason = AgentStopReason::GoalReached;
    result_.message = std::string_view();
    result_.waiting_for_planning = false;
    result_.skipped_without_authority = false;
}

Status Agent::aborted_status(ErrorInfo& error) const {
    unworded(Status::Callback, error);
    error.a = abort_code_;
    return Status::Callback;
}

void Agent::abort_tick(int32_t code) {
    if (ticking_ && !aborted_) {
        aborted_ = true;
        abort_code_ = code;
    }
}

Status Agent::read_authority(bool& out, ErrorInfo& error) {
    if (options_.authority.fn == nullptr) {
        out = authority_value_;
        return Status::Ok;
    }
    const int32_t answer = options_.authority.fn(options_.authority.user, context_);
    if (answer < 0) {
        unworded(Status::Callback, error);
        error.a = answer;
        return Status::Callback;
    }
    out = answer != 0;
    return Status::Ok;
}

Status Agent::tick(ErrorInfo& error) {
    if (disposed_) {
        return unworded(Status::InvalidOperation, error);
    }
    if (ticking_) {
        return unworded(Status::Reentrant, error);
    }
    if (stop_reason_.has_value()) {
        reset_result();
        result_.plan_after_tick = plan_;
        result_.has_stop_reason = true;
        result_.stop_reason = *stop_reason_;
        result_.message = message_for(*stop_reason_, 0);
        return Status::Ok;
    }
    struct Guard {
        Agent& agent;
        ~Guard() {
            agent.ticking_ = false;
            agent.aborted_ = false;
        }
    } guard{*this};
    ticking_ = true;
    aborted_ = false;
    abort_code_ = 0;
    ++tick_count_;

    bool authority = true;
    Status status = read_authority(authority, error);
    if (status != Status::Ok) {
        return status;
    }
    if (!authority) {
        had_authority_ = false;
        int32_t aborted = -1;
        status = abort_current(aborted, error);
        if (status != Status::Ok) {
            return status;
        }
        plan_ = ExecutablePlan();
        if (options_.planning_queue != nullptr) {
            options_.planning_queue->remove(*this);
        }
        has_stored_ = false;
        cut_plan_.reset();
        failed_plan_.reset();
        skip_without_authority_result(aborted);
        return finish(error);
    }
    if (!had_authority_) {
        had_authority_ = true;
        pending_ = ReplanTrigger::AuthorityGained;
    }

    bool changed = false;
    status = observe(changed, error);
    if (status != Status::Ok) {
        return status;
    }
    const bool action_ended = action_ended_;
    action_ended_ = false;

    if (options_.goal.has_value()) {
        bool satisfied = false;
        status = options_.goal->is_satisfied(blackboard_, context_, satisfied, error);
        if (status != Status::Ok) {
            return status;
        }
        if (satisfied) {
            int32_t aborted = -1;
            status = abort_current(aborted, error);
            if (status != Status::Ok) {
                return status;
            }
            if (options_.planning_queue != nullptr) {
                options_.planning_queue->remove(*this);
            }
            has_stored_ = false;
            cut_plan_.reset();
            plan_ = ExecutablePlan();
            failed_plan_.reset();
            pending_.reset();
            stop_result(AgentStopReason::GoalReached, std::nullopt, -1, -1, aborted, std::nullopt);
            return finish(error);
        }
    }

    std::optional<ReplanTrigger> trigger;
    int32_t violation = -1;
    int32_t aborted_task = -1;
    if (has_stored_) {
        bool adopted = false;
        status = try_adopt_stored(adopted, trigger, violation, error);
        if (status != Status::Ok) {
            return status;
        }
        if (!adopted) {
            waiting_result(-1);
            return finish(error);
        }
    } else if (options_.planning_queue != nullptr && options_.planning_queue->is_queued(*this)) {
        if (pending_.has_value()) {
            queued_trigger_ = *pending_;
            queued_violation_ = -1;
            pending_.reset();
        }
        waiting_result(-1);
        return finish(error);
    } else {
        status = decide(changed || action_ended || !options_.validate_only_when_changed, trigger, violation, error);
        if (status != Status::Ok) {
            return status;
        }
        if (trigger.has_value() && options_.planning_queue != nullptr) {
            int32_t aborted = -1;
            status = enqueue(*trigger, violation, aborted, error);
            if (status != Status::Ok) {
                return status;
            }
            waiting_result(aborted);
            return finish(error);
        }
        if (trigger.has_value()) {
            status = replan(*trigger, violation, aborted_task, error);
            if (status != Status::Ok) {
                return status;
            }
        }
    }

    ExecutablePlan adopted_plan;
    if (trigger.has_value()) {
        adopted_plan = plan_;
        if (plan_.is_complete()) {
            stop_result(AgentStopReason::NoPlan, trigger, violation, -1, aborted_task, std::nullopt);
            result_.new_plan = adopted_plan;
            return finish(error);
        }
    }

    const int32_t task = plan_.current();
    TaskStatus outcome = TaskStatus::Running;
    status = execute(task, outcome, error);
    if (status != Status::Ok) {
        return status;
    }
    consecutive_failures_ = outcome == TaskStatus::Failure ? consecutive_failures_ + 1 : 0;
    if (consecutive_failures_ >= options_.stall_limit) {
        stop_result(AgentStopReason::Stalled, trigger, violation, task, aborted_task, outcome);
        result_.new_plan = adopted_plan;
        return finish(error);
    }

    reset_result();
    result_.task = task;
    result_.has_status = true;
    result_.status = outcome;
    result_.replanned = trigger.has_value();
    result_.trigger = trigger.value_or(ReplanTrigger::NoPlan);
    result_.new_plan = adopted_plan;
    result_.plan_after_tick = plan_;
    result_.violation = violation_at(violation);
    result_.aborted_task = aborted_task;
    return finish(error);
}

void Agent::skip_without_authority_result(int32_t aborted) {
    reset_result();
    result_.plan_after_tick = plan_;
    result_.aborted_task = aborted;
    result_.skipped_without_authority = true;
}

void Agent::waiting_result(int32_t aborted) {
    reset_result();
    result_.plan_after_tick = plan_;
    result_.aborted_task = aborted;
    result_.waiting_for_planning = true;
}

void Agent::stop_result(AgentStopReason reason, std::optional<ReplanTrigger> trigger, int32_t violation, int32_t task,
                        int32_t aborted, std::optional<TaskStatus> status) {
    stop_reason_ = reason;
    reset_result();
    result_.task = task;
    result_.has_status = status.has_value();
    result_.status = status.value_or(TaskStatus::Running);
    result_.replanned = trigger.has_value();
    result_.trigger = trigger.value_or(ReplanTrigger::NoPlan);
    result_.plan_after_tick = plan_;
    result_.violation = violation_at(violation);
    result_.aborted_task = aborted;
    result_.has_stop_reason = true;
    result_.stop_reason = reason;
    result_.message = message_for(reason, consecutive_failures_);
}

Status Agent::finish(ErrorInfo& error) {
    if (ticked_.has_subscribers()) {
        ticked_.invoke(result_);
        if (aborted_) {
            return aborted_status(error);
        }
    }
    if (result_.has_stop_reason && stopped_.has_subscribers()) {
        stopped_.invoke(result_.stop_reason);
        if (aborted_) {
            return aborted_status(error);
        }
    }
    return Status::Ok;
}

Status Agent::observe(bool& changed, ErrorInfo& error) {
    const int64_t version = version_token();
    if (last_version_.has_value() && *last_version_ == version) {
        changed = false;
        return Status::Ok;
    }
    last_version_ = version;
    changed = true;
    if (blackboard_changed_.has_subscribers()) {
        snapshot_.assign(blackboard_);
        blackboard_changed_.invoke(snapshot_);
        if (aborted_) {
            return aborted_status(error);
        }
    }
    return Status::Ok;
}

Status Agent::validate(const ExecutablePlan& plan, int32_t& found, ErrorInfo& error) {
    int32_t slot = 0;
    while (slot == standing_ || slot == queued_violation_) {
        ++slot;
    }
    PlanValidation& buffer = *buffers_[static_cast<std::size_t>(slot)];
    const Status status = hooks_.validate != nullptr
                              ? hooks_.validate(plan, blackboard_, context_, buffer, error, hooks_.user)
                              : validator_.validate(plan, blackboard_, context_, buffer, error);
    if (status != Status::Ok) {
        return status;
    }
    found = buffer.is_valid() ? -1 : slot;
    return Status::Ok;
}

namespace {

ReplanTrigger trigger_for(const PlanValidation& violation) {
    return violation.violation().kind == PlanViolationKind::InfeasibleTask ? ReplanTrigger::InfeasibleTask
                                                                           : ReplanTrigger::UnjustifiedMethod;
}

}  // namespace

Status Agent::decide(bool validation_due, std::optional<ReplanTrigger>& trigger, int32_t& violation, ErrorInfo& error) {
    violation = -1;
    if (pending_.has_value()) {
        trigger = pending_;
        return Status::Ok;
    }
    if (plan_.is_complete()) {
        trigger = plan_.tasks().empty() ? ReplanTrigger::NoPlan : ReplanTrigger::PlanCompleted;
        return Status::Ok;
    }
    if (validation_due) {
        int32_t found = -1;
        const Status status = validate(plan_, found, error);
        if (status != Status::Ok) {
            return status;
        }
        standing_ = found;
    }
    violation = standing_;
    if (violation < 0) {
        trigger.reset();
    } else {
        trigger = trigger_for(*buffers_[static_cast<std::size_t>(violation)]);
    }
    return Status::Ok;
}

Status Agent::enqueue(ReplanTrigger trigger, int32_t violation, int32_t& aborted, ErrorInfo& error) {
    const Status status = abort_current(aborted, error);
    if (status != Status::Ok) {
        return status;
    }
    if (!cut_plan_.has_value()) {
        cut_plan_ = failed_plan_.has_value() ? *failed_plan_ : plan_;
    }
    failed_plan_.reset();
    plan_ = ExecutablePlan();
    pending_.reset();
    queued_trigger_ = trigger;
    queued_violation_ = violation;
    options_.planning_queue->enqueue(*this);
    return Status::Ok;
}

Status Agent::try_adopt_stored(bool& adopted, std::optional<ReplanTrigger>& trigger, int32_t& violation,
                               ErrorInfo& error) {
    has_stored_ = false;
    const ExecutablePlan plan = stored_plan_;
    if (version_token() != stored_version_) {
        int32_t found = -1;
        const Status status = validate(plan, found, error);
        if (status != Status::Ok) {
            return status;
        }
        if (found >= 0) {
            queued_trigger_ = trigger_for(*buffers_[static_cast<std::size_t>(found)]);
            queued_violation_ = found;
            options_.planning_queue->enqueue(*this);
            adopted = false;
            return Status::Ok;
        }
    }
    trigger = queued_trigger_;
    violation = queued_violation_;
    const ExecutablePlan previous = cut_plan_.has_value() ? *cut_plan_ : ExecutablePlan();
    cut_plan_.reset();
    plan_ = plan;
    standing_ = -1;
    if (plan_changed_.has_subscribers()) {
        const std::span<const TaskRef> roots(roots_);
        plan_changed_.invoke(PlanChange{tick_count_, previous, plan_, *trigger, violation_at(violation),
                                        roots.subspan(static_cast<std::size_t>(stored_planned_roots_))});
        if (aborted_) {
            return aborted_status(error);
        }
    }
    adopted = true;
    return Status::Ok;
}

Status Agent::replan(ReplanTrigger trigger, int32_t violation, int32_t& aborted, ErrorInfo& error) {
    const Status planned = planner_.plan(blackboard_, roots_, context_);
    if (is_failure(planned)) {
        error = planner_.last_error();
        return planned;
    }
    ExecutablePlan plan;
    if (!planner_.tasks().empty()) {
        const Status made = ExecutablePlan::from_planner(planner_, plan, error);
        if (made != Status::Ok) {
            return made;
        }
    }
    return install_full(trigger, violation, plan, planner_.planned_roots(), aborted, error);
}

Status Agent::install_full(ReplanTrigger trigger, int32_t violation, const ExecutablePlan& plan, int32_t planned_roots,
                           int32_t& aborted, ErrorInfo& error) {
    const Status status = abort_current(aborted, error);
    if (status != Status::Ok) {
        return status;
    }
    const ExecutablePlan previous = failed_plan_.has_value() ? *failed_plan_ : plan_;
    plan_ = plan;
    pending_.reset();
    failed_plan_.reset();
    standing_ = -1;
    if (plan_changed_.has_subscribers()) {
        const std::span<const TaskRef> roots(roots_);
        plan_changed_.invoke(PlanChange{tick_count_, previous, plan_, trigger, violation_at(violation),
                                        roots.subspan(static_cast<std::size_t>(planned_roots))});
        if (aborted_) {
            return aborted_status(error);
        }
    }
    return Status::Ok;
}

Status Agent::call_action(ActionPhase phase, const ActionExecution& execution, TaskStatus status, int32_t* out_status,
                          ErrorInfo& error) {
    const ActionCallback& callback = actions_.callback(execution.action);
    const ActionCall call{phase, execution.task, execution.action, status, tick_count_};
    int32_t ignored = 0;
    const int32_t result = callback.fn(call, callback.user, context_, out_status != nullptr ? out_status : &ignored);
    if (result < 0) {
        unworded(Status::Callback, error);
        error.a = result;
        error.element = execution.task;
        error.element_kind = ElementKind::Primitive;
        return Status::Callback;
    }
    return Status::Ok;
}

Status Agent::execute(int32_t task, TaskStatus& status, ErrorInfo& error) {
    if (!current_.has_value()) {
        const ActionExecution rented{task, action_of_[static_cast<std::size_t>(task)], ActionExecutionState::NotStarted,
                                     false, TaskStatus::Running};
        const Status rent = call_action(ActionPhase::Rent, rented, TaskStatus::Running, nullptr, error);
        if (rent != Status::Ok) {
            return rent;
        }
        current_ = rented;
    }
    ActionExecution& execution = *current_;
    if (execution.state == ActionExecutionState::NotStarted) {
        const Status start = call_action(ActionPhase::Start, execution, TaskStatus::Running, nullptr, error);
        if (start != Status::Ok) {
            return start;
        }
        execution.state = ActionExecutionState::Running;
    }
    int32_t raw = static_cast<int32_t>(TaskStatus::Running);
    Status called = call_action(ActionPhase::Tick, execution, TaskStatus::Running, &raw, error);
    if (called != Status::Ok) {
        return called;
    }
    if (raw < 0 || raw > static_cast<int32_t>(TaskStatus::Failure)) {
        std::string message = "Action '";
        message.append(actions_.id(execution.action)).append("' returned undefined status ");
        append_int(message, raw);
        message.append(".");
        worded(Status::InvalidOperation, std::move(message), error);
        error.element = task;
        error.element_kind = ElementKind::Primitive;
        return Status::InvalidOperation;
    }
    status = static_cast<TaskStatus>(raw);
    execution.has_last_status = true;
    execution.last_status = status;
    if (status != TaskStatus::Running) {
        execution.state = ActionExecutionState::Ended;
        called = call_action(ActionPhase::End, execution, status, nullptr, error);
        if (called != Status::Ok) {
            return called;
        }
    }
    switch (status) {
        case TaskStatus::Running: {
            const Status started = plan_.start_current(plan_, error);
            if (started != Status::Ok) {
                return started;
            }
            break;
        }
        case TaskStatus::Success: {
            const ActionExecution ended = execution;
            current_.reset();
            called = call_action(ActionPhase::Return, ended, status, nullptr, error);
            if (called != Status::Ok) {
                return called;
            }
            action_ended_ = true;
            const Status applied = planner_.domain().apply_execution_effects(task, blackboard_, context_, error);
            if (applied != Status::Ok) {
                return applied;
            }
            const Status advanced = plan_.advance(plan_, error);
            if (advanced != Status::Ok) {
                return advanced;
            }
            break;
        }
        default: {
            const ActionExecution ended = execution;
            current_.reset();
            called = call_action(ActionPhase::Return, ended, status, nullptr, error);
            if (called != Status::Ok) {
                return called;
            }
            action_ended_ = true;
            pending_ = ReplanTrigger::ActionFailed;
            failed_plan_ = plan_;
            plan_ = ExecutablePlan();
            break;
        }
    }
    return Status::Ok;
}

Status Agent::abort_current(int32_t& aborted, ErrorInfo& error) {
    aborted = -1;
    if (!current_.has_value()) {
        return Status::Ok;
    }
    ActionExecution execution = *current_;
    current_.reset();
    if (execution.state != ActionExecutionState::Running) {
        return Status::Ok;
    }
    execution.state = ActionExecutionState::Aborted;
    Status status = call_action(ActionPhase::Abort, execution, TaskStatus::Running, nullptr, error);
    if (status != Status::Ok) {
        return status;
    }
    status = call_action(ActionPhase::Return, execution, TaskStatus::Running, nullptr, error);
    if (status != Status::Ok) {
        return status;
    }
    aborted = execution.task;
    return Status::Ok;
}

Status Agent::plan_from_queue(ErrorInfo& error) {
    const Status planned = planner_.plan(blackboard_, roots_, context_);
    if (is_failure(planned)) {
        error = planner_.last_error();
        pending_ = queued_trigger_;
        return planned;
    }
    ExecutablePlan plan;
    if (!planner_.tasks().empty()) {
        const Status made = ExecutablePlan::from_planner(planner_, plan, error);
        if (made != Status::Ok) {
            pending_ = queued_trigger_;
            return made;
        }
    }
    stored_plan_ = plan;
    stored_planned_roots_ = planner_.planned_roots();
    stored_version_ = version_token();
    has_stored_ = true;
    return Status::Ok;
}

Status Agent::set_root_tasks(std::span<const TaskRef> roots, ErrorInfo& error) {
    if (disposed_) {
        return unworded(Status::InvalidOperation, error);
    }
    std::vector<int32_t> action_of;
    const Status status = check_roots(roots, action_of, error);
    if (status != Status::Ok) {
        return status;
    }
    roots_.assign(roots.begin(), roots.end());
    action_of_ = std::move(action_of);
    pending_ = ReplanTrigger::RootTasksChanged;
    has_stored_ = false;
    stop_reason_.reset();
    return Status::Ok;
}

Status Agent::request_replan(ErrorInfo& error) {
    if (disposed_) {
        return unworded(Status::InvalidOperation, error);
    }
    pending_ = ReplanTrigger::Requested;
    has_stored_ = false;
    stop_reason_.reset();
    return Status::Ok;
}

Status Agent::resume(ErrorInfo& error) {
    if (disposed_) {
        return unworded(Status::InvalidOperation, error);
    }
    stop_reason_.reset();
    pending_ = ReplanTrigger::Requested;
    has_stored_ = false;
    return Status::Ok;
}

void Agent::on_fact(const SharedFact& fact, const std::vector<std::string>* keys) {
    if (keys != nullptr && !std::binary_search(keys->begin(), keys->end(), fact.key)) {
        return;
    }
    const KeyId key = blackboard_.symbols().keys.find(fact.key);
    if (key < 0) {
        return;
    }
    Value current;
    if (blackboard_.try_get(key, current)) {
        if (fact.value.kind() == ValueKind::String) {
            if (current.kind() == ValueKind::String && blackboard_.string_text(current.as_string()) == fact.text) {
                return;
            }
        } else if (current.strict_equals(fact.value)) {
            return;
        }
    }
    if (fact.value.kind() == ValueKind::String) {
        blackboard_.set_string(key, fact.text);
    } else {
        blackboard_.set(key, fact.value);
    }
}

Status Agent::listen_to(SharedFactChannel& channel, const std::vector<std::string>* keys, int64_t& out,
                        ErrorInfo& error) {
    if (disposed_) {
        return unworded(Status::InvalidOperation, error);
    }
    std::shared_ptr<const std::vector<std::string>> filter;
    if (keys != nullptr) {
        auto sorted = std::make_shared<std::vector<std::string>>(*keys);
        std::sort(sorted->begin(), sorted->end());
        filter = std::move(sorted);
    }
    SharedFactChannel* source = &channel;
    EventSubscription subscription = channel.fact_raised().subscribe([this, source, filter](const SharedFact& fact) {
        if (!source->is_raise_aborted()) {
            on_fact(fact, filter.get());
        }
    });
    const int64_t id = next_listener_++;
    listeners_.push_back(Listener{id, &channel, std::move(subscription)});
    out = id;
    return Status::Ok;
}

void Agent::stop_listening(int64_t listener) {
    for (auto it = listeners_.begin(); it != listeners_.end(); ++it) {
        if (it->id == listener) {
            Listener removed = std::move(*it);
            listeners_.erase(it);
            removed.subscription.reset();
            return;
        }
    }
}

void Agent::stop_listening(const SharedFactChannel& channel) {
    for (auto it = listeners_.begin(); it != listeners_.end();) {
        if (it->channel == &channel) {
            Listener removed = std::move(*it);
            it = listeners_.erase(it);
            removed.subscription.reset();
        } else {
            ++it;
        }
    }
}

Status Agent::dispose(ErrorInfo& error) {
    if (disposed_) {
        return Status::Ok;
    }
    int32_t aborted = -1;
    const Status status = abort_current(aborted, error);
    if (status != Status::Ok) {
        return status;
    }
    plan_ = ExecutablePlan();
    if (options_.planning_queue != nullptr) {
        options_.planning_queue->remove(*this);
    }
    has_stored_ = false;
    while (!listeners_.empty()) {
        Listener last = std::move(listeners_.back());
        listeners_.pop_back();
        last.subscription.reset();
    }
    disposed_ = true;
    return Status::Ok;
}

}  // namespace htn
