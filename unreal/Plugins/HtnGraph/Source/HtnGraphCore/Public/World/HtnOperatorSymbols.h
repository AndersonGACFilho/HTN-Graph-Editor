#pragma once

#include "Conditions/HtnConditionOperator.h"
#include "Containers/StringView.h"
#include "CoreTypes.h"
#include "Effects/HtnEffectOperator.h"

/** Maps operators to and from the spec's symbols (=, !=, >, <, >=, <= and =, +, -, *, /, %, **, //, not). */
struct HTNGRAPHCORE_API FHtnOperatorSymbols
{
	/** The symbol of a condition operator. */
	static const TCHAR* ToSymbol(EHtnConditionOperator Op);
	/** The symbol of an effect operator. */
	static const TCHAR* ToSymbol(EHtnEffectOperator Op);
	/** Parses a condition symbol; false for anything else. */
	static bool TryParseCondition(FStringView Symbol, EHtnConditionOperator& OutOp);
	/** Parses an effect symbol; false for anything else. */
	static bool TryParseEffect(FStringView Symbol, EHtnEffectOperator& OutOp);
};
