#pragma once

#include "Containers/Array.h"
#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "HAL/PreprocessorHelpers.h"
#include "Templates/ValueOrError.h"
#include "UObject/NameTypes.h"

/** Category of a data-dependent failure: one per C# exception type of the core, plus the native core's own statuses. */
enum class EHtnErrorKind : uint8
{
	/** WorldValueException: an operator on a kind it does not accept. */
	WorldValue,
	/** MissingWorldKeyException: arithmetic on a missing key without a default. */
	MissingWorldKey,
	/** DivideByZeroException. */
	DivideByZero,
	/** DomainDefinitionException: every problem of a domain definition. */
	DomainDefinition,
	/** UnknownTaskTypeException. */
	UnknownTaskType,
	/** MethodOrderingException: a strategy that did not return a permutation. */
	MethodOrdering,
	/** OverflowException. */
	Overflow,
	/** ArgumentException or ArgumentOutOfRangeException caused by data. */
	InvalidArgument,
	/** InvalidOperationException caused by data (a frozen builder, a reentrant plan, trial misuse). */
	InvalidOperation,
	/** KeyNotFoundException: a lookup by name found nothing. */
	NotFound,
	/** NotSupportedException: a feature the native core does not have yet. */
	Unsupported,
	/** OutOfMemoryException. */
	OutOfMemory,
	/** Free logic reported a failure through its return value. */
	Callback,
	/** An invalid stable ID (native status kept for the C ABI's older codes). */
	InvalidId,
	/** A duplicate stable ID (native status kept for the C ABI's older codes). */
	DuplicateId,
};

/** Name of a kind ("WorldValue", "InvalidArgument", ...). */
HTNGRAPHCORE_API const TCHAR* LexToString(EHtnErrorKind Kind);

/** A failure returned instead of thrown; Message is the C# exception's message. */
struct HTNGRAPHCORE_API FHtnError
{
	EHtnErrorKind Kind = EHtnErrorKind::InvalidOperation;
	FString Message;
	/** Key involved (MissingWorldKey); NAME_None otherwise. */
	FName Key;
	/** Every problem, in discovery order (DomainDefinition); empty otherwise. */
	TArray<FString> Problems;

	/** Creates an error of a kind with a message. */
	static FHtnError Make(EHtnErrorKind InKind, FString InMessage);
	/** Creates a DomainDefinition error whose message lists every problem. */
	static FHtnError DomainDefinition(TArray<FString> InProblems);
	/** Returns this error with Prefix prepended to Message. */
	FHtnError WithPrefix(const FString& Prefix) &&;
	/** "<Kind>: <Message>". */
	FString ToString() const;
};

/** Result of an operation that may fail with an FHtnError. */
template <typename ValueType>
using THtnResult = TValueOrError<ValueType, FHtnError>;

/** Result of an operation without a value that may fail with an FHtnError; succeed with MakeValue(). */
using FHtnVoidResult = TValueOrError<void, FHtnError>;

/** Returns the error of Expression from the enclosing function when it failed; evaluates Expression once. */
#define HTN_RETURN_IF_ERROR(Expression) HTN_RETURN_IF_ERROR_IMPL(Expression, UE_JOIN(HtnResult, __LINE__))

#define HTN_RETURN_IF_ERROR_IMPL(Expression, Result) \
	do                                               \
	{                                                \
		auto&& Result = (Expression);                \
		if (Result.HasError())                       \
		{                                            \
			return MakeError(Result.StealError());   \
		}                                            \
	} while (false)
