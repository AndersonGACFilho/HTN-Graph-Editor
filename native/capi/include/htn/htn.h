/* C ABI of the HTN native core.
 *
 * Rules: every argument is blittable (integers, doubles, pointers, plain structs passed by
 * pointer); buffers are owned by the caller; every function that can fail returns an
 * int32_t status (HTN_OK, HTN_NO_PLAN or a negative HTN_ERR_* code) and never lets a C++
 * exception escape. Handles are opaque. A builder has one owner and builds one domain; a domain is
 * immutable once built and may be shared read-only by any number of threads (no function writes
 * it). Builders, states, planners, reports, strategies, executable plans and validations have a single
 * owner; a domain must outlive the states, planners, reports, executable plans and validations made from
 * it.
 *
 * Text is UTF-8. Functions that return text copy it into a caller buffer of `capacity` bytes:
 * *out_length is always the text's length in bytes (without terminator); the text and a
 * terminating 0 are written when capacity > length, otherwise HTN_ERR_CAPACITY is returned and
 * nothing is written. Error messages come from the core, worded exactly as the C# core words
 * them; adapters map the status to their error type and show the message unchanged. */
#ifndef HTN_H
#define HTN_H

#include <stdint.h>

#if defined(HTN_STATIC)
#define HTN_API
#elif defined(_WIN32)
#if defined(HTN_BUILDING)
#define HTN_API __declspec(dllexport)
#else
#define HTN_API __declspec(dllimport)
#endif
#else
#define HTN_API __attribute__((visibility("default")))
#endif

#ifdef __cplusplus
extern "C" {
#endif

/** Version of this ABI; bumped on every incompatible change. */
#define HTN_ABI_VERSION 8

typedef struct htn_builder htn_builder;
typedef struct htn_domain htn_domain;
typedef struct htn_state htn_state;
typedef struct htn_planner htn_planner;
typedef struct htn_report htn_report;
typedef struct htn_strategy htn_strategy;
typedef struct htn_cost_recorder htn_cost_recorder;
typedef struct htn_executable_plan htn_executable_plan;
typedef struct htn_validation htn_validation;
typedef struct htn_actions htn_actions;
typedef struct htn_agent htn_agent;
typedef struct htn_channel htn_channel;
typedef struct htn_queue htn_queue;

/** Status codes. */
enum {
    HTN_OK = 0,
    HTN_NO_PLAN = 1,
    HTN_ERR_ARGUMENT = -1,
    HTN_ERR_CAPACITY = -2,
    HTN_ERR_INVALID_ID = -3,   /* not returned since ABI 4 (build problems are HTN_ERR_DEFINITION) */
    HTN_ERR_DUPLICATE_ID = -4, /* not returned since ABI 4 */
    HTN_ERR_TYPE = -5,
    HTN_ERR_MISSING_KEY = -6,
    HTN_ERR_OVERFLOW = -7,
    HTN_ERR_CALLBACK = -8,
    HTN_ERR_OUT_OF_MEMORY = -9,
    HTN_ERR_FROZEN = -10,
    HTN_ERR_UNSUPPORTED = -11,
    HTN_ERR_REENTRANT = -12,
    HTN_ERR_DIVIDE_BY_ZERO = -13,
    HTN_ERR_INVALID_OPERATION = -14,
    HTN_ERR_NOT_FOUND = -15,
    HTN_ERR_DEFINITION = -16, /* a build with problems: htn_builder_problem_count, htn_builder_problem_utf8 */
    HTN_ERR_METHOD_ORDERING = -17, /* a strategy's order is not a permutation of the feasible methods */
    HTN_ERR_UNKNOWN_TASK_TYPE = -18 /* a root of an unknown type (index -1), reached by the planner */
};

/** Value kinds. */
enum { HTN_KIND_BOOL = 0, HTN_KIND_INT = 1, HTN_KIND_FLOAT = 2, HTN_KIND_STRING = 3 };

/** Condition operators. */
enum {
    HTN_COND_EQUAL = 0,
    HTN_COND_NOT_EQUAL = 1,
    HTN_COND_GREATER = 2,
    HTN_COND_LESS = 3,
    HTN_COND_GREATER_OR_EQUAL = 4,
    HTN_COND_LESS_OR_EQUAL = 5
};

/** Effect operators. */
enum {
    HTN_EFFECT_SET = 0,
    HTN_EFFECT_ADD = 1,
    HTN_EFFECT_SUBTRACT = 2,
    HTN_EFFECT_MULTIPLY = 3,
    HTN_EFFECT_DIVIDE = 4,
    HTN_EFFECT_MODULO = 5,
    HTN_EFFECT_POWER = 6,
    HTN_EFFECT_FLOOR_DIVIDE = 7,
    HTN_EFFECT_NOT = 8
};

/** Effect set types. */
enum { HTN_EFFECT_TYPE_PLAN_ONLY = 0, HTN_EFFECT_TYPE_PLAN_AND_EXECUTE = 1 };

/** How free logic was written: a function passed directly (C# lambda) or a class written for it. */
enum { HTN_LOGIC_LAMBDA = 0, HTN_LOGIC_CLASS = 1 };

/** What htn_error.element, htn_error.op and htn_error.group refer to. */
enum { HTN_ELEMENT_NONE = 0, HTN_ELEMENT_PRIMITIVE = 1, HTN_ELEMENT_METHOD = 2, HTN_ELEMENT_COMPOUND = 3 };
enum { HTN_OP_NONE = 0, HTN_OP_CONDITION = 1, HTN_OP_EFFECT = 2 };
enum { HTN_GROUP_NONE = 0, HTN_GROUP_CONSTRAINT = 1, HTN_GROUP_EFFECT_SET = 2 };

/** Which argument an HTN_ERR_ARGUMENT is about (htn_error.argument), named as the C# core names it. */
enum {
    HTN_ARG_NONE = 0,
    HTN_ARG_NAME = 1,        /* a constraint or effect set name */
    HTN_ARG_OPERATOR = 2,    /* an operator outside the enum; the value is in htn_error.op */
    HTN_ARG_VALUE = 3,       /* an effect operand */
    HTN_ARG_DEFAULT = 4,     /* an effect default */
    HTN_ARG_TYPE = 5,        /* an effect set type outside the enum; the value is in htn_error.a */
    HTN_ARG_SOURCE_LINE = 6, /* a negative source line; the value is in htn_error.a */
    HTN_ARG_LOGIC = 7,       /* the name of a free-logic class */
    HTN_ARG_LIBRARY = 8,     /* a name already in the library htn_error.group_kind names */
    HTN_ARG_KEY = 9,         /* a key id the domain does not know */
    HTN_ARG_CONSTRAINT_NAME = 10,    /* a constraint referenced by name (C# constraintName) */
    HTN_ARG_EFFECT_SET_NAME = 11,    /* an effect set referenced by name (C# effectSetName) */
    HTN_ARG_NAME_OR_ID = 12,         /* a primitive referenced by name or ID (C# nameOrId) */
    HTN_ARG_COMPOUND_NAME_OR_ID = 13, /* a compound referenced by name or ID (C# compoundNameOrId) */
    HTN_ARG_ACTION_ID = 14,          /* an action ID (C# actionId) */
    HTN_ARG_PREFIX = 15,             /* the qualifier of htn_stable_id_qualify (C# prefix) */
    HTN_ARG_ID = 16,                 /* the ID of htn_stable_id_qualify (C# id) */
    HTN_ARG_ELEMENT = 20,            /* a declaration index or object id the builder does not know */
    HTN_ARG_SCORES = 21,             /* a method score: a repeated method ID or no score (C# scores) */
    HTN_ARG_SCORE_KEY = 22,          /* the key of a key score (C# key) */
    HTN_ARG_MAX_DEPTH = 23,          /* a depth limit outside [1, 1024] (C# maxDepth); the value in htn_error.a */
    HTN_ARG_START_INDEX = 24,        /* a record's start index (C# startIndex) */
    HTN_ARG_END_INDEX = 25,          /* a record's end index (C# endIndex) */
    HTN_ARG_DEPTH = 26,              /* a record's depth (C# depth) */
    HTN_ARG_FAILED = 27,             /* a record's failed count outside [0, candidates] */
    HTN_ARG_DECOMPOSITIONS = 28,     /* a record ending beyond an executable plan's tasks (C# decompositions) */
    HTN_ARG_REMAINING_DECOMPOSITIONS = 29, /* a record ending beyond the remaining tasks (remainingDecompositions) */
    HTN_ARG_STALL_LIMIT = 30, /* an agent's stall limit below 1 (C# stallLimit); the value in htn_error.a */
    HTN_ARG_MAX_PLANS_PER_FRAME = 31, /* a queue's plans per frame below 1 (C# maxPlansPerFrame) */
    HTN_ARG_MAX_MILLISECONDS_PER_FRAME = 32, /* a queue's negative or NaN time budget (C# maxMillisecondsPerFrame) */
    HTN_ARG_SHARED_FACT_KEY = 33 /* a blank shared fact key (C# key) */
};

/** Task kinds of htn_task_ref. A root with index -1 is a task of an unknown type (C# a task that is
 * neither a PrimitiveTask nor a CompoundTask): the planner fails with HTN_ERR_UNKNOWN_TASK_TYPE when it
 * reaches it. */
enum { HTN_TASK_PRIMITIVE = 0, HTN_TASK_COMPOUND = 1 };

/** Planner events (htn_planner_subscribe) and the kinds of trace entries (C# PlanningTraceKind). */
enum { HTN_EVENT_PLAN_BUILT = 0, HTN_EVENT_PLAN_DECIDED = 1, HTN_EVENT_TRACE_RECORDED = 2 };
enum {
    HTN_TRACE_ROOT_STARTED = 0,
    HTN_TRACE_COMPOUND_EXPANDED = 1,
    HTN_TRACE_METHOD_APPLIED = 2,
    HTN_TRACE_METHOD_FAILED = 3,
    HTN_TRACE_PRIMITIVE_PLANNED = 4,
    HTN_TRACE_PRIMITIVE_REJECTED = 5,
    HTN_TRACE_DEPTH_LIMIT_REACHED = 6,
    HTN_TRACE_ROOT_UNPLANNED = 7
};

/** Kinds of a plan violation (C# PlanViolationKind; fixtures write INFEASIBLE_TASK and UNJUSTIFIED_METHOD). */
enum { HTN_VIOLATION_INFEASIBLE_TASK = 0, HTN_VIOLATION_UNJUSTIFIED_METHOD = 1 };

/** Agents (ABI 8): action statuses (C# TaskStatus), execution states (C# ActionExecutionState), stop reasons
 * (C# AgentStopReason), replan triggers (C# ReplanTrigger), the phases of an action call, and the events of
 * agents, queues and channels (htn_agent_subscribe, htn_queue_subscribe, htn_channel_subscribe). */
enum { HTN_STATUS_RUNNING = 0, HTN_STATUS_SUCCESS = 1, HTN_STATUS_FAILURE = 2 };
enum { HTN_EXECUTION_NOT_STARTED = 0, HTN_EXECUTION_RUNNING = 1, HTN_EXECUTION_ENDED = 2, HTN_EXECUTION_ABORTED = 3 };
enum { HTN_STOP_GOAL_REACHED = 0, HTN_STOP_NO_PLAN = 1, HTN_STOP_STALLED = 2 };
enum {
    HTN_TRIGGER_NO_PLAN = 0,
    HTN_TRIGGER_PLAN_COMPLETED = 1,
    HTN_TRIGGER_ACTION_FAILED = 2,
    HTN_TRIGGER_INFEASIBLE_TASK = 3,
    HTN_TRIGGER_UNJUSTIFIED_METHOD = 4,
    HTN_TRIGGER_REQUESTED = 5,
    HTN_TRIGGER_ROOT_TASKS_CHANGED = 6,
    HTN_TRIGGER_AUTHORITY_GAINED = 7
};
enum {
    HTN_ACTION_RENT = 0,
    HTN_ACTION_START = 1,
    HTN_ACTION_TICK = 2,
    HTN_ACTION_END = 3,
    HTN_ACTION_ABORT = 4,
    HTN_ACTION_RETURN = 5
};
enum {
    HTN_AGENT_EVENT_TICKED = 0, /* payload: htn_tick_result */
    HTN_AGENT_EVENT_PLAN_CHANGED = 1, /* payload: htn_plan_change */
    HTN_AGENT_EVENT_STOPPED = 2, /* payload: int32_t stop reason */
    HTN_AGENT_EVENT_BLACKBOARD_CHANGED = 3, /* payload: htn_state (the snapshot; copy it to keep it) */
    HTN_QUEUE_EVENT_FRAME_PROCESSED = 4, /* payload: htn_queue_frame */
    HTN_CHANNEL_EVENT_FACT_RAISED = 5 /* payload: htn_shared_fact */
};

/** Validation severities (C# ValidationSeverity) and element kinds (C# ValidationElementKind). */
enum { HTN_SEVERITY_ERROR = 0, HTN_SEVERITY_WARNING = 1, HTN_SEVERITY_INFO = 2 };
enum {
    HTN_VALIDATION_DOMAIN = 0,
    HTN_VALIDATION_COMPOUND = 1,
    HTN_VALIDATION_METHOD = 2,
    HTN_VALIDATION_PRIMITIVE = 3,
    HTN_VALIDATION_CONSTRAINT = 4,
    HTN_VALIDATION_EFFECT_SET = 5
};

/** A world value, 16 bytes: Bool (0 or 1), Int and String (an interned string id) use `i`,
 * Float uses `f`. String ids below the domain's string count are its literals
 * (htn_domain_intern_string); a state interns other texts above them (htn_state_intern_string). */
typedef struct htn_value {
    int32_t kind;
    int32_t reserved;
    union {
        int64_t i;
        double f;
    } u;
} htn_value;

/** A primitive or compound task of a domain by index, 8 bytes. */
typedef struct htn_task_ref {
    int32_t kind; /* HTN_TASK_* */
    int32_t index;
} htn_task_ref;

/** Shape of a compound, 8 bytes. */
typedef struct htn_compound_summary {
    int32_t method_count;
    int32_t is_behavior; /* 1 when tagged Behavior */
} htn_compound_summary;

/** Shape of a method, 16 bytes. */
typedef struct htn_method_summary {
    int32_t compound; /* index of the compound whose methods include it */
    int32_t precondition_count;
    int32_t invariant_count;
    int32_t subtask_count;
} htn_method_summary;

/** Shape of a primitive, 16 bytes. */
typedef struct htn_primitive_summary {
    int32_t has_action; /* 1 when an action ID is bound */
    int32_t precondition_count;
    int32_t effect_set_count;
    int32_t reserved;
} htn_primitive_summary;

/** Severity and element kind of a validation issue, 8 bytes. */
typedef struct htn_issue {
    int32_t severity; /* HTN_SEVERITY_* */
    int32_t element_kind; /* HTN_VALIDATION_* */
} htn_issue;

/** A decomposition record, 32 bytes: plan[start, end) came from method `method` of compound `compound` at
 * `depth`; its candidates (the strategy's order) are candidates[candidate_start, candidate_start +
 * candidate_count) of the planner's candidate pool, and its failed methods the first failed_count of them. */
typedef struct htn_record {
    int32_t method;
    int32_t compound;
    int32_t start;
    int32_t end;
    int32_t depth;
    int32_t candidate_start;
    int32_t candidate_count;
    int32_t failed_count;
} htn_record;

/** Details of the last failure, 64 bytes; fields that do not apply are -1 (ids, kinds) or 0. */
typedef struct htn_error {
    int32_t code;
    int32_t element; /* primitive, method or compound index */
    int32_t element_kind; /* HTN_ELEMENT_* */
    int32_t key;
    int32_t op; /* HTN_COND_* or HTN_EFFECT_* */
    int32_t op_kind; /* HTN_OP_* */
    int32_t left_kind; /* operand kinds of HTN_ERR_TYPE */
    int32_t right_kind;
    int32_t group; /* constraint or effect set id */
    int32_t group_kind; /* HTN_GROUP_* */
    int32_t argument; /* HTN_ARG_* of HTN_ERR_ARGUMENT */
    int32_t reserved;
    int64_t a; /* Int overflow left operand, the code a callback returned, an effect set
                  type, a source line, or the trial depth before a free-logic effect set */
    int64_t b; /* Int overflow right operand, or the trial depth after it */
} htn_error;

/** A condition `key op expected`, 24 bytes. */
typedef struct htn_condition {
    int32_t key;
    int32_t op; /* HTN_COND_* */
    htn_value expected;
} htn_condition;

/** An effect `key op= operand`, 48 bytes; `default_value` is read only when has_default is 1. */
typedef struct htn_effect {
    int32_t key;
    int32_t op; /* HTN_EFFECT_* */
    htn_value operand;
    int32_t has_default;
    int32_t reserved;
    htn_value default_value;
} htn_effect;

/** One entry of an unsatisfied-condition report, 32 bytes. */
typedef struct htn_unsatisfied {
    int32_t constraint; /* constraint id */
    int32_t condition; /* index of the failed condition in the constraint; -1 for free logic */
    int32_t key; /* key of the failed condition; -1 for free logic */
    int32_t has_actual; /* 1 when the key was present (its value in `actual`), 0 when missing */
    htn_value actual; /* String ids are those of the evaluated state */
} htn_unsatisfied;

/** Shape of a constraint or effect set, 24 bytes. */
typedef struct htn_group_info {
    int32_t count; /* conditions or effects; 0 for free logic */
    int32_t opaque; /* 1 for free logic, 0 for data */
    int32_t type; /* HTN_EFFECT_TYPE_* of an effect set; 0 for a constraint */
    int32_t origin_kind; /* HTN_LOGIC_* of free logic; -1 for data */
    int32_t source_line; /* line of a lambda; 0 otherwise */
    int32_t reserved;
} htn_group_info;

/** Payload of HTN_EVENT_PLAN_BUILT (C# PlanningStats): a view valid only during the callback. */
typedef struct htn_planning_stats {
    int64_t duration_ticks; /* 100 ns ticks (C# TimeSpan ticks) */
    int32_t feasible_count;
    int32_t tried_count;
    int32_t backtracks;
    int32_t max_depth;
    const int32_t* feasible_methods; /* method indices of every expansion, in expansion order */
    const int32_t* tried_methods; /* method indices, in attempt order */
} htn_planning_stats;

/** Payload of HTN_EVENT_PLAN_DECIDED: the returned records and their candidate pool, valid only during the
 * callback. */
typedef struct htn_plan_decision {
    int32_t record_count;
    int32_t candidate_count;
    const htn_record* records;
    const int32_t* candidates;
} htn_plan_decision;

/** A method filtered out of an expansion, 16 bytes: its failed conditions are conditions[condition_start,
 * condition_start + condition_count) of the trace entry. */
typedef struct htn_infeasible {
    int32_t method;
    int32_t condition_start;
    int32_t condition_count;
    int32_t reserved;
} htn_infeasible;

/** Payload of HTN_EVENT_TRACE_RECORDED (C# PlanningTraceEntry): a view valid only during the callback.
 * Fields that do not apply to the kind are -1 or empty. */
typedef struct htn_trace_entry {
    int32_t kind; /* HTN_TRACE_* */
    int32_t depth;
    htn_task_ref task; /* root, compound or primitive (index -1 for a root of an unknown type) */
    int32_t method; /* METHOD_APPLIED, METHOD_FAILED */
    int32_t start; /* PRIMITIVE_PLANNED: plan index; METHOD_APPLIED: span start */
    int32_t end; /* METHOD_APPLIED: span end */
    int32_t feasible_count; /* COMPOUND_EXPANDED */
    int32_t offered_count;
    int32_t infeasible_count;
    int32_t condition_count; /* PRIMITIVE_REJECTED: failed preconditions; COMPOUND_EXPANDED: all infeasible methods' */
    int32_t reserved;
    const int32_t* feasible; /* feasible methods, port order */
    const int32_t* offered; /* the strategy's order */
    const htn_infeasible* infeasible; /* methods filtered out, port order */
    const htn_unsatisfied* conditions; /* failed conditions, preconditions then invariants per method */
    const htn_state* state; /* the simulated state, read-only (String actuals are its ids) */
} htn_trace_entry;

/** Planning cost accumulated by a recorder (C# PlanningCost), 40 bytes. */
typedef struct htn_planning_cost {
    int64_t total_duration_ticks;
    int32_t plans_built;
    int32_t replans;
    int32_t feasible_methods;
    int32_t tried_methods;
    int32_t backtracks;
    int32_t max_depth;
    int32_t decisions;
    int32_t reserved;
} htn_planning_cost;

/** The shape and cursor of an executable plan, 24 bytes. */
typedef struct htn_plan_cursor {
    int32_t task_count; /* every task, executed ones included */
    int32_t record_count;
    int32_t candidate_count; /* size of the plan's candidate pool */
    int32_t
        executed_count; /* the cursor: tasks that already succeeded; the plan is complete when it equals task_count */
    int32_t current; /* primitive index at the cursor, -1 when the plan is complete */
    int32_t current_started; /* 1 when the task at the cursor runs */
} htn_plan_cursor;

/** The first violation of a validated plan (C# PlanViolation without its lists), 32 bytes. */
typedef struct htn_violation {
    int32_t kind; /* HTN_VIOLATION_* */
    int32_t plan_index; /* position in the remaining plan where validation stopped */
    int32_t replan_target; /* compound to decompose again, -1 when no record contains the position */
    int32_t method; /* UNJUSTIFIED_METHOD: the method whose conditions failed; -1 otherwise */
    int32_t task; /* INFEASIBLE_TASK: the primitive that cannot execute; -1 otherwise */
    int32_t condition_count; /* entries of htn_validation_conditions */
    int32_t key_count; /* entries of htn_validation_keys */
    int32_t reserved;
} htn_violation;

/** One call of an engine action (ABI 8), 24 bytes. */
typedef struct htn_action_call {
    int32_t phase; /* HTN_ACTION_* */
    int32_t task; /* the primitive being executed */
    int32_t action; /* the action's index in the registry */
    int32_t status; /* HTN_ACTION_END: the terminal status; otherwise HTN_STATUS_RUNNING */
    int64_t tick_index; /* the agent tick making the call (C# AgentContext.TickIndex); 0 outside a tick */
} htn_action_call;

/** What an agent reports about itself (ABI 8), 40 bytes. */
typedef struct htn_agent_info {
    int64_t tick_count;
    int32_t stop_reason; /* HTN_STOP_*, -1 while running */
    int32_t waiting_for_planning; /* 1 while queued or holding a plan not yet adopted */
    int32_t had_authority; /* 1 when the last tick had authority (and before the first) */
    int32_t disposed;
    int32_t execution_task; /* the current execution's primitive, -1 when none */
    int32_t execution_action; /* its action index, -1 when none */
    int32_t execution_state; /* HTN_EXECUTION_*, -1 when none */
    int32_t execution_last_status; /* HTN_STATUS_*, -1 before its first tick or when none */
} htn_agent_info;

/** Payload of HTN_AGENT_EVENT_TICKED and the result of htn_agent_result (C# AgentTickResult): a view valid until
 * the agent's next tick, root change or destruction; 56 bytes plus 4 pointers. */
typedef struct htn_tick_result {
    int64_t tick_index;
    int32_t task; /* the primitive executed, -1 */
    int32_t status; /* HTN_STATUS_*, -1 when no action ran */
    int32_t trigger; /* HTN_TRIGGER_* when a plan was adopted in the tick, -1 otherwise */
    int32_t aborted_task; /* the primitive whose running action was aborted, -1 */
    int32_t stop_reason; /* HTN_STOP_* when stopped in the tick or already stopped, -1 */
    int32_t waiting_for_planning; /* 1 when waiting for the planning queue */
    int32_t skipped_without_authority; /* 1 when the tick did nothing for lack of authority */
    int32_t planned_count; /* tasks of the adopted plan (C# PlannedTasks) */
    int32_t remaining_count; /* tasks still pending (C# RemainingPlan) */
    int32_t message_length; /* bytes of `message`, 0 when none */
    int32_t reserved;
    const int32_t* planned;
    const int32_t* remaining;
    const char* message; /* UTF-8, not terminated */
    const htn_validation* violation; /* read with htn_validation_violation, _conditions, _keys, _state; NULL */
} htn_tick_result;

/** Payload of HTN_AGENT_EVENT_PLAN_CHANGED (C# PlanChange), valid during the call; 16 bytes plus 4 pointers. The
 * plans are read with the htn_executable_plan functions (htn_executable_plan_copy keeps one). */
typedef struct htn_plan_change {
    int64_t tick_index;
    int32_t trigger; /* HTN_TRIGGER_* */
    int32_t unplanned_count;
    const htn_executable_plan* previous_plan; /* with its cursor where it was cut; empty when there was none */
    const htn_executable_plan* new_plan; /* empty when planning produced no task */
    const htn_validation* violation; /* NULL when none */
    const htn_task_ref* unplanned; /* roots the planner could not plan */
} htn_plan_change;

/** Payload of HTN_QUEUE_EVENT_FRAME_PROCESSED (C# PlanningQueueFrame), 16 bytes. */
typedef struct htn_queue_frame {
    int32_t plans_built;
    int32_t deferred;
    int64_t elapsed_ticks; /* 100 ns ticks */
} htn_queue_frame;

/** A shared fact (C# SharedFact): payload of HTN_CHANNEL_EVENT_FACT_RAISED, valid during the call; 24 bytes plus 2
 * pointers. A String value travels as `text` (its `value.u.i` is not an id). */
typedef struct htn_shared_fact {
    htn_value value;
    int32_t key_length;
    int32_t text_length;
    const char* key; /* UTF-8, not terminated */
    const char* text; /* UTF-8, not terminated; the String value's text */
} htn_shared_fact;

/** Free logic of a constraint. Returns 1 when the constraint holds, 0 when not, a negative value to
 * abort the call with HTN_ERR_CALLBACK. Must only read `state` (through htn_state_get; a change of
 * its version is HTN_ERR_INVALID_OPERATION), must not unwind (catch everything), and receives the
 * `user` pointer given at registration and the `context` given to the plan or evaluation call.
 * `state` is valid only during the call. */
typedef int32_t (*htn_check_fn)(const htn_state* state, void* user, void* context);

/** Free logic of an effect set. Writes `state` through htn_state_set and htn_state_set_string only
 * (so trials undo it), must not open or close trials (HTN_ERR_INVALID_OPERATION), returns 0, or a
 * negative value to abort the call with HTN_ERR_CALLBACK. Must not unwind. `state` is valid only
 * during the call. */
typedef int32_t (*htn_apply_fn)(htn_state* state, void* user, void* context);

/** Free logic of a method score (C# MethodScore). Writes the score to *out_score and returns 0, or a
 * negative value to abort the call with HTN_ERR_CALLBACK. Must only read `state`, must not unwind, and
 * receives the `user` pointer given at registration and the `context` given to the ordering call.
 * `state` is valid only during the call. */
typedef int32_t (*htn_score_fn)(const htn_state* state, void* user, void* context, double* out_score);

/** A method selection strategy written in an engine's language (C# IMethodSelectionStrategy). Called with
 * the `count` feasible methods of compound `compound` at `depth` (method indices of `domain`, in port
 * order), it writes its order to `out_order` (room for `count` entries) and returns the length of its
 * order (entries past `count` are not written; any length other than `count` is an invalid order), or a
 * negative value to abort the call with HTN_ERR_CALLBACK. The core then checks that the order is a
 * permutation of the input (HTN_ERR_METHOD_ORDERING otherwise). Must only read `state`, must not unwind.
 * `domain`, `state` and `feasible` are valid only during the call. */
typedef int32_t (*htn_strategy_fn)(const htn_domain* domain, const htn_state* state, int32_t compound,
                                   const int32_t* feasible, int32_t count, int32_t depth, int32_t* out_order,
                                   void* user, void* context);

/** A planner event handler (htn_planner_subscribe). `payload` is an htn_planning_stats, htn_plan_decision or
 * htn_trace_entry by `kind`, valid only during the call; `user` is the pointer given at subscription and
 * `context` the plan call's. Returns 0, or a negative value to abort the plan call with HTN_ERR_CALLBACK
 * (the value in htn_error.a; the counterpart of a C# handler that throws). Must not unwind. */
typedef int32_t (*htn_event_fn)(int32_t kind, const void* payload, void* user, void* context);

/** An engine action (ABI 8): called with the call, the registration's `user` and the agent's call context.
 * Returns 0, or a negative value to fail the agent call with HTN_ERR_CALLBACK (the counterpart of an action that
 * throws; the value in htn_error.a). A HTN_ACTION_TICK call writes the status to *out_status (any value other than
 * an HTN_STATUS_* is reported as an undefined status). Must not unwind. */
typedef int32_t (*htn_action_fn)(const htn_action_call* call, void* user, void* context, int32_t* out_status);

/** An agent's authority (ABI 8): returns 1 (authority), 0 (none) or a negative value (HTN_ERR_CALLBACK), called
 * with its `user` and the agent's call context. Must not unwind. */
typedef int32_t (*htn_authority_fn)(void* user, void* context);

/** A planning queue's monotonic clock in 100 ns ticks (ABI 8). */
typedef int64_t (*htn_clock_fn)(void* user);

/** The settings of htn_agent_create (C# HtnAgentOptions with immediate full replanning). */
typedef struct htn_agent_options {
    int32_t stall_limit; /* at least 1 (HTN_ARG_STALL_LIMIT) */
    int32_t validate_only_when_changed; /* 1: validate only after a change or an ended action; 0: every tick */
    htn_check_fn goal; /* the goal, evaluated on the blackboard as free logic; NULL for none */
    void* goal_user;
    const char* goal_name; /* the goal's name (NULL: "goal") */
    htn_queue* planning_queue; /* NULL plans immediately; the queue must outlive the agent or be destroyed first */
    htn_authority_fn authority; /* NULL reads the value of htn_agent_set_authority (1 until written) */
    void* authority_user;
} htn_agent_options;

/** Returns HTN_ABI_VERSION of the loaded library. */
HTN_API int32_t htn_abi_version(void);

/* Stable IDs (C# StableId). On HTN_ERR_ARGUMENT the buffer receives the core message instead of the
 * ID, under the same text rule. */
/** Derives a segment from a display name ("Get C" gives "get_c"). */
HTN_API int32_t htn_stable_id_from_name(const char* name, char* buffer, int32_t capacity, int32_t* out_length);
/** Prefixes a task or method ID with a task ID qualifier; *out_argument is HTN_ARG_PREFIX or HTN_ARG_ID
 * on HTN_ERR_ARGUMENT, HTN_ARG_NONE otherwise. */
HTN_API int32_t htn_stable_id_qualify(const char* prefix, const char* id, char* buffer, int32_t capacity,
                                      int32_t* out_length, int32_t* out_argument);

/* Builder (C# DomainBuilder, CompoundBuilder, MethodBuilder, PrimitiveBuilder; single owner). Every
 * call returns HTN_OK or a failure (details in htn_builder_last_error) and changes nothing on failure;
 * after htn_builder_build every call is HTN_ERR_FROZEN. Names are trimmed; a blank one is
 * HTN_ERR_ARGUMENT ("Name must not be blank", htn_error.argument naming the C# parameter). An id
 * argument may be NULL: the ID is then derived from the name when building. Compounds, methods and
 * primitives are numbered from 0 in declaration order; constraint and effect set objects (the C#
 * Constraint and EffectSet instances) from 0 in creation order. */
/** Starts a domain; NULL when `name` is NULL or blank, or out of memory. */
HTN_API htn_builder* htn_builder_create(const char* name, const char* id);
HTN_API void htn_builder_destroy(htn_builder* builder);
/** Interns a key name (any text, the empty one included); the same name gives the same id. */
HTN_API int32_t htn_builder_intern_key(htn_builder* builder, const char* name, int32_t* out_key);
/** Interns a String literal; ids are 0 to N-1 in interning order, the same text gives the same id. */
HTN_API int32_t htn_builder_intern_string(htn_builder* builder, const char* text, int32_t* out_id);
/** Adds a data constraint as a C# ConstraintLibrary adds it, registered for references by name: `count`
 * conditions in evaluation order (none allowed) checked in order (the first failure wins), then the name
 * (trimmed; not blank), then its uniqueness among registered names. Returns its library id, final in
 * the built domain. Nothing is added on failure. */
HTN_API int32_t htn_builder_add_constraint(htn_builder* builder, const char* name, const htn_condition* conditions,
                                           int32_t count, int32_t* out_constraint);
/** Adds a free-logic constraint the same way, evaluated by `check`. `origin` is the source file of a
 * lambda (any path, "" when unknown) or the full type name of a class; `source_line` is the lambda's
 * line (0 when unknown, never negative). */
HTN_API int32_t htn_builder_add_constraint_callback(htn_builder* builder, const char* name, int32_t origin_kind,
                                                    const char* origin, int32_t source_line, htn_check_fn check,
                                                    void* user, int32_t* out_constraint);
/** Adds a data effect set the same way: effects checked in order, then the name, the type, its uniqueness. */
HTN_API int32_t htn_builder_add_effect_set(htn_builder* builder, const char* name, int32_t type,
                                           const htn_effect* effects, int32_t count, int32_t* out_effect_set);
/** Adds a free-logic effect set the same way, applied by `apply`. */
HTN_API int32_t htn_builder_add_effect_set_callback(htn_builder* builder, const char* name, int32_t type,
                                                    int32_t origin_kind, const char* origin, int32_t source_line,
                                                    htn_apply_fn apply, void* user, int32_t* out_effect_set);
/** Creates a data constraint object (C# Constraint.Named): conditions, then the name. Not registered. */
HTN_API int32_t htn_builder_new_constraint(htn_builder* builder, const char* name, const htn_condition* conditions,
                                           int32_t count, int32_t* out_object);
/** Creates a free-logic constraint object (C# Constraint.Custom or Constraint.FromClass). */
HTN_API int32_t htn_builder_new_constraint_callback(htn_builder* builder, const char* name, int32_t origin_kind,
                                                    const char* origin, int32_t source_line, htn_check_fn check,
                                                    void* user, int32_t* out_object);
/** Creates a data effect set object (C# EffectSet.Named). */
HTN_API int32_t htn_builder_new_effect_set(htn_builder* builder, const char* name, int32_t type,
                                           const htn_effect* effects, int32_t count, int32_t* out_object);
/** Creates a free-logic effect set object (C# EffectSet.Custom or EffectSet.FromClass). */
HTN_API int32_t htn_builder_new_effect_set_callback(htn_builder* builder, const char* name, int32_t type,
                                                    int32_t origin_kind, const char* origin, int32_t source_line,
                                                    htn_apply_fn apply, void* user, int32_t* out_object);
/** Registers a constraint object for references by name (C# AddConstraint): an equal definition under a
 * registered name is kept once, a different one is a build problem. Its library id goes to *out_constraint. */
HTN_API int32_t htn_builder_register_constraint(htn_builder* builder, int32_t object, int32_t* out_constraint);
/** Registers an effect set object (C# AddEffectSet). */
HTN_API int32_t htn_builder_register_effect_set(htn_builder* builder, int32_t object, int32_t* out_effect_set);
/** Includes every element of a built domain under qualified IDs and names (C# Include); the same domain
 * twice is a no-op. The domain is copied now and need not outlive the call. */
HTN_API int32_t htn_builder_include(htn_builder* builder, const htn_domain* other);
/** Declares a compound (C# Compound(name, id)). */
HTN_API int32_t htn_builder_compound(htn_builder* builder, const char* name, const char* id, int32_t* out_compound);
/** Tags a compound as a Behavior. */
HTN_API int32_t htn_builder_behavior(htn_builder* builder, int32_t compound);
/** Declares the next method (port) of a compound (C# Method(name, id)). */
HTN_API int32_t htn_builder_method(htn_builder* builder, int32_t compound, const char* name, const char* id,
                                   int32_t* out_method);
/** Adds a method precondition by object, or by constraint name resolved when building. */
HTN_API int32_t htn_builder_condition(htn_builder* builder, int32_t method, int32_t object);
HTN_API int32_t htn_builder_condition_named(htn_builder* builder, int32_t method, const char* constraint_name);
/** Adds a method invariant by object, or by constraint name. */
HTN_API int32_t htn_builder_invariant(htn_builder* builder, int32_t method, int32_t object);
HTN_API int32_t htn_builder_invariant_named(htn_builder* builder, int32_t method, const char* constraint_name);
/** Declares a new primitive as the method's next subtask (C# Action(name, id)). */
HTN_API int32_t htn_builder_action(htn_builder* builder, int32_t method, const char* name, const char* id,
                                   int32_t* out_primitive);
/** Adds a declared or included primitive by name or ID as the next subtask (C# UsePrimitive). */
HTN_API int32_t htn_builder_use_primitive(htn_builder* builder, int32_t method, const char* name_or_id);
/** Adds a call to a declared or included compound by name or ID as the next subtask (C# Call). */
HTN_API int32_t htn_builder_call(htn_builder* builder, int32_t method, const char* compound_name_or_id);
/** Binds a primitive's action ID (C# Do); a second one is HTN_ERR_INVALID_OPERATION. */
HTN_API int32_t htn_builder_do(htn_builder* builder, int32_t primitive, const char* action_id);
/** Adds a primitive precondition by object, or by constraint name. */
HTN_API int32_t htn_builder_primitive_condition(htn_builder* builder, int32_t primitive, int32_t object);
HTN_API int32_t htn_builder_primitive_condition_named(htn_builder* builder, int32_t primitive,
                                                      const char* constraint_name);
/** Adds a primitive effect set by object, or by effect set name. */
HTN_API int32_t htn_builder_effect(htn_builder* builder, int32_t primitive, int32_t object);
HTN_API int32_t htn_builder_effect_named(htn_builder* builder, int32_t primitive, const char* effect_set_name);
/** Builds the domain once (C# Build): HTN_OK with a new domain in *out_domain (destroy it with
 * htn_domain_destroy), or HTN_ERR_DEFINITION with every problem in order (htn_builder_problem_count,
 * htn_builder_problem_utf8; the formatted message in htn_builder_last_error_message). */
HTN_API int32_t htn_builder_build(htn_builder* builder, htn_domain** out_domain);
/** Number of problems of the last build, or an error. */
HTN_API int32_t htn_builder_problem_count(const htn_builder* builder);
/** Copies one problem of the last build ("Compound ID 'attack' is declared twice"). */
HTN_API int32_t htn_builder_problem_utf8(const htn_builder* builder, int32_t index, char* buffer, int32_t capacity,
                                         int32_t* out_length);
HTN_API int32_t htn_builder_last_error(const htn_builder* builder, htn_error* out);
/** Copies the message of the builder's last failure (empty when the core words none). */
HTN_API int32_t htn_builder_last_error_message(const htn_builder* builder, char* buffer, int32_t capacity,
                                               int32_t* out_length);

/* Domain (immutable; every function only reads it). */
HTN_API void htn_domain_destroy(htn_domain* domain);
HTN_API int32_t htn_domain_id_utf8(const htn_domain* domain, char* buffer, int32_t capacity, int32_t* out_length);
HTN_API int32_t htn_domain_name_utf8(const htn_domain* domain, char* buffer, int32_t capacity, int32_t* out_length);
/** Number of interned keys, or an error. */
HTN_API int32_t htn_domain_key_count(const htn_domain* domain);
HTN_API int32_t htn_domain_key_utf8(const htn_domain* domain, int32_t key, char* buffer, int32_t capacity,
                                    int32_t* out_length);
/** Returns 1 and the id of the key named `name`, 0 when there is none. */
HTN_API int32_t htn_domain_find_key(const htn_domain* domain, const char* name, int32_t* out_key);
/** Number of String literals, or an error. */
HTN_API int32_t htn_domain_string_count(const htn_domain* domain);
HTN_API int32_t htn_domain_string_utf8(const htn_domain* domain, int32_t id, char* buffer, int32_t capacity,
                                       int32_t* out_length);

/* Constraint and effect set libraries of a domain. */
/** Number of constraints, or an error. */
HTN_API int32_t htn_domain_constraint_count(const htn_domain* domain);
/** Returns 1 and the id of the constraint named `name` (byte for byte), 0 when there is none. */
HTN_API int32_t htn_domain_find_constraint(const htn_domain* domain, const char* name, int32_t* out_constraint);
/** The id of the constraint named `name`, or HTN_ERR_NOT_FOUND with the core message
 * ("No constraint named '<name>'") in `message`: *out_length is its length, and the text and a
 * terminator are written when capacity > length. Neither the domain nor its last error changes. */
HTN_API int32_t htn_domain_get_constraint(const htn_domain* domain, const char* name, int32_t* out_constraint,
                                          char* message, int32_t capacity, int32_t* out_length);
HTN_API int32_t htn_constraint_info(const htn_domain* domain, int32_t constraint, htn_group_info* out);
/** Copies the constraint's name (trimmed). */
HTN_API int32_t htn_constraint_name_utf8(const htn_domain* domain, int32_t constraint, char* buffer, int32_t capacity,
                                         int32_t* out_length);
/** Copies the text of the free logic's origin ("lambda at Domain.cs:42", "class Game.LowHealth"); empty for data. */
HTN_API int32_t htn_constraint_origin_utf8(const htn_domain* domain, int32_t constraint, char* buffer, int32_t capacity,
                                           int32_t* out_length);
HTN_API int32_t htn_constraint_condition(const htn_domain* domain, int32_t constraint, int32_t index,
                                         htn_condition* out);
/** Copies the text of a condition ("Ammo > 0"; String values in double quotes). */
HTN_API int32_t htn_constraint_condition_text_utf8(const htn_domain* domain, int32_t constraint, int32_t index,
                                                   char* buffer, int32_t capacity, int32_t* out_length);
/** Number of effect sets, or an error. */
HTN_API int32_t htn_domain_effect_set_count(const htn_domain* domain);
/** As htn_domain_find_constraint and htn_domain_get_constraint, for effect sets. */
HTN_API int32_t htn_domain_find_effect_set(const htn_domain* domain, const char* name, int32_t* out_effect_set);
HTN_API int32_t htn_domain_get_effect_set(const htn_domain* domain, const char* name, int32_t* out_effect_set,
                                          char* message, int32_t capacity, int32_t* out_length);
HTN_API int32_t htn_effect_set_info(const htn_domain* domain, int32_t effect_set, htn_group_info* out);
HTN_API int32_t htn_effect_set_name_utf8(const htn_domain* domain, int32_t effect_set, char* buffer, int32_t capacity,
                                         int32_t* out_length);
HTN_API int32_t htn_effect_set_origin_utf8(const htn_domain* domain, int32_t effect_set, char* buffer, int32_t capacity,
                                           int32_t* out_length);
HTN_API int32_t htn_effect_set_effect(const htn_domain* domain, int32_t effect_set, int32_t index, htn_effect* out);
/** Copies the text of an effect ("Ammo - 1 (default 10)", "not WeaponReady"). */
HTN_API int32_t htn_effect_set_effect_text_utf8(const htn_domain* domain, int32_t effect_set, int32_t index,
                                                char* buffer, int32_t capacity, int32_t* out_length);

/* Tasks of a domain (C# Domain.Compounds, Primitives, Methods): compounds declared first then reached,
 * primitives in discovery order, methods compound by compound in port order. */
HTN_API int32_t htn_domain_compound_count(const htn_domain* domain);
HTN_API int32_t htn_domain_primitive_count(const htn_domain* domain);
HTN_API int32_t htn_domain_method_count(const htn_domain* domain);
/** Return 1 and the index of the compound, primitive or method with this ID (ordinal), 0 when there is none. */
HTN_API int32_t htn_domain_find_compound(const htn_domain* domain, const char* id, int32_t* out_compound);
HTN_API int32_t htn_domain_find_primitive(const htn_domain* domain, const char* id, int32_t* out_primitive);
HTN_API int32_t htn_domain_find_method(const htn_domain* domain, const char* id, int32_t* out_method);
HTN_API int32_t htn_compound_info(const htn_domain* domain, int32_t compound, htn_compound_summary* out);
HTN_API int32_t htn_compound_id_utf8(const htn_domain* domain, int32_t compound, char* buffer, int32_t capacity,
                                     int32_t* out_length);
HTN_API int32_t htn_compound_name_utf8(const htn_domain* domain, int32_t compound, char* buffer, int32_t capacity,
                                       int32_t* out_length);
/** The index of the compound's method at port `index`. */
HTN_API int32_t htn_compound_method(const htn_domain* domain, int32_t compound, int32_t index, int32_t* out_method);
HTN_API int32_t htn_method_info(const htn_domain* domain, int32_t method, htn_method_summary* out);
HTN_API int32_t htn_method_id_utf8(const htn_domain* domain, int32_t method, char* buffer, int32_t capacity,
                                   int32_t* out_length);
HTN_API int32_t htn_method_name_utf8(const htn_domain* domain, int32_t method, char* buffer, int32_t capacity,
                                     int32_t* out_length);
/** The constraint id of a method's precondition or invariant at `index`. */
HTN_API int32_t htn_method_precondition(const htn_domain* domain, int32_t method, int32_t index,
                                        int32_t* out_constraint);
HTN_API int32_t htn_method_invariant(const htn_domain* domain, int32_t method, int32_t index, int32_t* out_constraint);
/** The method's subtask at port `index`. */
HTN_API int32_t htn_method_subtask(const htn_domain* domain, int32_t method, int32_t index, htn_task_ref* out);
HTN_API int32_t htn_primitive_info(const htn_domain* domain, int32_t primitive, htn_primitive_summary* out);
HTN_API int32_t htn_primitive_id_utf8(const htn_domain* domain, int32_t primitive, char* buffer, int32_t capacity,
                                      int32_t* out_length);
HTN_API int32_t htn_primitive_name_utf8(const htn_domain* domain, int32_t primitive, char* buffer, int32_t capacity,
                                        int32_t* out_length);
/** Copies the primitive's action ID (empty when none is bound). */
HTN_API int32_t htn_primitive_action_id_utf8(const htn_domain* domain, int32_t primitive, char* buffer,
                                             int32_t capacity, int32_t* out_length);
HTN_API int32_t htn_primitive_precondition(const htn_domain* domain, int32_t primitive, int32_t index,
                                           int32_t* out_constraint);
HTN_API int32_t htn_primitive_effect_set(const htn_domain* domain, int32_t primitive, int32_t index,
                                         int32_t* out_effect_set);

/* Validation (C# DomainValidator and ValidationReport; a report has a single owner). */
/** Validates the domain with the built-in rules in order. `action_ids` is the action catalog: `count`
 * registered action IDs, each NUL-terminated, back to back; NULL for no catalog (the unregistered-action
 * rule is then skipped). The report, ordered by severity, goes to *out_report. */
HTN_API int32_t htn_domain_validate(const htn_domain* domain, const char* action_ids, int32_t count,
                                    htn_report** out_report);
HTN_API void htn_report_destroy(htn_report* report);
/** Number of issues, or an error. */
HTN_API int32_t htn_report_count(const htn_report* report);
HTN_API int32_t htn_report_issue(const htn_report* report, int32_t index, htn_issue* out);
/** Copies an issue's code ("unguarded-recursion"), element ID and message. */
HTN_API int32_t htn_report_code_utf8(const htn_report* report, int32_t index, char* buffer, int32_t capacity,
                                     int32_t* out_length);
HTN_API int32_t htn_report_element_id_utf8(const htn_report* report, int32_t index, char* buffer, int32_t capacity,
                                           int32_t* out_length);
HTN_API int32_t htn_report_message_utf8(const htn_report* report, int32_t index, char* buffer, int32_t capacity,
                                        int32_t* out_length);

/* World state (single owner). */
HTN_API htn_state* htn_state_create(const htn_domain* domain);
HTN_API void htn_state_destroy(htn_state* state);
/** Returns an independent copy of `state`: same values and strings, no open trial, version 0. */
HTN_API htn_state* htn_state_copy(const htn_state* state);
/** Writes a value; the only way to change a state. A String needs a valid id for this state. */
HTN_API int32_t htn_state_set(htn_state* state, int32_t key, const htn_value* value);
/** Writes the String `text` (interned as htn_state_intern_string does). */
HTN_API int32_t htn_state_set_string(htn_state* state, int32_t key, const char* text);
/** Returns 1 and writes `out` when the key has a value, 0 when it is missing, or an error. */
HTN_API int32_t htn_state_get(const htn_state* state, int32_t key, htn_value* out);
/** Returns 1 and the id of the key named `name` in the state's domain, 0 when there is none (free logic
 * that looks keys up by name works in any domain that includes its own). */
HTN_API int32_t htn_state_find_key(const htn_state* state, const char* name, int32_t* out_key);
/** Number of keys present, or an error. */
HTN_API int32_t htn_state_count(const htn_state* state);
/** Counter incremented by every write and by every rollback that undid a write. */
HTN_API int32_t htn_state_version(const htn_state* state, int64_t* out_version);
/** The id of `text`: the domain's literal when there is one, else from the state's own pool. */
HTN_API int32_t htn_state_intern_string(htn_state* state, const char* text, int32_t* out_id);
/** Copies the text of a String id of this state. */
HTN_API int32_t htn_state_string_utf8(const htn_state* state, int32_t id, char* buffer, int32_t capacity,
                                      int32_t* out_length);
/** Opens a nested trial; its id (never 0, never reused by this state) goes to *out_trial. */
HTN_API int32_t htn_state_begin_trial(htn_state* state, int64_t* out_trial);
/** Keeps the writes of an open trial when it closes; HTN_ERR_INVALID_OPERATION when it is not open. */
HTN_API int32_t htn_state_commit_trial(htn_state* state, int64_t trial);
/** Closes a trial, rolling it back unless committed; no-op when closed; HTN_ERR_INVALID_OPERATION
 * when a later trial is still open (nothing changes). */
HTN_API int32_t htn_state_close_trial(htn_state* state, int64_t trial);
/** Returns 1 when the trial is open, 0 when not, or an error. */
HTN_API int32_t htn_state_trial_open(const htn_state* state, int64_t trial);
/** Number of open trials, or an error. */
HTN_API int32_t htn_state_trial_depth(const htn_state* state);
/** Evaluates `current op expected` with the spec's comparison rules; *out_result is 1 or 0. String
 * ids must be valid for `state`, whose last error holds a failure. */
HTN_API int32_t htn_state_compare(htn_state* state, const htn_value* current, int32_t op, const htn_value* expected,
                                  int32_t* out_result);
/** Applies effect operator `op` with `operand` to `current` with the spec's arithmetic rules. */
HTN_API int32_t htn_state_apply(htn_state* state, const htn_value* current, int32_t op, const htn_value* operand,
                                htn_value* out);
/** Copies the text of a value as the C# core prints it (WorldValue.ToString). */
HTN_API int32_t htn_state_value_text_utf8(const htn_state* state, const htn_value* value, char* buffer,
                                          int32_t capacity, int32_t* out_length);
/** Copies the text of the state, "WorldState(key: value, ...)" with keys in ordinal order. */
HTN_API int32_t htn_state_text_utf8(const htn_state* state, char* buffer, int32_t capacity, int32_t* out_length);
HTN_API int32_t htn_state_last_error(const htn_state* state, htn_error* out);
/** Copies the message of the state's last failure. */
HTN_API int32_t htn_state_last_error_message(const htn_state* state, char* buffer, int32_t capacity,
                                             int32_t* out_length);

/* Constraints and effect sets on a state of the domain; failures land in the state's last error
 * (htn_error.group names the constraint or effect set) and `context` reaches every callback. */
/** *out_result is 1 when every constraint holds (in order, stopping at the first failure; 1 for none). */
HTN_API int32_t htn_constraints_satisfied(const htn_domain* domain, htn_state* state, const int32_t* constraints,
                                          int32_t count, void* context, int32_t* out_result);
/** Every failing condition (and failing free-logic constraint), in declaration order, without
 * short-circuit. *out_count is always the full count; HTN_ERR_CAPACITY when `capacity` is smaller
 * (the constraints were evaluated; a buffer of the total condition count, one per free-logic
 * constraint, always suffices). */
HTN_API int32_t htn_constraints_find_unsatisfied(const htn_domain* domain, htn_state* state, const int32_t* constraints,
                                                 int32_t count, void* context, htn_unsatisfied* out, int32_t capacity,
                                                 int32_t* out_count);
/** The keys of the failing conditions, distinct, in order of first appearance (free logic adds none). */
HTN_API int32_t htn_constraints_find_unsatisfied_keys(const htn_domain* domain, htn_state* state,
                                                      const int32_t* constraints, int32_t count, void* context,
                                                      int32_t* out_keys, int32_t capacity, int32_t* out_count);
/** Copies the text of a report entry made on `state` ("Has Ammo: Ammo > 0 (actual 0)"). */
HTN_API int32_t htn_unsatisfied_text_utf8(const htn_domain* domain, const htn_state* state,
                                          const htn_unsatisfied* entry, char* buffer, int32_t capacity,
                                          int32_t* out_length);
/** Applies an effect set's effects in order (not atomic: earlier effects stay written on failure). */
HTN_API int32_t htn_effect_set_apply(const htn_domain* domain, htn_state* state, int32_t effect_set, void* context);

/* Planning (single owner). */
/** A planner of `domain` ordering methods with `strategy` (depth-first when NULL; it must outlive the planner
 * and serve one plan call at a time); max_depth is in [1, 1024]. NULL for a NULL domain, a depth outside the
 * range, or when out of memory. */
HTN_API htn_planner* htn_planner_create(const htn_domain* domain, htn_strategy* strategy, int32_t max_depth);
HTN_API void htn_planner_destroy(htn_planner* planner);
/** Plans `roots` in order from a copy of `state`; HTN_OK when every root planned, HTN_NO_PLAN
 * when one failed (the result keeps the planned prefix), or an error (the result is then empty): a
 * condition, effect, free logic, score or strategy failure, HTN_ERR_METHOD_ORDERING,
 * HTN_ERR_UNKNOWN_TASK_TYPE (htn_planner_planned_roots is the root's position), HTN_ERR_CALLBACK from an
 * event handler, or HTN_ERR_REENTRANT. Strategy failures land in the planner's last error. */
HTN_API int32_t htn_plan(htn_planner* planner, const htn_state* state, const htn_task_ref* roots, int32_t root_count,
                         void* context);
/** Copies the last plan's primitive indices; *out_count is always the full count, HTN_ERR_CAPACITY when
 * `capacity` is smaller. */
HTN_API int32_t htn_planner_tasks(const htn_planner* planner, int32_t* out, int32_t capacity, int32_t* out_count);
HTN_API int32_t htn_planner_records(const htn_planner* planner, htn_record* out, int32_t capacity, int32_t* out_count);
/** Copies the candidate pool of the last plan's records, as htn_planner_tasks. */
HTN_API int32_t htn_planner_candidates(const htn_planner* planner, int32_t* out, int32_t capacity, int32_t* out_count);
/** Number of roots the last htn_plan planned (after an error, the position of the root it failed in), or an
 * error. */
HTN_API int32_t htn_planner_planned_roots(const htn_planner* planner);
/** The simulated state after the last htn_plan, read-only, valid until the next plan call or the planner's
 * destruction; NULL for a NULL planner. */
HTN_API const htn_state* htn_planner_state(const htn_planner* planner);
/** Subscribes `fn` to a planner event (HTN_EVENT_*); *out_subscription receives its id (never 0). Handlers
 * run in subscription order; the planner reads whether an event has subscribers at the start of each plan
 * call, and builds a payload only then. HTN_ERR_ARGUMENT for a NULL function or an unknown kind. */
HTN_API int32_t htn_planner_subscribe(htn_planner* planner, int32_t event_kind, htn_event_fn fn, void* user,
                                      int64_t* out_subscription);
/** Removes a subscription; a no-op for an id that is already gone. Safe during a plan call (the current
 * invocation is unaffected). */
HTN_API int32_t htn_planner_unsubscribe(htn_planner* planner, int64_t subscription);
HTN_API int32_t htn_planner_last_error(const htn_planner* planner, htn_error* out);
/** Copies the message of the planner's last failure (empty when the core words none). */
HTN_API int32_t htn_planner_last_error_message(const htn_planner* planner, char* buffer, int32_t capacity,
                                               int32_t* out_length);

/* Executable plans (C# ExecutablePlan, #19; single owner). A handle holds one plan value: its tasks, records and
 * candidate pool (shared with its copies, never copied by them) and its cursor, which htn_executable_plan_start_current
 * and htn_executable_plan_advance move. Failures land in the handle's last error. */
/** The empty plan of `domain` (no tasks, complete); NULL for a NULL domain or when out of memory. */
HTN_API htn_executable_plan* htn_executable_plan_create(const htn_domain* domain);
/** An independent handle on the same plan value (the tasks and records are shared, not copied); NULL for NULL. */
HTN_API htn_executable_plan* htn_executable_plan_copy(const htn_executable_plan* plan);
HTN_API void htn_executable_plan_destroy(htn_executable_plan* plan);
/** Replaces the plan with `tasks` (primitive indices) and `records` (absolute spans, candidates in `candidates`)
 * at cursor 0, not started. HTN_ERR_ARGUMENT for an index outside the domain, a candidate slice outside the pool,
 * a record's range (the C# MethodDecomposition messages) or a record ending beyond the tasks
 * (HTN_ARG_DECOMPOSITIONS, "Decomposition of method '<id>' spans [<start>,<end>) outside a plan of <count>
 * tasks."); the plan is then unchanged. */
HTN_API int32_t htn_executable_plan_assign(htn_executable_plan* plan, const int32_t* tasks, int32_t task_count,
                                           const htn_record* records, int32_t record_count, const int32_t* candidates,
                                           int32_t candidate_count);
/** Replaces the plan with the last plan of `planner` (C# ExecutablePlan.FromResult): its tasks, records and candidate
 * pool, at cursor 0. HTN_ERR_ARGUMENT for a planner of another domain. */
HTN_API int32_t htn_executable_plan_assign_planner(htn_executable_plan* plan, const htn_planner* planner);
/** Marks the current task executed: the cursor moves by one and the next task is not started (C# Advance).
 * HTN_ERR_INVALID_OPERATION ("The plan has no current task.") when the plan is complete. */
HTN_API int32_t htn_executable_plan_advance(htn_executable_plan* plan);
/** Marks the current task running (C# StartCurrent); the cursor stays. HTN_ERR_INVALID_OPERATION as advance. */
HTN_API int32_t htn_executable_plan_start_current(htn_executable_plan* plan);
/** Copies the plan's shape and cursor. */
HTN_API int32_t htn_executable_plan_cursor(const htn_executable_plan* plan, htn_plan_cursor* out);
/** Copies every task of the plan (primitive indices, executed ones included); *out_count is always the full count,
 * HTN_ERR_CAPACITY when `capacity` is smaller. */
HTN_API int32_t htn_executable_plan_tasks(const htn_executable_plan* plan, int32_t* out, int32_t capacity,
                                          int32_t* out_count);
/** Copies the records with their absolute spans, as htn_executable_plan_tasks. */
HTN_API int32_t htn_executable_plan_records(const htn_executable_plan* plan, htn_record* out, int32_t capacity,
                                            int32_t* out_count);
/** Copies the candidate pool the records index, as htn_executable_plan_tasks. */
HTN_API int32_t htn_executable_plan_candidates(const htn_executable_plan* plan, int32_t* out, int32_t capacity,
                                               int32_t* out_count);
/** Copies the records still relevant to the remaining tasks (C# RemainingDecompositions): spans rebased on the
 * cursor, candidates as in the plan's pool, and in `out_opened` 1 for an opened record, 0 otherwise (both buffers of
 * `capacity` entries), as htn_executable_plan_tasks. */
HTN_API int32_t htn_executable_plan_remaining_records(const htn_executable_plan* plan, htn_record* out,
                                                      int32_t* out_opened, int32_t capacity, int32_t* out_count);
/** *out_opened is 1 when execution entered the span of `record` (absolute indices; C# IsOpened), 0 otherwise. */
HTN_API int32_t htn_executable_plan_is_opened(const htn_executable_plan* plan, const htn_record* record,
                                              int32_t* out_opened);
HTN_API int32_t htn_executable_plan_last_error(const htn_executable_plan* plan, htn_error* out);
/** Copies the message of the plan handle's last failure. */
HTN_API int32_t htn_executable_plan_last_error_message(const htn_executable_plan* plan, char* buffer, int32_t capacity,
                                                       int32_t* out_length);

/* Plan validation (C# PlanValidator, PlanValidation and PlanViolation, #20; single owner). A validation handle holds
 * the outcome of its last validation and the buffers it reuses (the simulated state, the records, the report), so a
 * warm validation allocates nothing; the validator itself is stateless, so any number of handles validate at once.
 * Failures land in the handle's last error; after a failure the handle holds no violation. */
/** A validation of states of `domain`; NULL for a NULL domain or when out of memory. */
HTN_API htn_validation* htn_validation_create(const htn_domain* domain);
HTN_API void htn_validation_destroy(htn_validation* validation);
/** Validates the remaining tasks and records of `plan` (a plan of the validation's domain) from a copy of `state`,
 * which is never written. HTN_OK whether or not the plan is valid (htn_validation_violation tells), or an error: a
 * condition, effect or free-logic failure (htn_error.element the primitive or method), HTN_ERR_ARGUMENT for a plan or
 * state of another domain. `context` reaches every callback. */
HTN_API int32_t htn_validate_plan(htn_validation* validation, const htn_executable_plan* plan, const htn_state* state,
                                  void* context);
/** Validates `tasks` (primitive indices) and `records` rebased on them, with their opened flags in `opened` (1 or 0,
 * one per record; candidates are ignored), as htn_validate_plan. A record ending beyond the tasks is HTN_ERR_ARGUMENT
 * (HTN_ARG_REMAINING_DECOMPOSITIONS, "Decomposition of method '<id>' spans [<start>,<end>) outside a remaining plan
 * of <count> tasks."). */
HTN_API int32_t htn_validate_remaining(htn_validation* validation, const int32_t* tasks, int32_t task_count,
                                       const htn_record* records, const int32_t* opened, int32_t record_count,
                                       const htn_state* state, void* context);
/** Returns 1 and writes the violation of the last validation, 0 when it found none, or an error. */
HTN_API int32_t htn_validation_violation(const htn_validation* validation, htn_violation* out);
/** Copies the failed conditions of the last violation in check order (String actuals are ids of
 * htn_validation_state), as htn_executable_plan_tasks. */
HTN_API int32_t htn_validation_conditions(const htn_validation* validation, htn_unsatisfied* out, int32_t capacity,
                                          int32_t* out_count);
/** Copies the distinct keys of the failed conditions in order of first appearance, as htn_executable_plan_tasks. */
HTN_API int32_t htn_validation_keys(const htn_validation* validation, int32_t* out, int32_t capacity,
                                    int32_t* out_count);
/** The simulated state reaching the last violation (C# StateBeforeViolation), read-only, valid until the next
 * validation or the handle's destruction (copy it with htn_state_copy); NULL for a NULL handle. */
HTN_API const htn_state* htn_validation_state(const htn_validation* validation);
HTN_API int32_t htn_validation_last_error(const htn_validation* validation, htn_error* out);
/** Copies the message of the validation's last failure. */
HTN_API int32_t htn_validation_last_error_message(const htn_validation* validation, char* buffer, int32_t capacity,
                                                  int32_t* out_length);

/* Method selection strategies (C# IMethodSelectionStrategy, #15 and #17; single owner). A strategy is
 * not bound to a domain: htn_strategy_order names the domain of each call. Its last error, and the last
 * draws or scores, belong to the handle. Every create function returns NULL when out of memory. */
/** Port order (C# DepthFirstStrategy). */
HTN_API htn_strategy* htn_strategy_create_depth_first(void);
/** One draw per method from .NET's seeded System.Random (`new Random(seed)`), sorted ascending, ties in port
 * order (C# RandomStrategy): the same orders as the C# core for the same seed. */
HTN_API htn_strategy* htn_strategy_create_random(int32_t seed);
/** Scores declared per method ID (C# DeclaredHeuristicStrategy), none yet; add them before ordering. */
HTN_API htn_strategy* htn_strategy_create_declared_heuristic(void);
/** Declares a constant score (C# MethodScores.Constant). HTN_ERR_ARGUMENT (HTN_ARG_SCORES) for an ID that
 * already has a score, or a strategy that is not a declared heuristic (HTN_ARG_NONE). */
HTN_API int32_t htn_heuristic_add_constant(htn_strategy* strategy, const char* method_id, double value);
/** Declares a score reading a numeric key (C# MethodScores.FromKey); a blank key is HTN_ERR_ARGUMENT
 * (HTN_ARG_SCORE_KEY, "The score key must not be blank"). */
HTN_API int32_t htn_heuristic_add_key(htn_strategy* strategy, const char* method_id, const char* key);
/** Declares a score computed by `score` (a C# MethodScore delegate); a NULL function is HTN_ERR_ARGUMENT
 * (HTN_ARG_SCORES, "Score of method '<id>' is null."). */
HTN_API int32_t htn_heuristic_add_callback(htn_strategy* strategy, const char* method_id, htn_score_fn score,
                                           void* user);
/** Number of declared scores of a declared heuristic, or an error. */
HTN_API int32_t htn_heuristic_scored_count(const htn_strategy* strategy);
/** Copies the method ID of the declared score at `index` (declaration order). */
HTN_API int32_t htn_heuristic_scored_id_utf8(const htn_strategy* strategy, int32_t index, char* buffer,
                                             int32_t capacity, int32_t* out_length);
/** The declared IDs that name no method of `domain`, in ordinal order (C# FindUnknownMethodIds): each
 * NUL-terminated, back to back. *out_count is the number of IDs and *out_length the byte count with every
 * terminator; nothing is written and HTN_ERR_CAPACITY is returned when `capacity` is smaller. */
HTN_API int32_t htn_heuristic_find_unknown_method_ids(const htn_strategy* strategy, const htn_domain* domain,
                                                      char* buffer, int32_t capacity, int32_t* out_length,
                                                      int32_t* out_count);
/** A strategy written in an engine's language, called through `order` with `user`; `name` (the C# type
 * name) is shown in the method-ordering message. NULL when `order` or `name` is NULL. */
HTN_API htn_strategy* htn_strategy_create_callback(const char* name, htn_strategy_fn order, void* user);
HTN_API void htn_strategy_destroy(htn_strategy* strategy);
/** Orders the `count` feasible methods (method indices of `domain`, port order) of compound `compound` at
 * `depth` on `state` (a state of `domain`, never written) into `out_order` (room for `count` entries);
 * `context` reaches every callback. HTN_OK, or an error (details in htn_strategy_last_error): a score's
 * HTN_ERR_MISSING_KEY, HTN_ERR_TYPE or HTN_ERR_CALLBACK (htn_error.element the method), a NaN score
 * (HTN_ERR_INVALID_OPERATION), a callback strategy's HTN_ERR_CALLBACK or HTN_ERR_METHOD_ORDERING
 * (htn_error.element the compound). The planner calls strategies itself from #65 on. */
HTN_API int32_t htn_strategy_order(htn_strategy* strategy, const htn_domain* domain, const htn_state* state,
                                   int32_t compound, const int32_t* feasible, int32_t count, int32_t depth,
                                   void* context, int32_t* out_order);
/** Copies the draws of a random strategy's last call, one per method in input order (diagnostics);
 * *out_count is always the full count, HTN_ERR_CAPACITY when `capacity` is smaller; HTN_ERR_ARGUMENT for
 * another kind of strategy. */
HTN_API int32_t htn_strategy_last_draws(const htn_strategy* strategy, double* out, int32_t capacity,
                                        int32_t* out_count);
/** Copies the scores of a declared heuristic's last call, one per method in returned order (diagnostics;
 * none after a failed call), as htn_strategy_last_draws. */
HTN_API int32_t htn_strategy_last_scores(const htn_strategy* strategy, double* out, int32_t capacity,
                                         int32_t* out_count);
HTN_API int32_t htn_strategy_last_error(const htn_strategy* strategy, htn_error* out);
/** Copies the message of the strategy's last failure (empty when the core words none). */
HTN_API int32_t htn_strategy_last_error_message(const htn_strategy* strategy, char* buffer, int32_t capacity,
                                                int32_t* out_length);

/* Planning cost (C# PlanningCostRecorder, PlanningCost; single owner). A recorder sums the plan-built and
 * plan-decided events of the planners it is attached to; destroying it detaches it everywhere. */
HTN_API htn_cost_recorder* htn_cost_recorder_create(void);
HTN_API void htn_cost_recorder_destroy(htn_cost_recorder* recorder);
/** Attaches the recorder to `planner`; *out_attachment receives an id (never 0) for htn_cost_recorder_detach.
 * The planner may be destroyed first. */
HTN_API int32_t htn_cost_recorder_attach(htn_cost_recorder* recorder, htn_planner* planner, int64_t* out_attachment);
/** Removes both subscriptions of an attachment; a no-op for an id that is already gone. */
HTN_API int32_t htn_cost_recorder_detach(htn_cost_recorder* recorder, int64_t attachment);
/** Forgets everything recorded (attachments stay). */
HTN_API int32_t htn_cost_recorder_reset(htn_cost_recorder* recorder);
/** Copies the cost summed so far. */
HTN_API int32_t htn_cost_recorder_snapshot(const htn_cost_recorder* recorder, htn_planning_cost* out);
/** Copies the C# core's text of a cost ("Planning: 3 plans (2 replans), 4 of 7 feasible methods tried, ...");
 * `replans` is derived from plans_built, not read. */
HTN_API int32_t htn_planning_cost_text_utf8(const htn_planning_cost* cost, char* buffer, int32_t capacity,
                                            int32_t* out_length);

/* Actions (ABI 8; C# ActionRegistry): one callback per action ID; shared read-only by agents once filled. */
HTN_API htn_actions* htn_actions_create(void);
HTN_API void htn_actions_destroy(htn_actions* actions);
/** Registers `fn` under `action_id`; *out_index receives its index. HTN_ERR_ARGUMENT for a NULL function (no
 * message) or a malformed ID (HTN_ARG_ACTION_ID, "Action id '<id>' must match <pattern>."), HTN_ERR_INVALID_OPERATION
 * for a repeated one ("Action id '<id>' is already registered."); details in htn_actions_last_error. */
HTN_API int32_t htn_actions_add(htn_actions* actions, const char* action_id, htn_action_fn fn, void* user,
                                int32_t* out_index);
/** Number of registered IDs, or an error. */
HTN_API int32_t htn_actions_count(const htn_actions* actions);
/** The index of `action_id`, -1 when it is not registered, or an error below -1. */
HTN_API int32_t htn_actions_find(const htn_actions* actions, const char* action_id);
HTN_API int32_t htn_actions_last_error(const htn_actions* actions, htn_error* out);
HTN_API int32_t htn_actions_last_error_message(const htn_actions* actions, char* buffer, int32_t capacity,
                                               int32_t* out_length);

/* Agents (ABI 8; C# HtnAgent with immediate full replanning, single owner). An agent plans with `planner` (one agent
 * per planner), runs the actions of `actions` and reads and writes `blackboard` (a state of the planner's domain);
 * all three outlive it. Every callback receives the agent's call context. Failures land in the agent's last error. */
/** Creates an agent copying `roots`; *out_agent receives it, NULL on failure. On failure *out_error (when not NULL)
 * receives the details and `message` (capacity bytes, the text rule; NULL with capacity 0 to skip) the core message:
 * HTN_ERR_ARGUMENT for a stall limit below 1 (HTN_ARG_STALL_LIMIT, "Stall limit must be at least 1, got <value>.")
 * or a root, blackboard or planner of another domain; HTN_ERR_INVALID_OPERATION ("Primitive tasks [<ids>] have no
 * action or use action ids that are not registered: [<action ids>].") when a primitive reachable from the roots has
 * no registered action. */
HTN_API int32_t htn_agent_create(const char* id, htn_planner* planner, const htn_actions* actions,
                                 htn_state* blackboard, const htn_task_ref* roots, int32_t root_count,
                                 const htn_agent_options* options, void* context, htn_agent** out_agent,
                                 htn_error* out_error, char* message, int32_t capacity, int32_t* out_length);
/** Disposes the agent (an abort error is dropped), leaves its queue, releases its subscriptions and frees it. */
HTN_API void htn_agent_destroy(htn_agent* agent);
/** Aborts the running action, empties the plan, leaves the queue and releases the listeners (C# Dispose). An abort
 * error is returned and leaves the agent undisposed; a second call does nothing. */
HTN_API int32_t htn_agent_dispose(htn_agent* agent);
/** Runs one tick (C# Tick); the result is read with htn_agent_result. An error leaves the agent as the C# agent is
 * left by the matching exception: planner, validation, goal, effect and free-logic errors, HTN_ERR_CALLBACK from an
 * action, the authority or an event handler (the value in htn_error.a), HTN_ERR_INVALID_OPERATION for an undefined
 * action status ("Action '<id>' returned undefined status <n>.") or after dispose (no message), HTN_ERR_REENTRANT
 * from inside the agent's own tick. */
HTN_API int32_t htn_agent_tick(htn_agent* agent);
/** Copies the view of the last tick's result. */
HTN_API int32_t htn_agent_result(const htn_agent* agent, htn_tick_result* out);
/** Copies what the agent reports about itself. */
HTN_API int32_t htn_agent_get_info(const htn_agent* agent, htn_agent_info* out);
/** Replaces the value of `plan` (a plan handle of the agent's domain) with the agent's current plan. */
HTN_API int32_t htn_agent_plan(const htn_agent* agent, htn_executable_plan* plan);
/** Copies the roots, as htn_planner_tasks. */
HTN_API int32_t htn_agent_roots(const htn_agent* agent, htn_task_ref* out, int32_t capacity, int32_t* out_count);
/** Replaces the roots (the check of htn_agent_create); the next tick aborts the running action and replans. */
HTN_API int32_t htn_agent_set_roots(htn_agent* agent, const htn_task_ref* roots, int32_t root_count);
/** Asks for a replan on the next tick and clears a stop (C# RequestReplan). */
HTN_API int32_t htn_agent_request_replan(htn_agent* agent);
/** Clears a stop; the next tick replans (C# Resume). */
HTN_API int32_t htn_agent_resume(htn_agent* agent);
/** Writes the authority read when the options name no authority function (1 or 0). */
HTN_API int32_t htn_agent_set_authority(htn_agent* agent, int32_t has_authority);
/** Counts a change of the engine's blackboard that the native state cannot hold (a key the domain does not know):
 * the next tick observes a change. */
HTN_API int32_t htn_agent_note_external_change(htn_agent* agent);
/** Writes the facts of `channel` into the blackboard (C# ListenTo): `keys` (key_count NUL-terminated IDs; key_count
 * -1 for every key) filters them; a fact whose key the domain does not know or whose value the blackboard already
 * holds (strict equality) is skipped. *out_listener receives an id (never 0); the channel may be destroyed first. */
HTN_API int32_t htn_agent_listen(htn_agent* agent, htn_channel* channel, const char* const* keys, int32_t key_count,
                                 int64_t* out_listener);
/** Stops one listener; a no-op for an id that is gone. */
HTN_API int32_t htn_agent_stop_listening(htn_agent* agent, int64_t listener);
/** Subscribes `fn` to an agent event (HTN_AGENT_EVENT_*); *out_subscription receives its id (never 0). A handler
 * returning a negative value stops the tick after it (HTN_ERR_CALLBACK, the counterpart of a C# handler that
 * throws). The agent builds a payload only when its event has subscribers. */
HTN_API int32_t htn_agent_subscribe(htn_agent* agent, int32_t event_kind, htn_event_fn fn, void* user,
                                    int64_t* out_subscription);
/** Removes a subscription; a no-op for an id that is gone. */
HTN_API int32_t htn_agent_unsubscribe(htn_agent* agent, int64_t subscription);
HTN_API int32_t htn_agent_last_error(const htn_agent* agent, htn_error* out);
HTN_API int32_t htn_agent_last_error_message(const htn_agent* agent, char* buffer, int32_t capacity,
                                             int32_t* out_length);

/* Shared fact channels (ABI 8; C# SharedFactChannel): one per world, never static. */
HTN_API htn_channel* htn_channel_create(void);
HTN_API void htn_channel_destroy(htn_channel* channel);
/** Publishes a fact to every subscriber in subscription order (listening agents write their blackboards); a String
 * value is given as `text` (`value->u.i` ignored). `context` reaches the subscribers. HTN_ERR_ARGUMENT
 * (HTN_ARG_SHARED_FACT_KEY, "Key must not be blank") for a blank key, HTN_ERR_CALLBACK when a handler returned a
 * negative value (the later subscribers are not called). */
HTN_API int32_t htn_channel_raise(htn_channel* channel, const char* key, const htn_value* value, const char* text,
                                  void* context);
/** Subscribes `fn` to HTN_CHANNEL_EVENT_FACT_RAISED; ids are never 0. */
HTN_API int32_t htn_channel_subscribe(htn_channel* channel, int32_t event_kind, htn_event_fn fn, void* user,
                                      int64_t* out_subscription);
HTN_API int32_t htn_channel_unsubscribe(htn_channel* channel, int64_t subscription);
HTN_API int32_t htn_channel_last_error(const htn_channel* channel, htn_error* out);
HTN_API int32_t htn_channel_last_error_message(const htn_channel* channel, char* buffer, int32_t capacity,
                                               int32_t* out_length);

/* Planning queues (ABI 8; C# PlanningQueue): one per world. */
/** A queue building at most `max_plans_per_frame` (at least 1) plans per frame and stopping after
 * `max_milliseconds_per_frame` (finite, not negative; 0 for no limit) timed by `clock` (NULL for the core's steady
 * clock); NULL for an argument outside those ranges or when out of memory. */
HTN_API htn_queue* htn_queue_create(int32_t max_plans_per_frame, double max_milliseconds_per_frame, htn_clock_fn clock,
                                    void* clock_user);
/** Frees the queue; agents still using it plan immediately from then on. */
HTN_API void htn_queue_destroy(htn_queue* queue);
/** Builds plans for waiting agents in FIFO order within the budget (C# ProcessFrame); *out_built receives the number.
 * A planner or authority error returns it (details in htn_queue_last_error, the agent in htn_queue_failed_agent);
 * HTN_ERR_CALLBACK when a frame handler returned a negative value. */
HTN_API int32_t htn_queue_process_frame(htn_queue* queue, int32_t* out_built);
/** Agents waiting, or an error. */
HTN_API int32_t htn_queue_pending_count(const htn_queue* queue);
/** 1 when `agent` is waiting in the queue, 0 otherwise, or an error. */
HTN_API int32_t htn_queue_is_queued(const htn_queue* queue, const htn_agent* agent);
/** The agent whose planning failed in the last htn_queue_process_frame, or NULL. */
HTN_API htn_agent* htn_queue_failed_agent(const htn_queue* queue);
/** Subscribes `fn` to HTN_QUEUE_EVENT_FRAME_PROCESSED; ids are never 0. */
HTN_API int32_t htn_queue_subscribe(htn_queue* queue, int32_t event_kind, htn_event_fn fn, void* user,
                                    int64_t* out_subscription);
HTN_API int32_t htn_queue_unsubscribe(htn_queue* queue, int64_t subscription);
HTN_API int32_t htn_queue_last_error(const htn_queue* queue, htn_error* out);
HTN_API int32_t htn_queue_last_error_message(const htn_queue* queue, char* buffer, int32_t capacity,
                                             int32_t* out_length);

#ifdef __cplusplus
}
#endif

#endif
