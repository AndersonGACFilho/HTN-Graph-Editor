// The agent loop and its world-scoped services (C# HtnAgent, HtnAgentOptions, AgentTickResult, PlanChange,
// ActionExecution, ActionRegistry, SharedFactChannel, SharedFact, PlanningQueue, PlanningQueueFrame and the
// authority, #21 to #24): one agent owns, validates, replans and executes the plan of one NPC with the
// default immediate full replanning; actions stay in the engine and are driven through one callback per
// action ID; shared facts reach the agents listening on a channel; a planning queue defers replans beyond a
// per-frame budget; authority is a value the engine writes or a callback it supplies. Logging stays in the
// engines, subscribed to the agent's events.
#pragma once

#include <array>
#include <cstddef>
#include <cstdint>
#include <deque>
#include <memory>
#include <optional>
#include <span>
#include <string>
#include <string_view>
#include <unordered_map>
#include <vector>

#include "htn/api.hpp"
#include "htn/constraints.hpp"
#include "htn/domain.hpp"
#include "htn/events.hpp"
#include "htn/execution.hpp"
#include "htn/planner.hpp"
#include "htn/status.hpp"
#include "htn/validation.hpp"
#include "htn/world_state.hpp"

namespace htn {

class Agent;
class PlanningQueue;

/** Status an action returns from one tick (C# TaskStatus). Values equal the C ABI's HTN_STATUS_* codes. */
enum class TaskStatus : int32_t {
    /** Still in progress; tick again next agent tick. */
    Running = 0,
    /** Finished successfully. */
    Success = 1,
    /** Finished without achieving its purpose. */
    Failure = 2,
};

/** Lifecycle state of one action execution (C# ActionExecutionState). Values equal HTN_EXECUTION_*. */
enum class ActionExecutionState : int32_t {
    /** Not ticked yet. */
    NotStarted = 0,
    /** Started; the last tick returned Running. */
    Running = 1,
    /** A tick returned Success or Failure and the end call was made. */
    Ended = 2,
    /** Interrupted while running; the abort call was made. */
    Aborted = 3,
};

/** Why an agent stopped (C# AgentStopReason). Values equal the C ABI's HTN_STOP_* codes. */
enum class AgentStopReason : int32_t {
    /** The goal condition holds. */
    GoalReached = 0,
    /** Planning produced no primitive task. */
    NoPlan = 1,
    /** Actions failed on StallLimit consecutive ticks. */
    Stalled = 2,
};

/** Why the agent built a new plan (C# ReplanTrigger). Values equal the C ABI's HTN_TRIGGER_* codes. */
enum class ReplanTrigger : int32_t {
    /** The agent had no plan (first tick or after a stop was cleared). */
    NoPlan = 0,
    /** Every task of the previous plan succeeded. */
    PlanCompleted = 1,
    /** The previous tick's action returned Failure. */
    ActionFailed = 2,
    /** Validation found an InfeasibleTask violation. */
    InfeasibleTask = 3,
    /** Validation found an UnjustifiedMethod violation. */
    UnjustifiedMethod = 4,
    /** request_replan or resume was called. */
    Requested = 5,
    /** set_root_tasks was called. */
    RootTasksChanged = 6,
    /** The agent regained authority and starts without a plan. */
    AuthorityGained = 7,
};

/**
 * The call the core makes to an engine action (C# HtnAction and ActionInstancePool, driven as C#
 * ActionExecution and HtnAgent drive them). Values equal the C ABI's HTN_ACTION_* codes. For one execution
 * the calls come in this order: Rent (the engine takes an instance of the action ID from its pool or
 * creates one), Start once before the first Tick, Tick once per agent tick, then End with the terminal
 * status or Abort when the running action is interrupted, and finally Return (the instance goes back to
 * the engine's pool) after End or after Abort. An execution dropped before it started gets no Return.
 * One agent has at most one execution at a time, so the engine keeps the rented instance per agent (the
 * call context names the agent).
 */
enum class ActionPhase : int32_t {
    Rent = 0,
    Start = 1,
    Tick = 2,
    End = 3,
    Abort = 4,
    Return = 5,
};

/** One call of an engine action. */
struct ActionCall {
    ActionPhase phase = ActionPhase::Rent;
    /** The primitive task being executed (an index of the agent's domain). */
    int32_t task = -1;
    /** The action's index in the registry. */
    int32_t action = -1;
    /** End: the terminal status; otherwise Running. */
    TaskStatus status = TaskStatus::Running;
    /** Number of the agent tick making the call (C# AgentContext.TickIndex); 0 outside a tick. */
    int64_t tick_index = 0;
};

/**
 * An engine action: called with the call, the registration's `user` and the agent's call context. Returns
 * 0, or a negative value to fail the agent call with Status::Callback (the counterpart of a C# action that
 * throws; the value in ErrorInfo::a). A Tick call writes the status (a TaskStatus value) to `*out_status`;
 * any other value is reported as an undefined status. Must not unwind.
 */
using ActionFn = int32_t (*)(const ActionCall& call, void* user, void* context, int32_t* out_status);

/** An action registration: the function and its user pointer. */
struct ActionCallback {
    ActionFn fn = nullptr;
    void* user = nullptr;
};

/**
 * Maps action IDs to engine callbacks (C# ActionRegistry): IDs match kActionIdPattern, are unique, and keep
 * their order of registration (indices 0 to size() - 1). Shared read-only by every agent once filled; not
 * thread-safe for writes. It is the C# IActionIdCatalog for DomainValidator.
 */
class HTN_CORE_API ActionRegistry final : public ActionIdCatalog {
public:
    /** Pattern every action ID must match (C# ActionRegistry.IdPattern). */
    static constexpr std::string_view kActionIdPattern = "^[a-z][a-z0-9_]*(\\.[a-z][a-z0-9_]*)+$";

    /**
     * Registers `callback` under `action_id` and writes its index: Ok; Argument without a message for a
     * null function (C# ArgumentNullException `factory`); Argument (ArgumentKind::ActionId) with `Action id
     * '<id>' must match <pattern>.` for a malformed ID; InvalidOperation with `Action id '<id>' is already
     * registered.` for a repeated one. Nothing is added on failure.
     */
    Status add(std::string_view action_id, ActionCallback callback, int32_t& out, ErrorInfo& error);

    /** Number of registered IDs. */
    int32_t size() const { return static_cast<int32_t>(ids_.size()); }

    /** The index of `action_id`, or -1. */
    int32_t find(std::string_view action_id) const;

    /** Whether `action_id` is registered. */
    bool contains(std::string_view action_id) const override { return find(action_id) >= 0; }

    /** The ID at a valid index. */
    const std::string& id(int32_t index) const { return ids_[static_cast<std::size_t>(index)]; }

    /** The callback at a valid index. */
    const ActionCallback& callback(int32_t index) const { return callbacks_[static_cast<std::size_t>(index)]; }

    /** True when `action_id` matches kActionIdPattern. */
    static bool is_valid_id(std::string_view action_id);

private:
    std::vector<std::string> ids_;
    std::vector<ActionCallback> callbacks_;
    std::unordered_map<std::string, int32_t> index_;
};

/** One execution of an action for one primitive task (C# ActionExecution without the instance). */
struct ActionExecution {
    /** The primitive task being executed. */
    int32_t task = -1;
    /** The action's index in the registry. */
    int32_t action = -1;
    ActionExecutionState state = ActionExecutionState::NotStarted;
    /** Whether a tick returned a status; last_status is meaningful only then. */
    bool has_last_status = false;
    TaskStatus last_status = TaskStatus::Running;
};

/**
 * A fact published to every agent listening on a channel (C# SharedFact), a view valid during the raise
 * only. A String value travels as text (`text`; `value` then has kind String and no meaningful id), because
 * each listening agent interns it into its own blackboard.
 */
struct SharedFact {
    std::string_view key;
    Value value;
    /** The text of a String value; empty otherwise. */
    std::string_view text;
};

/**
 * Per-world channel of shared facts (C# SharedFactChannel); the core never creates a static or default one.
 * Raising calls every subscriber in subscription order on the calling thread; it never plans or ticks.
 * Not copyable or movable.
 */
class HTN_CORE_API SharedFactChannel {
public:
    SharedFactChannel() = default;
    SharedFactChannel(const SharedFactChannel&) = delete;
    SharedFactChannel& operator=(const SharedFactChannel&) = delete;

    /**
     * Publishes a fact to every subscriber: Ok, or Argument (ArgumentKind::Key, `Key must not be blank`) for a
     * blank key, or Callback when a subscriber called abort_raise (the subscribers after it are not called; the
     * code in ErrorInfo::a). `context` is handed to engine subscribers through raise_context().
     */
    Status raise(const SharedFact& fact, void* context, ErrorInfo& error);

    /** Raised for each fact, in raise order (C# FactRaised). Agents subscribe through Agent::listen_to. */
    Event<SharedFact>& fact_raised() { return fact_raised_; }

    /** Called by a subscriber during a raise (a C# handler that throws): the raise stops after it, failing with
     * Callback. */
    void abort_raise(int32_t code);

    /** True while a subscriber has aborted the raise in progress (later subscribers skip). */
    bool is_raise_aborted() const { return aborted_; }

    /** The context of the raise in progress, or null. */
    void* raise_context() const { return context_; }

private:
    Event<SharedFact> fact_raised_;
    void* context_ = nullptr;
    int32_t abort_code_ = 0;
    bool aborted_ = false;
};

/** Summary of one process_frame call (C# PlanningQueueFrame). */
struct PlanningQueueFrame {
    /** Plans built in the call. */
    int32_t plans_built = 0;
    /** Agents still waiting after the call. */
    int32_t deferred = 0;
    /** Time spent planning in the call, in 100 ns ticks (C# TimeSpan ticks). */
    int64_t elapsed_ticks = 0;
};

/** A monotonic clock in 100 ns ticks; a null function uses the core's steady clock. */
struct QueueClock {
    int64_t (*fn)(void* user) = nullptr;
    void* user = nullptr;
};

/**
 * Defers replans beyond a per-frame budget to later frames; one queue per world (C# PlanningQueue, #23).
 * Call process_frame once per frame before the world's agents tick. Agents refer to their queue, which must
 * outlive them or be destroyed first (destroying it detaches its agents, which then plan immediately). Single
 * owner, not thread-safe. Not copyable or movable.
 */
class HTN_CORE_API PlanningQueue {
public:
    /** Default number of plans built per frame. */
    static constexpr int32_t kDefaultMaxPlansPerFrame = 4;

    /**
     * A queue building at most `max_plans_per_frame` plans per frame (at least 1) and stopping once
     * `max_milliseconds_per_frame` of planning time have passed (0: no time limit), timed by `clock`. Argument
     * with `Max plans per frame must be at least 1, got <value>.` (ArgumentKind::MaxPlansPerFrame) or `Max
     * milliseconds per frame must be finite and non-negative, got <value>.` (MaxMillisecondsPerFrame).
     */
    static Status make(int32_t max_plans_per_frame, double max_milliseconds_per_frame, QueueClock clock,
                       std::unique_ptr<PlanningQueue>& out, ErrorInfo& error);

    PlanningQueue(const PlanningQueue&) = delete;
    PlanningQueue& operator=(const PlanningQueue&) = delete;

    /** Detaches every agent still referring to the queue. */
    ~PlanningQueue();

    /** Agents waiting for a plan. */
    int32_t pending_count() const { return static_cast<int32_t>(tickets_.size()); }

    /** Whether `agent` is waiting. */
    bool is_queued(const Agent& agent) const { return tickets_.count(&agent) != 0; }

    /** Plans built per call. */
    int32_t max_plans_per_frame() const { return max_plans_; }

    /** Time budget per call in milliseconds; 0 for none. */
    double max_milliseconds_per_frame() const { return max_milliseconds_; }

    /**
     * Builds plans for waiting agents in FIFO order within the budget, dropping agents stopped, disposed or
     * without authority; always builds at least one plan when an agent is waiting; then raises
     * frame_processed. Writes the number built. A planner error, or an authority callback's, returns that
     * error (details in `error`, the agent in failed_agent(); the agent left the queue and frame_processed is
     * not raised); a frame_processed handler that called abort_frame gives Callback. Each agent plans with its
     * own call context.
     */
    Status process_frame(int32_t& built, ErrorInfo& error);

    /** Raised after each process_frame with what it did (C# FrameProcessed). */
    Event<PlanningQueueFrame>& frame_processed() { return frame_processed_; }

    /** Called by a frame_processed handler (a C# handler that throws): process_frame fails with Callback. */
    void abort_frame(int32_t code);

    /** The agent whose planning failed in the last process_frame, or null. */
    Agent* failed_agent() const { return failed_agent_; }

private:
    friend class Agent;

    PlanningQueue(int32_t max_plans, double max_milliseconds, QueueClock clock);

    struct Ticket {
        Agent* agent;
        int64_t number;
    };

    void enqueue(Agent& agent);
    void remove(const Agent& agent);
    void attach(Agent& agent);
    void detach(const Agent& agent);
    bool try_dequeue(Agent*& agent);
    int64_t now() const;

    int32_t max_plans_;
    double max_milliseconds_;
    QueueClock clock_;
    std::deque<Ticket> order_;
    std::unordered_map<const Agent*, int64_t> tickets_;
    std::vector<Agent*> attached_;
    Event<PlanningQueueFrame> frame_processed_;
    Agent* failed_agent_ = nullptr;
    int64_t next_ticket_ = 0;
    int32_t abort_code_ = 0;
    bool aborted_ = false;
};

/**
 * Where an agent's authority comes from (C# IAuthority): a callback returning 1 (authority), 0 (none) or a
 * negative value (fails the call with Callback), called with its user pointer and the agent's call context.
 * A null function reads the value written with Agent::set_authority (true by default: C# LocalAuthority).
 */
struct AuthorityCallback {
    int32_t (*fn)(void* user, void* context) = nullptr;
    void* user = nullptr;
};

/** Settings of one agent (C# HtnAgentOptions with immediate full replanning). */
struct AgentOptions {
    /** Default number of consecutive failing ticks that stall the agent. */
    static constexpr int32_t kDefaultStallLimit = 5;

    /** Stops the agent with GoalReached when it holds (a constraint over the domain's symbols); none for no goal. */
    std::optional<Constraint> goal;
    /** Consecutive Failure statuses that stop the agent with Stalled; at least 1. */
    int32_t stall_limit = kDefaultStallLimit;
    /** Validate only after a blackboard change or an ended action (true), or every tick. */
    bool validate_only_when_changed = true;
    /** Queue the agent plans through; null plans immediately. */
    PlanningQueue* planning_queue = nullptr;
    /** Authority consulted every tick. */
    AuthorityCallback authority;
};

/**
 * Validates a plan for an agent (the C# agent's internal validation seam, #22 test plan): writes into `out`
 * and returns Ok, or an error. Production agents use PlanValidator.
 */
using AgentValidateFn = Status (*)(const ExecutablePlan& plan, const WorldState& state, void* context,
                                   PlanValidation& out, ErrorInfo& error, void* user);

/** Test-only seams of an agent; production code passes none. */
struct AgentTestHooks {
    AgentValidateFn validate = nullptr;
    void* user = nullptr;
};

/**
 * Result of one agent tick (C# AgentTickResult), valid until the agent's next tick, root change or
 * destruction: the plans share their arrays with the agent's, and the violation is one of the agent's
 * validation buffers.
 */
struct AgentTickResult {
    /** Number of the tick, starting at 1. */
    int64_t tick_index = 0;
    /** Primitive executed in this tick, or -1. */
    int32_t task = -1;
    /** Whether an action returned a status; status is meaningful only then. */
    bool has_status = false;
    TaskStatus status = TaskStatus::Running;
    /** Whether a new plan was adopted in this tick; trigger is meaningful only then. */
    bool replanned = false;
    ReplanTrigger trigger = ReplanTrigger::NoPlan;
    /** The plan adopted in this tick (its tasks are C# PlannedTasks); empty unless replanned. */
    ExecutablePlan new_plan;
    /** The agent's plan after the tick (its remaining tasks are C# RemainingPlan). */
    ExecutablePlan plan_after_tick;
    /** Violation that triggered the replan, or null. */
    const PlanValidation* violation = nullptr;
    /** Primitive whose running action was aborted in this tick, or -1. */
    int32_t aborted_task = -1;
    /** Whether the agent stopped in this tick or was already stopped; stop_reason is meaningful only then. */
    bool has_stop_reason = false;
    AgentStopReason stop_reason = AgentStopReason::GoalReached;
    /** `Goal reached.`, `No valid plan.` or `Stalled after <n> failing ticks.` when stopped; empty otherwise. */
    std::string_view message;
    /** True when the tick needed a plan and is waiting for the planning queue. */
    bool waiting_for_planning = false;
    /** True when the tick did nothing because the instance lacks authority. */
    bool skipped_without_authority = false;

    /** Tasks of the new plan when replanned, else empty (C# PlannedTasks). */
    std::span<const int32_t> planned_tasks() const { return replanned ? new_plan.tasks() : std::span<const int32_t>(); }

    /** Tasks still pending after this tick (C# RemainingPlan). */
    std::span<const int32_t> remaining_plan() const { return plan_after_tick.remaining_tasks(); }
};

/** A plan replacement and why it happened (C# PlanChange), a view valid only while the handler runs. */
struct PlanChange {
    /** Tick in which the plan was replaced. */
    int64_t tick_index = 0;
    /** Plan discarded, with its cursor at the moment it was cut (empty when there was none). */
    ExecutablePlan previous_plan;
    /** Plan adopted (empty when planning produced no task). */
    ExecutablePlan new_plan;
    ReplanTrigger trigger = ReplanTrigger::NoPlan;
    /** Violation behind the trigger, or null. */
    const PlanValidation* violation = nullptr;
    /** Roots the planner could not plan. */
    std::span<const TaskRef> unplanned_roots;
};

/**
 * Owns, validates, replans and executes the plan of one NPC (C# HtnAgent with ReplanMode.Full and the
 * immediate replan policy, #22 to #24). It plans with a planner it does not own (single owner: one agent
 * per planner), executes engine actions through a registry, and reads and writes a blackboard (a state of
 * the planner's domain) that it does not own; all three must outlive it. Every callback (actions, free logic,
 * strategies, events, authority) receives the agent's call context. Destroying it disposes it. Single owner,
 * not thread-safe, not reentrant (tick from inside its own tick is Reentrant). Not copyable or movable.
 */
class HTN_CORE_API Agent {
public:
    /** Number of validation buffers an agent uses (see create). */
    static constexpr std::size_t kValidationBuffers = 3;

    /**
     * Creates an agent with id `id` (C# AgentContext.AgentId), copying `roots`. Fails with Argument
     * (ArgumentKind::StallLimit, `Stall limit must be at least 1, got <value>.`) for a stall limit below 1;
     * Argument without a message for a blackboard of another domain, a root index outside the domain or the
     * wrong number of validation buffers; and InvalidOperation with the C# message `Primitive tasks [<ids>] have no
     * action or use action ids that are not registered: [<action ids>].` (an unbound action prints `none`) when a
     * primitive reachable from the roots has no registered action. A root with index -1 (an unknown task
     * type) is not checked; planning fails on it. `validations`, when not empty, are the kValidationBuffers
     * buffers (states of the domain) the agent validates into, owned by the caller and outliving the agent;
     * otherwise the agent owns its own.
     */
    static Status create(std::string_view id, Planner& planner, const ActionRegistry& actions, WorldState& blackboard,
                         std::span<const TaskRef> roots, AgentOptions options, void* context,
                         std::unique_ptr<Agent>& out, ErrorInfo& error,
                         std::span<PlanValidation* const> validations = {}, AgentTestHooks hooks = {});

    Agent(const Agent&) = delete;
    Agent& operator=(const Agent&) = delete;

    /** Disposes the agent (errors of the abort are dropped) and releases its subscriptions. */
    ~Agent();

    /** Identifier of the agent. */
    const std::string& id() const { return id_; }

    /** The planner used for every replan. */
    Planner& planner() const { return planner_; }

    /** The registry resolving the primitives' action IDs. */
    const ActionRegistry& actions() const { return actions_; }

    /** The blackboard. */
    WorldState& blackboard() const { return blackboard_; }

    /** The domain (the planner's). */
    const Domain& domain() const { return planner_.domain(); }

    /** The settings. */
    const AgentOptions& options() const { return options_; }

    /** Root tasks planned on every replan, in order. */
    std::span<const TaskRef> root_tasks() const { return roots_; }

    /** Plan being executed; the empty plan when there is none. */
    const ExecutablePlan& plan() const { return plan_; }

    /** Execution of the current primitive, or null when none has started. */
    const ActionExecution* current_execution() const { return current_.has_value() ? &*current_ : nullptr; }

    /** Number of ticks run. */
    int64_t tick_count() const { return tick_count_; }

    /** Whether the agent is stopped. */
    bool is_stopped() const { return stop_reason_.has_value(); }

    /** Why the agent stopped; empty when running. */
    std::optional<AgentStopReason> stop_reason() const { return stop_reason_; }

    /** Whether the agent is waiting in its planning queue or holds a plan not yet adopted. */
    bool is_waiting_for_planning() const;

    /** Whether the last tick had authority; true before the first tick. */
    bool had_authority() const { return had_authority_; }

    /** Whether dispose completed. */
    bool is_disposed() const { return disposed_; }

    /** The call context handed to every callback. */
    void* context() const { return context_; }

    /** Replaces the call context. */
    void set_context(void* context) { context_ = context; }

    /** Writes the authority read when no authority callback is set (true until written). */
    void set_authority(bool has_authority) { authority_value_ = has_authority; }

    /** The result of the last tick (valid as AgentTickResult says). */
    const AgentTickResult& last_result() const { return result_; }

    /**
     * Runs one tick (C# Tick): count, authority, observe, goal, decide, replan, execute one step, report; the
     * result goes to last_result(). Returns Ok, or an error that leaves the agent exactly as the C# agent is
     * left by the matching exception: a planner, validation, goal, effect or free-logic error, an action
     * callback's (Callback), an undefined status (InvalidOperation, `Action '<id>' returned undefined status
     * <n>.`), an authority callback's, a handler that called abort_tick (Callback), Reentrant from inside the
     * agent's own tick, InvalidOperation without a message after dispose.
     */
    Status tick(ErrorInfo& error);

    /** Replaces the roots (the check of create); the next tick aborts the running action and replans. */
    Status set_root_tasks(std::span<const TaskRef> roots, ErrorInfo& error);

    /** Asks for a replan from the roots on the next tick; clears a stop. */
    Status request_replan(ErrorInfo& error);

    /** Clears a stop; the next tick replans. */
    Status resume(ErrorInfo& error);

    /**
     * Writes the facts of `channel` into the blackboard (C# ListenTo): a fact is skipped when `keys` is given
     * and does not contain its key, when the domain does not know its key, or when the blackboard already
     * holds a strictly equal value; otherwise it is set (bumping the version). Returns the listener's id
     * (never 0) for stop_listening. The channel may be destroyed first.
     */
    Status listen_to(SharedFactChannel& channel, const std::vector<std::string>* keys, int64_t& out, ErrorInfo& error);

    /** Stops one listener; a no-op for an id that is gone. */
    void stop_listening(int64_t listener);

    /** Stops every listener on `channel`. */
    void stop_listening(const SharedFactChannel& channel);

    /**
     * Aborts the running action, empties the plan, leaves the queue and releases the subscriptions (C#
     * Dispose). An abort error is returned and leaves the agent undisposed, as the C# exception does; a
     * second call does nothing.
     */
    Status dispose(ErrorInfo& error);

    /**
     * Counts a change of the engine's blackboard that the native state cannot hold (a key the domain does not
     * know): the next tick observes a change, as the C# agent observes its blackboard's version.
     */
    void note_external_change() { ++external_changes_; }

    /** Raised once per tick of a running agent with its result (C# Ticked). */
    Event<AgentTickResult>& ticked() { return ticked_; }

    /** Raised whenever the agent replaces its plan (C# PlanChanged). */
    Event<PlanChange>& plan_changed() { return plan_changed_; }

    /** Raised once when the agent stops, after ticked of the same tick (C# Stopped). */
    Event<AgentStopReason>& stopped() { return stopped_; }

    /**
     * Raised at the start of a tick when the blackboard changed since the previous tick (C# BlackboardChanged),
     * with a snapshot the agent reuses: copy it to keep it.
     */
    Event<WorldState>& blackboard_changed() { return blackboard_changed_; }

    /** Called by a handler of the agent's events during a tick (a C# handler that throws): the tick stops
     * after it and fails with Callback. */
    void abort_tick(int32_t code);

    /** The validation buffers (kValidationBuffers of them). */
    std::span<PlanValidation* const> validation_buffers() const { return buffers_; }

private:
    friend class PlanningQueue;

    struct Listener {
        int64_t id;
        const SharedFactChannel* channel;
        EventSubscription subscription;
    };

    Agent(std::string_view id, Planner& planner, const ActionRegistry& actions, WorldState& blackboard,
          AgentOptions options, void* context, AgentTestHooks hooks);

    Status check_roots(std::span<const TaskRef> roots, std::vector<int32_t>& action_of, ErrorInfo& error) const;
    Status read_authority(bool& out, ErrorInfo& error);
    Status observe(bool& changed, ErrorInfo& error);
    Status decide(bool validation_due, std::optional<ReplanTrigger>& trigger, int32_t& violation, ErrorInfo& error);
    Status validate(const ExecutablePlan& plan, int32_t& found, ErrorInfo& error);
    Status enqueue(ReplanTrigger trigger, int32_t violation, int32_t& aborted, ErrorInfo& error);
    Status try_adopt_stored(bool& adopted, std::optional<ReplanTrigger>& trigger, int32_t& violation, ErrorInfo& error);
    Status replan(ReplanTrigger trigger, int32_t violation, int32_t& aborted, ErrorInfo& error);
    Status install_full(ReplanTrigger trigger, int32_t violation, const ExecutablePlan& plan, int32_t planned_roots,
                        int32_t& aborted, ErrorInfo& error);
    Status execute(int32_t task, TaskStatus& status, ErrorInfo& error);
    Status abort_current(int32_t& aborted, ErrorInfo& error);
    Status call_action(ActionPhase phase, const ActionExecution& execution, TaskStatus status, int32_t* out_status,
                       ErrorInfo& error);
    Status plan_from_queue(ErrorInfo& error);
    Status finish(ErrorInfo& error);
    Status aborted_status(ErrorInfo& error) const;
    void reset_result();
    void skip_without_authority_result(int32_t aborted);
    void waiting_result(int32_t aborted);
    void stop_result(AgentStopReason reason, std::optional<ReplanTrigger> trigger, int32_t violation, int32_t task,
                     int32_t aborted, std::optional<TaskStatus> status);
    void on_fact(const SharedFact& fact, const std::vector<std::string>* keys);
    void release();
    const PlanValidation* violation_at(int32_t index) const;
    int64_t version_token() const { return blackboard_.version() + external_changes_; }
    std::string_view message_for(AgentStopReason reason, int32_t failures);

    std::string id_;
    Planner& planner_;
    const ActionRegistry& actions_;
    WorldState& blackboard_;
    AgentOptions options_;
    AgentTestHooks hooks_;
    void* context_;
    PlanValidator validator_;
    std::vector<std::unique_ptr<PlanValidation>> owned_buffers_;
    std::array<PlanValidation*, kValidationBuffers> buffers_{};
    std::vector<TaskRef> roots_;
    std::vector<int32_t> action_of_;
    std::optional<ReplanTrigger> pending_;
    ExecutablePlan plan_;
    std::optional<ExecutablePlan> failed_plan_;
    std::optional<ExecutablePlan> cut_plan_;
    std::optional<int64_t> last_version_;
    int64_t external_changes_ = 0;
    bool action_ended_ = false;
    int32_t consecutive_failures_ = 0;
    int32_t standing_ = -1;
    int32_t queued_violation_ = -1;
    ReplanTrigger queued_trigger_ = ReplanTrigger::NoPlan;
    bool has_stored_ = false;
    ExecutablePlan stored_plan_;
    int32_t stored_planned_roots_ = 0;
    int64_t stored_version_ = 0;
    std::optional<ActionExecution> current_;
    int64_t tick_count_ = 0;
    std::optional<AgentStopReason> stop_reason_;
    bool had_authority_ = true;
    bool authority_value_ = true;
    bool disposed_ = false;
    bool ticking_ = false;
    bool aborted_ = false;
    int32_t abort_code_ = 0;
    AgentTickResult result_;
    std::string message_;
    WorldState snapshot_;
    std::vector<Listener> listeners_;
    int64_t next_listener_ = 1;
    Event<AgentTickResult> ticked_;
    Event<PlanChange> plan_changed_;
    Event<AgentStopReason> stopped_;
    Event<WorldState> blackboard_changed_;
};

}  // namespace htn
