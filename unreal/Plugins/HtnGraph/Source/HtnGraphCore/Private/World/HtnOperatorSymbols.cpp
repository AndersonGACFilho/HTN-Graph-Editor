#include "World/HtnOperatorSymbols.h"

#include "Native/HtnNativeAccess.h"

const TCHAR* FHtnOperatorSymbols::ToSymbol(const EHtnConditionOperator Op)
{
	switch (Op)
	{
	case EHtnConditionOperator::Equal:
		return TEXT("=");
	case EHtnConditionOperator::NotEqual:
		return TEXT("!=");
	case EHtnConditionOperator::Greater:
		return TEXT(">");
	case EHtnConditionOperator::Less:
		return TEXT("<");
	case EHtnConditionOperator::GreaterOrEqual:
		return TEXT(">=");
	case EHtnConditionOperator::LessOrEqual:
		return TEXT("<=");
	}
	checkf(false, TEXT("Undefined EHtnConditionOperator %d."), static_cast<int32>(Op));
	return TEXT("");
}

const TCHAR* FHtnOperatorSymbols::ToSymbol(const EHtnEffectOperator Op)
{
	switch (Op)
	{
	case EHtnEffectOperator::Set:
		return TEXT("=");
	case EHtnEffectOperator::Add:
		return TEXT("+");
	case EHtnEffectOperator::Subtract:
		return TEXT("-");
	case EHtnEffectOperator::Multiply:
		return TEXT("*");
	case EHtnEffectOperator::Divide:
		return TEXT("/");
	case EHtnEffectOperator::Modulo:
		return TEXT("%");
	case EHtnEffectOperator::Power:
		return TEXT("**");
	case EHtnEffectOperator::FloorDivide:
		return TEXT("//");
	case EHtnEffectOperator::Not:
		return TEXT("not");
	}
	checkf(false, TEXT("Undefined EHtnEffectOperator %d."), static_cast<int32>(Op));
	return TEXT("");
}

bool FHtnOperatorSymbols::TryParseCondition(const FStringView Symbol, EHtnConditionOperator& OutOp)
{
	htn::ConditionOp Op = htn::ConditionOp::Equal;
	const bool bParsed = htn::try_parse_condition(UE::HtnGraph::Private::ToUtf8(Symbol), Op);
	OutOp = static_cast<EHtnConditionOperator>(Op);
	return bParsed;
}

bool FHtnOperatorSymbols::TryParseEffect(const FStringView Symbol, EHtnEffectOperator& OutOp)
{
	htn::EffectOp Op = htn::EffectOp::Set;
	const bool bParsed = htn::try_parse_effect(UE::HtnGraph::Private::ToUtf8(Symbol), Op);
	OutOp = static_cast<EHtnEffectOperator>(Op);
	return bParsed;
}
