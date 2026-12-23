#pragma once

#include "Conditions/HtnConditionOperator.h"
#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Effects/HtnEffectOperator.h"
#include "HtnError.h"
#include "World/HtnWorldValueKind.h"

/**
 * Immutable value of one key: bool, int64, double or string. Default is Bool false. Converts to and
 * from the native core's value without loss; a String's text is interned by the domain or state that
 * stores it.
 */
struct HTNGRAPHCORE_API FHtnWorldValue
{
	/** Bool false. */
	FHtnWorldValue() = default;

	/** A Bool value. */
	static FHtnWorldValue FromBool(bool Value);
	/** An Int value. */
	static FHtnWorldValue FromInt(int64 Value);
	/** A Float value. */
	static FHtnWorldValue FromFloat(double Value);
	/** A String value; compared case-sensitively. */
	static FHtnWorldValue FromString(FString Value);

	/** Kind of the value. */
	EHtnWorldValueKind GetKind() const { return Kind; }
	/** Whether the value is Int or Float (Bool is not a number). */
	bool IsNumber() const { return Kind == EHtnWorldValueKind::Int || Kind == EHtnWorldValueKind::Float; }

	/** Payload of a Bool; checkf on other kinds. */
	bool AsBool() const;
	/** Payload of an Int; checkf on other kinds. */
	int64 AsInt() const;
	/** Payload of a Float; checkf on other kinds. */
	double AsFloat() const;
	/** Payload of a String; checkf on other kinds. */
	const FString& AsString() const;

	/** "Current Op Expected" with the spec's comparison semantics, computed by the native core. */
	static THtnResult<bool> Compare(const FHtnWorldValue& Current, EHtnConditionOperator Op, const FHtnWorldValue& Expected);
	/** Result of applying Op with Operand to Current with the spec's arithmetic, computed by the native core. */
	static THtnResult<FHtnWorldValue> Apply(const FHtnWorldValue& Current, EHtnEffectOperator Op, const FHtnWorldValue& Operand);

	/** Strict equality: same kind and payload (Floats as C# double.Equals; Strings case-sensitive). Not the Equal operator. */
	bool StrictEquals(const FHtnWorldValue& Other) const;
	/** Text of the payload exactly as the C# core prints it ("true", "-3", "2.0", "NaN", a String's raw text). */
	FString ToString() const;

private:
	EHtnWorldValueKind Kind = EHtnWorldValueKind::Bool;
	/** Bool 0/1, Int the value, Float its bits. */
	int64 Bits = 0;
	FString Text;
};
