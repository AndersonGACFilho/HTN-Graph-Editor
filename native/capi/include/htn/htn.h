/* C ABI of the HTN native core.
 *
 * Rules: every argument is blittable (integers, doubles, pointers, plain structs passed by
 * pointer); buffers are owned by the caller; every function that can fail returns an
 * int32_t status (HTN_OK, HTN_NO_PLAN or a negative HTN_ERR_* code) and never lets a C++
 * exception escape. Handles are opaque. A domain is built by one owner, frozen by the first
 * htn_state_create or htn_planner_create, and then shared read-only. States and planners
 * have a single owner; a domain must outlive them.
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
#define HTN_ABI_VERSION 2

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
    HTN_ERR_INVALID_OPERATION = -14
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

/** What htn_error.element and htn_error.op refer to. */
enum { HTN_ELEMENT_NONE = 0, HTN_ELEMENT_TASK = 1, HTN_ELEMENT_METHOD = 2 };
enum { HTN_OP_NONE = 0, HTN_OP_CONDITION = 1, HTN_OP_EFFECT = 2 };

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

/** Details of the last failure, 48 bytes; fields that do not apply are -1 (ids, kinds) or 0. */
typedef struct htn_error {
    int32_t code;
    int32_t element;      /* task or method id */
    int32_t element_kind; /* HTN_ELEMENT_* */
    int32_t key;
    int32_t op;           /* HTN_COND_* or HTN_EFFECT_* */
    int32_t op_kind;      /* HTN_OP_* */
    int32_t left_kind;    /* operand kinds of HTN_ERR_TYPE */
    int32_t right_kind;
    int64_t a;            /* Int overflow left operand, or the code a callback returned */
    int64_t b;            /* Int overflow right operand */
} htn_error;

/** Free-logic precondition. Returns 1 when satisfied, 0 when not, a negative value to abort
 * planning with HTN_ERR_CALLBACK. Must only read `state` (through htn_state_get), must not
 * unwind (catch everything), and receives the `context` given to htn_plan. */
typedef int32_t (*htn_check_fn)(const htn_state* state, void* user, void* context);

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
HTN_API int32_t htn_primitive_add_condition(htn_domain* domain, int32_t primitive, int32_t key, int32_t op,
                                            const htn_value* value);
/** `default_value` may be null: arithmetic on a missing key then fails with HTN_ERR_MISSING_KEY. */
HTN_API int32_t htn_primitive_add_effect(htn_domain* domain, int32_t primitive, int32_t key, int32_t op,
                                         const htn_value* operand, const htn_value* default_value);
HTN_API int32_t htn_method_add_condition(htn_domain* domain, int32_t method, int32_t key, int32_t op,
                                         const htn_value* value);
HTN_API int32_t htn_method_add_callback(htn_domain* domain, int32_t method, htn_check_fn check, void* user);
HTN_API int32_t htn_method_add_subtask(htn_domain* domain, int32_t method, int32_t task);
HTN_API int32_t htn_domain_last_error(const htn_domain* domain, htn_error* out);
/** Copies the message of the domain's last failure (empty when the core words none). */
HTN_API int32_t htn_domain_last_error_message(const htn_domain* domain, char* buffer, int32_t capacity,
                                              int32_t* out_length);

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
