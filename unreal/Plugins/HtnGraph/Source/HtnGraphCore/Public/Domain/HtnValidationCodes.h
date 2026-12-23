#pragma once

#include "CoreTypes.h"

/** Stable codes of the built-in validation rules (C# ValidationCodes) plus the Unreal-only key-case-collision. */
struct FHtnValidationCodes
{
	static constexpr const TCHAR* PrimitiveWithoutAction = TEXT("primitive-without-action");
	static constexpr const TCHAR* UnregisteredAction = TEXT("unregistered-action");
	static constexpr const TCHAR* InvariantWrittenInSubtree = TEXT("invariant-written-in-subtree");
	static constexpr const TCHAR* UnguardedRecursion = TEXT("unguarded-recursion");
	static constexpr const TCHAR* MethodIdPrefixMismatch = TEXT("method-id-prefix-mismatch");
	static constexpr const TCHAR* PreconditionInvariantSameKey = TEXT("precondition-invariant-same-key");
	static constexpr const TCHAR* MethodWithoutSubtasks = TEXT("method-without-subtasks");
	static constexpr const TCHAR* OpaqueLogic = TEXT("opaque-logic");
	/** Two keys of the domain are one FName (FName compares case-insensitively). */
	static constexpr const TCHAR* KeyCaseCollision = TEXT("key-case-collision");
};
