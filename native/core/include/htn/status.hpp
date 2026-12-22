// Status codes and error details returned by the core. The core never throws: every
// failure is a Status plus an ErrorInfo whose message the core formats, so every engine shows
// the same text; adapters only map the status to their engine's error type.
#pragma once

#include <cstdint>
#include <string>

namespace htn {

/** Outcome of a core call. Values equal the C ABI's HTN_* codes. */
enum class Status : int32_t {
    Ok = 0,
    NoPlan = 1,
    Argument = -1,
    Capacity = -2,
    InvalidId = -3,
    DuplicateId = -4,
    Type = -5,
    MissingKey = -6,
    Overflow = -7,
    Callback = -8,
    OutOfMemory = -9,
    Frozen = -10,
    Unsupported = -11,
    Reentrant = -12,
    DivideByZero = -13,
    InvalidOperation = -14,
};

/** What ErrorInfo::element refers to. Values equal the C ABI's HTN_ELEMENT_* codes. */
enum class ElementKind : int32_t {
    None = 0,
    Task = 1,
    Method = 2,
};

/** What ErrorInfo::op refers to. Values equal the C ABI's HTN_OP_* codes. */
enum class OperatorKind : int32_t {
    None = 0,
    Condition = 1,
    Effect = 2,
};

/** Details of the last failure; fields that do not apply are -1 or 0. */
struct ErrorInfo {
    Status code = Status::Ok;
    /** Task or method involved, or -1. */
    int32_t element = -1;
    ElementKind element_kind = ElementKind::None;
    /** Interned key involved, or -1. */
    int32_t key = -1;
    /** Condition or effect operator involved, or -1. */
    int32_t op = -1;
    OperatorKind op_kind = OperatorKind::None;
    /** Kinds of the left and right operands of a type error, or -1. */
    int32_t left_kind = -1;
    int32_t right_kind = -1;
    /** Overflow operands, or the code a callback returned in `a`. */
    int64_t a = 0;
    int64_t b = 0;
    /**
     * Text of the failure, exactly as the C# core words it (world values, world state, missing
     * keys); empty for failures whose text the adapter builds (IDs, frozen domain, callbacks).
     */
    std::string message;
};

}  // namespace htn
