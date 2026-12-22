/* htnspike: measurement spike for ADR 0002 (one native HTN core behind a C ABI).
 * Standard C++20 behind a plain C interface. Not production code. */
#ifndef HTNSPIKE_H
#define HTNSPIKE_H

#include <stdint.h>

#if defined(_WIN32)
#define HTN_API __declspec(dllexport)
#else
#define HTN_API __attribute__((visibility("default")))
#endif

#ifdef __cplusplus
extern "C" {
#endif

typedef struct htn_domain htn_domain;   /* built once, then read-only and shareable */
typedef struct htn_state htn_state;     /* single owner */
typedef struct htn_planner htn_planner; /* single owner; holds reusable scratch buffers */

enum htn_kind { HTN_BOOL = 0, HTN_INT = 1, HTN_FLOAT = 2 };
enum htn_cond_op { HTN_EQ = 0, HTN_NE = 1, HTN_GT = 2, HTN_LT = 3, HTN_GE = 4, HTN_LE = 5 };
enum htn_eff_op { HTN_SET = 0, HTN_ADD = 1, HTN_SUB = 2 };

enum htn_status {
    HTN_OK = 0,            /* plan found */
    HTN_NO_PLAN = 1,       /* no decomposition of the roots */
    HTN_ERR_ARG = -1,      /* bad handle, id or operator */
    HTN_ERR_CAPACITY = -2, /* out buffer too small; *out_count holds the needed size */
    HTN_ERR_VALUE = -3     /* type error or arithmetic on a missing key */
};

/* 16 bytes, blittable: kind + payload. */
typedef struct htn_value {
    int32_t kind;
    int32_t reserved;
    union {
        int64_t i; /* HTN_BOOL (0/1) and HTN_INT */
        double f;  /* HTN_FLOAT */
    } u;
} htn_value;

/* Free-logic precondition: return nonzero when satisfied. Must only read the state. */
typedef int (*htn_check_fn)(const htn_state* state, void* user);

/* Domain construction. Ids are returned as dense int32 handles (an FName-like interned id). */
HTN_API htn_domain* htn_domain_create(void);
HTN_API void htn_domain_destroy(htn_domain* domain);
HTN_API int32_t htn_intern_key(htn_domain* domain, const char* key);
HTN_API int32_t htn_add_primitive(htn_domain* domain, const char* id);
HTN_API int32_t htn_add_compound(htn_domain* domain, const char* id);
HTN_API int32_t htn_add_method(htn_domain* domain, int32_t compound, const char* id);
HTN_API int32_t htn_primitive_add_condition(htn_domain* domain, int32_t primitive, int32_t key, int32_t op, htn_value value);
HTN_API int32_t htn_primitive_add_effect(htn_domain* domain, int32_t primitive, int32_t key, int32_t op, htn_value value);
HTN_API int32_t htn_method_add_condition(htn_domain* domain, int32_t method, int32_t key, int32_t op, htn_value value);
HTN_API int32_t htn_method_add_callback_condition(htn_domain* domain, int32_t method, htn_check_fn check, void* user);
HTN_API int32_t htn_method_add_subtask(htn_domain* domain, int32_t method, int32_t task);

/* World state. */
HTN_API htn_state* htn_state_create(const htn_domain* domain);
HTN_API void htn_state_destroy(htn_state* state);
HTN_API int32_t htn_state_set(htn_state* state, int32_t key, htn_value value);
HTN_API int32_t htn_state_get_bool(const htn_state* state, int32_t key, int32_t* out);
HTN_API int32_t htn_state_get_int(const htn_state* state, int32_t key, int64_t* out);
HTN_API int32_t htn_state_get_float(const htn_state* state, int32_t key, double* out);

/* Planning. The planner copies `state` once, never writes it, and writes the primitive
 * task ids of the plan into the caller's buffer (no allocation crosses the boundary). */
HTN_API htn_planner* htn_planner_create(const htn_domain* domain, int32_t max_depth);
HTN_API void htn_planner_destroy(htn_planner* planner);
HTN_API int32_t htn_plan(htn_planner* planner, const htn_state* state, const int32_t* roots, int32_t root_count,
                         int32_t* out_task_ids, int32_t capacity, int32_t* out_count);

/* Interop micro benchmarks only. */
HTN_API int32_t htn_noop(int32_t x);
HTN_API int32_t htn_call_check(htn_check_fn check, const htn_state* state, void* user, int32_t times);

#ifdef __cplusplus
}
#endif

#endif
