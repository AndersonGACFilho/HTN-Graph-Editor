#pragma once

#include "Conditions/HtnConditionOperator.h"
#include "CoreTypes.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

class FHtnNativeDomainBuilder;

namespace htn
{
	class ConditionListBuilder;
}

namespace UE::HtnGraph::Private
{
	struct FNativeAccess;
}

/**
 * Builds the condition list of an inline constraint (C# ConditionListBuilder), one method per
 * operator. Keys and String literals are interned in the domain being built. The first invalid
 * condition is kept and returned by the domain builder; later calls are ignored.
 */
class HTNGRAPHCORE_API FHtnNativeConditionListBuilder
{
public:
	/** Adds Key = Value. */
	FHtnNativeConditionListBuilder& Is(FName Key, const FHtnWorldValue& Value);
	/** Adds Key != Value. */
	FHtnNativeConditionListBuilder& IsNot(FName Key, const FHtnWorldValue& Value);
	/** Adds Key > Value. */
	FHtnNativeConditionListBuilder& Greater(FName Key, const FHtnWorldValue& Value);
	/** Adds Key < Value. */
	FHtnNativeConditionListBuilder& Less(FName Key, const FHtnWorldValue& Value);
	/** Adds Key >= Value. */
	FHtnNativeConditionListBuilder& GreaterOrEqual(FName Key, const FHtnWorldValue& Value);
	/** Adds Key <= Value. */
	FHtnNativeConditionListBuilder& LessOrEqual(FName Key, const FHtnWorldValue& Value);
	/** Adds Key Op Expected. */
	FHtnNativeConditionListBuilder& AddCondition(FName Key, EHtnConditionOperator Op, const FHtnWorldValue& Expected);

private:
	friend struct UE::HtnGraph::Private::FNativeAccess;
	FHtnNativeConditionListBuilder(htn::ConditionListBuilder& InConditions, FHtnNativeDomainBuilder& InOwner)
	    : Conditions(&InConditions), Owner(&InOwner) {}

	htn::ConditionListBuilder* Conditions;
	FHtnNativeDomainBuilder* Owner;
};
