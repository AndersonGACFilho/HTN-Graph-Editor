#include "Native/HtnNativeEffectListBuilder.h"

#include "Native/HtnNativeAccess.h"
#include "Native/HtnNativeLiterals.h"

FHtnNativeEffectListBuilder& FHtnNativeEffectListBuilder::Set(const FName Key, const FHtnWorldValue& Value)
{
	return AddEffect(Key, EHtnEffectOperator::Set, Value);
}

FHtnNativeEffectListBuilder& FHtnNativeEffectListBuilder::Add(const FName Key, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default)
{
	return AddEffect(Key, EHtnEffectOperator::Add, Value, Default);
}

FHtnNativeEffectListBuilder& FHtnNativeEffectListBuilder::Subtract(const FName Key, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default)
{
	return AddEffect(Key, EHtnEffectOperator::Subtract, Value, Default);
}

FHtnNativeEffectListBuilder& FHtnNativeEffectListBuilder::Multiply(const FName Key, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default)
{
	return AddEffect(Key, EHtnEffectOperator::Multiply, Value, Default);
}

FHtnNativeEffectListBuilder& FHtnNativeEffectListBuilder::Divide(const FName Key, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default)
{
	return AddEffect(Key, EHtnEffectOperator::Divide, Value, Default);
}

FHtnNativeEffectListBuilder& FHtnNativeEffectListBuilder::Modulo(const FName Key, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default)
{
	return AddEffect(Key, EHtnEffectOperator::Modulo, Value, Default);
}

FHtnNativeEffectListBuilder& FHtnNativeEffectListBuilder::Power(const FName Key, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default)
{
	return AddEffect(Key, EHtnEffectOperator::Power, Value, Default);
}

FHtnNativeEffectListBuilder& FHtnNativeEffectListBuilder::FloorDivide(const FName Key, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default)
{
	return AddEffect(Key, EHtnEffectOperator::FloorDivide, Value, Default);
}

FHtnNativeEffectListBuilder& FHtnNativeEffectListBuilder::Not(const FName Key, const TOptional<FHtnWorldValue>& Default)
{
	return AddEffect(Key, EHtnEffectOperator::Not, FHtnWorldValue(), Default);
}

FHtnNativeEffectListBuilder& FHtnNativeEffectListBuilder::AddEffect(const FName Key, const EHtnEffectOperator Op, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default)
{
	using namespace UE::HtnGraph::Private;
	const int32 KeyId = Owner->Key(Key);
	if (KeyId != INDEX_NONE)
	{
		Effects->append(KeyId, static_cast<int32_t>(Op), Literal(*Owner, Value), Literal(*Owner, Default));
	}
	return *this;
}
