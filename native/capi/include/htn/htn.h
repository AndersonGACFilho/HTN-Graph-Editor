/* C ABI of the HTN native core.
 *
 * Rules: every argument is blittable (integers, doubles, pointers, plain structs passed by
 * pointer); buffers are owned by the caller; every function that can fail returns an
 * int32_t status (HTN_OK, HTN_NO_PLAN or a negative HTN_ERR_* code) and never lets a C++
 * exception escape. Handles are opaque. A domain is built by one owner, frozen by the first
 * htn_state_create or htn_planner_create, and then shared read-only (its query functions never
 * write it). States and planners have a single owner; a domain must outlive them.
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
#define HTN_ABI_VERSION 3

typedef struct htn_domain htn_domain;
typedef struct htn_state htn_state;
typedef struct htn_planner htn_planner;

/** Status codes. */
enum {
    HTN_OK = 0,
    HTN_NO_PLAN = 1,
    HTN_ERR_ARGUMENT = -1,
    HTN_ERR_CAPACITY = -2,
    HTN_ERR_INVALID_ID = -3,
    HTN_ERR_DUPLICATE_ID = -4,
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
    HTN_ERR_NOT_FOUND = -15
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
enum { HTN_ELEMENT_NONE = 0, HTN_ELEMENT_TASK = 1, HTN_ELEMENT_METHOD = 2 };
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
    HTN_ARG_KEY = 9          /* a key id the domain does not know */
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

/** A decomposition record: plan[start, end) came from `method` of `compound` at `depth`. */
typedef struct htn_record {
    int32_t method;
    int32_t compound;
    int32_t start;
    int32_t end;
    int32_t depth;
    int32_t reserved;
} htn_record;

/** Details of the last failure, 64 bytes; fields that do not apply are -1 (ids, kinds) or 0. */
typedef struct htn_error {
    int32_t code;
    int32_t element;      /* task or method id */
    int32_t element_kind; /* HTN_ELEMENT_* */
    int32_t key;
    int32_t op;           /* HTN_COND_* or HTN_EFFECT_* */
    int32_t op_kind;      /* HTN_OP_* */
    int32_t left_kind;    /* operand kinds of HTN_ERR_TYPE */
    int32_t right_kind;
    int32_t group;        /* constraint or effect set id */
    int32_t group_kind;   /* HTN_GROUP_* */
    int32_t argument;     /* HTN_ARG_* of HTN_ERR_ARGUMENT */
    int32_t reserved;
    int64_t a;            /* Int overflow left operand, the code a callback returned, an effect set
                             type, a source line, or the trial depth before a free-logic effect set */
    int64_t b;            /* Int overflow right operand, or the trial depth after it */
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
    int32_t condition;  /* index of the failed condition in the constraint; -1 for free logic */
    int32_t key;        /* key of the failed condition; -1 for free logic */
    int32_t has_actual; /* 1 when the key was present (its value in `actual`), 0 when missing */
    htn_value actual;   /* String ids are those of the evaluated state */
} htn_unsatisfied;

/** Shape of a constraint or effect set, 24 bytes. */
typedef struct htn_group_info {
    int32_t count;       /* conditions or effects; 0 for free logic */
    int32_t opaque;      /* 1 for free logic, 0 for data */
    int32_t type;        /* HTN_EFFECT_TYPE_* of an effect set; 0 for a constraint */
    int32_t origin_kind; /* HTN_LOGIC_* of free logic; -1 for data */
    int32_t source_line; /* line of a lambda; 0 otherwise */
    int32_t reserved;
} htn_group_info;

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

/** Returns HTN_ABI_VERSION of the loaded library. */
HTN_API int32_t htn_abi_version(void);

/* Domain construction (single owner until frozen). */
HTN_API htn_domain* htn_domain_create(void);
HTN_API void htn_domain_destroy(htn_domain* domain);
/** Interns a key name (any text, the empty one included); the same name gives the same id. */
HTN_API int32_t htn_domain_intern_key(htn_domain* domain, const char* name, int32_t* out_key);
/** Interns a String literal; ids are 0 to N-1 in interning order, the same text gives the same id. */
HTN_API int32_t htn_domain_intern_string(htn_domain* domain, const char* text, int32_t* out_id);
HTN_API int32_t htn_domain_add_primitive(htn_domain* domain, const char* id, int32_t* out_task);
HTN_API int32_t htn_domain_add_compound(htn_domain* domain, const char* id, int32_t* out_task);
HTN_API int32_t htn_domain_add_method(htn_domain* domain, int32_t compound, const char* id, int32_t* out_method);
/** Adds a data constraint to the domain's constraint library: `count` conditions in evaluation order
 * (none allowed), checked in order (the first failure wins), then the name (trimmed; not blank),
 * then its uniqueness. Nothing is added on failure. */
HTN_API int32_t htn_domain_add_constraint(htn_domain* domain, const char* name, const htn_condition* conditions,
                                          int32_t count, int32_t* out_constraint);
/** Adds a free-logic constraint evaluated by `check`. `origin` is the source file of a lambda (any
 * path, "" when unknown) or the full type name of a class; `source_line` is the lambda's line (0 when
 * unknown, never negative). */
HTN_API int32_t htn_domain_add_constraint_callback(htn_domain* domain, const char* name, int32_t origin_kind,
                                                   const char* origin, int32_t source_line, htn_check_fn check,
                                                   void* user, int32_t* out_constraint);
/** Adds a data effect set: `count` effects in application order, checked in order, then the name,
 * then the type, then its uniqueness. */
HTN_API int32_t htn_domain_add_effect_set(htn_domain* domain, const char* name, int32_t type, const htn_effect* effects,
                                          int32_t count, int32_t* out_effect_set);
/** Adds a free-logic effect set applied by `apply` (origin as for constraints). */
HTN_API int32_t htn_domain_add_effect_set_callback(htn_domain* domain, const char* name, int32_t type,
                                                   int32_t origin_kind, const char* origin, int32_t source_line,
                                                   htn_apply_fn apply, void* user, int32_t* out_effect_set);
/** Appends a precondition constraint, by reference, to a primitive. */
HTN_API int32_t htn_primitive_add_constraint(htn_domain* domain, int32_t primitive, int32_t constraint);
/** Appends an effect set, by reference, to a primitive; planning applies every set in order. */
HTN_API int32_t htn_primitive_add_effect_set(htn_domain* domain, int32_t primitive, int32_t effect_set);
/** Appends a precondition constraint, by reference, to a method. */
HTN_API int32_t htn_method_add_constraint(htn_domain* domain, int32_t method, int32_t constraint);
HTN_API int32_t htn_method_add_subtask(htn_domain* domain, int32_t method, int32_t task);
HTN_API int32_t htn_domain_last_error(const htn_domain* domain, htn_error* out);
/** Copies the message of the domain's last failure (empty when the core words none). */
HTN_API int32_t htn_domain_last_error_message(const htn_domain* domain, char* buffer, int32_t capacity,
                                              int32_t* out_length);

/* Constraint and effect set libraries (read-only; safe on a frozen, shared domain). */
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

/* World state (single owner). Creating a state freezes the domain. */
HTN_API htn_state* htn_state_create(htn_domain* domain);
HTN_API void htn_state_destroy(htn_state* state);
/** Returns an independent copy of `state`: same values and strings, no open trial, version 0. */
HTN_API htn_state* htn_state_copy(const htn_state* state);
/** Writes a value; the only way to change a state. A String needs a valid id for this state. */
HTN_API int32_t htn_state_set(htn_state* state, int32_t key, const htn_value* value);
/** Writes the String `text` (interned as htn_state_intern_string does). */
HTN_API int32_t htn_state_set_string(htn_state* state, int32_t key, const char* text);
/** Returns 1 and writes `out` when the key has a value, 0 when it is missing, or an error. */
HTN_API int32_t htn_state_get(const htn_state* state, int32_t key, htn_value* out);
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

/* Planning (single owner). Creating a planner freezes the domain; max_depth is in [1, 1024]. */
HTN_API htn_planner* htn_planner_create(htn_domain* domain, int32_t max_depth);
HTN_API void htn_planner_destroy(htn_planner* planner);
/** Plans `roots` in order from a copy of `state`; HTN_OK when every root planned, HTN_NO_PLAN
 * when one failed (the result keeps the planned prefix), or an error. */
HTN_API int32_t htn_plan(htn_planner* planner, const htn_state* state, const int32_t* roots, int32_t root_count,
                         void* context);
/** Copies the last plan's task ids; *out_count is always the full count, HTN_ERR_CAPACITY when
 * `capacity` is smaller. */
HTN_API int32_t htn_planner_tasks(const htn_planner* planner, int32_t* out, int32_t capacity, int32_t* out_count);
HTN_API int32_t htn_planner_records(const htn_planner* planner, htn_record* out, int32_t capacity, int32_t* out_count);
/** Number of roots the last htn_plan planned, or an error. */
HTN_API int32_t htn_planner_planned_roots(const htn_planner* planner);
HTN_API int32_t htn_planner_last_error(const htn_planner* planner, htn_error* out);
/** Copies the message of the planner's last failure (empty when the core words none). */
HTN_API int32_t htn_planner_last_error_message(const htn_planner* planner, char* buffer, int32_t capacity,
                                               int32_t* out_length);

#ifdef __cplusplus
}
#endif

#endif
