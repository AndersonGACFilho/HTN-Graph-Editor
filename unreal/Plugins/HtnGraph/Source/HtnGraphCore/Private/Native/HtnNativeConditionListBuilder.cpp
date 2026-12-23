#include "Native/HtnNativeConditionListBuilder.h"

#include "Native/HtnNativeAccess.h"
#include "Native/HtnNativeLiterals.h"

FHtnNativeConditionListBuilder& FHtnNativeConditionListBuilder::Is(const FName Key, const FHtnWorldValue& Value)
{
	return AddCondition(Key, EHtnConditionOperator::Equal, Value);
}

FHtnNativeConditionListBuilder& FHtnNativeConditionListBuilder::IsNot(const FName Key, const FHtnWorldValue& Value)
{
	return AddCondition(Key, EHtnConditionOperator::NotEqual, Value);
}

FHtnNativeConditionListBuilder& FHtnNativeConditionListBuilder::Greater(const FName Key, const FHtnWorldValue& Value)
{
	return AddCondition(Key, EHtnConditionOperator::Greater, Value);
}

FHtnNativeConditionListBuilder& FHtnNativeConditionListBuilder::Less(const FName Key, const FHtnWorldValue& Value)
{
	return AddCondition(Key, EHtnConditionOperator::Less, Value);
}

FHtnNativeConditionListBuilder& FHtnNativeConditionListBuilder::GreaterOrEqual(const FName Key, const FHtnWorldValue& Value)
{
	return AddCondition(Key, EHtnConditionOperator::GreaterOrEqual, Value);
}

FHtnNativeConditionListBuilder& FHtnNativeConditionListBuilder::LessOrEqual(const FName Key, const FHtnWorldValue& Value)
{
	return AddCondition(Key, EHtnConditionOperator::LessOrEqual, Value);
}

FHtnNativeConditionListBuilder& FHtnNativeConditionListBuilder::AddCondition(const FName Key, const EHtnConditionOperator Op, const FHtnWorldValue& Expected)
{
	using namespace UE::HtnGraph::Private;
	const int32 KeyId = Owner->Key(Key);
	if (KeyId != INDEX_NONE)
	{
		Conditions->append(KeyId, static_cast<int32_t>(Op), Literal(*Owner, Expected));
	}
	return *this;
}
