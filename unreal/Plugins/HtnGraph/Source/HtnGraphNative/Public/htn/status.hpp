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
    NotFound = -15,
    /** A domain definition with problems (C# DomainDefinitionException); the list is the builder's. */
    Definition = -16,
    /** A strategy's order is not a permutation of the feasible methods (C# MethodOrderingException). */
    MethodOrdering = -17,
    /** A root that is neither a primitive nor a compound (C# UnknownTaskTypeException); the adapter words it. */
    UnknownTaskType = -18,
};

/** What ErrorInfo::element refers to. Values equal the C ABI's HTN_ELEMENT_* codes. */
enum class ElementKind : int32_t {
    None = 0,
    Primitive = 1,
    Method = 2,
    Compound = 3,
};

/** What ErrorInfo::op refers to. Values equal the C ABI's HTN_OP_* codes. */
enum class OperatorKind : int32_t {
    None = 0,
    Condition = 1,
    Effect = 2,
};

/** What ErrorInfo::group refers to. Values equal the C ABI's HTN_GROUP_* codes. */
enum class GroupKind : int32_t {
    None = 0,
    Constraint = 1,
    EffectSet = 2,
};

/**
 * Which argument an Argument failure is about, so adapters can name the parameter as the C# core
 * does. Values equal the C ABI's HTN_ARG_* codes.
 */
enum class ArgumentKind : int32_t {
    None = 0,
    /** A constraint or effect set name (C# `name`). */
    Name = 1,
    /** A condition or effect operator outside the enum (C# `op`; the value is in ErrorInfo::op). */
    Operator = 2,
    /** An effect operand (C# `value`). */
    Value = 3,
    /** An effect default (C# `defaultValue`). */
    Default = 4,
    /** An effect set type outside the enum (C# `type`; the value is in ErrorInfo::a). */
    Type = 5,
    /** A negative source line (C# `sourceLine`; the value is in ErrorInfo::a). */
    SourceLine = 6,
    /** The name of a free-logic class (C# `logic`). */
    Logic = 7,
    /** A name already in a library (C# `constraints` or `effectSets`). */
    Library = 8,
    /** A key id that the symbols do not know. */
    Key = 9,
    /** A constraint referenced by name (C# `constraintName`). */
    ConstraintName = 10,
    /** An effect set referenced by name (C# `effectSetName`). */
    EffectSetName = 11,
    /** A primitive referenced by name or ID (C# `nameOrId`). */
    NameOrId = 12,
    /** A compound referenced by name or ID (C# `compoundNameOrId`). */
    CompoundNameOrId = 13,
    /** An action ID (C# `actionId`). */
    ActionId = 14,
    /** The qualifier of StableId.Qualify (C# `prefix`). */
    Prefix = 15,
    /** The ID of StableId.Qualify (C# `id`). */
    Id = 16,
    /** A validation issue's code (C# `code`). */
    Code = 17,
    /** A validation issue's element ID (C# `elementId`). */
    ElementId = 18,
    /** A validation issue's message (C# `message`). */
    Message = 19,
    /** A builder element (compound, method or primitive declaration) or a constraint or effect set object that does not
       exist. */
    Element = 20,
    /** A method's score: a repeated method ID or a missing score (C# `scores`). */
    Scores = 21,
    /** The key of MethodScores.FromKey (C# `key`). */
    ScoreKey = 22,
    /** A planner depth limit outside [1, 1024] (C# `maxDepth`; the value is in ErrorInfo::a). */
    MaxDepth = 23,
    /** A decomposition record's start index (C# `startIndex`; the value is in ErrorInfo::a). */
    StartIndex = 24,
    /** A decomposition record's end index (C# `endIndex`; the value is in ErrorInfo::a). */
    EndIndex = 25,
    /** A decomposition record's depth (C# `depth`; the value is in ErrorInfo::a). */
    Depth = 26,
    /** A decomposition record's failed count, outside [0, candidates] (the value is in ErrorInfo::a). */
    Failed = 27,
    /** A record ending beyond an executable plan's tasks (C# `decompositions`; its position in ErrorInfo::a). */
    Decompositions = 28,
    /** A record ending beyond the remaining tasks given to the validator (C# `remainingDecompositions`). */
    RemainingDecompositions = 29,
    /** An agent's stall limit below 1 (C# `stallLimit`; the value is in ErrorInfo::a). */
    StallLimit = 30,
    /** A planning queue's plans per frame below 1 (C# `maxPlansPerFrame`; the value is in ErrorInfo::a). */
    MaxPlansPerFrame = 31,
    /** A planning queue's time budget that is negative or NaN (C# `maxMillisecondsPerFrame`). */
    MaxMillisecondsPerFrame = 32,
    /** A blank shared fact key (C# `key`). */
    SharedFactKey = 33,
};

/** Details of the last failure; fields that do not apply are -1 or 0. */
struct ErrorInfo {
    Status code = Status::Ok;
    /** Primitive, method or compound involved, or -1. */
    int32_t element = -1;
    ElementKind element_kind = ElementKind::None;
    /** Interned key involved, or -1. */
    int32_t key = -1;
    /** Condition or effect operator involved, or -1. */
    int32_t op = -1;
    OperatorKind op_kind = OperatorKind::None;
    /** Constraint or effect set involved, or -1. */
    int32_t group = -1;
    GroupKind group_kind = GroupKind::None;
    /** Argument an Argument failure is about. */
    ArgumentKind argument = ArgumentKind::None;
    /** Kinds of the left and right operands of a type error, or -1. */
    int32_t left_kind = -1;
    int32_t right_kind = -1;
    /**
     * Overflow operands; the code a callback returned, an effect set type or a source line in `a`;
     * the trial depths before and after a free-logic effect set in `a` and `b`.
     */
    int64_t a = 0;
    int64_t b = 0;
    /**
     * Text of the failure, exactly as the C# core words it (world values, world state, missing
     * keys, conditions, effects, constraints, effect sets, libraries, free logic); empty for
     * failures whose text the adapter builds (IDs, frozen domain, callback codes).
     */
    std::string message;
};

}  // namespace htn
