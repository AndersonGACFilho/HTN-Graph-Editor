#include "Native/HtnNativeWorldStateView.h"

#include "Native/HtnNativeAccess.h"

bool FHtnNativeWorldStateView::Contains(const FName Key) const
{
	return State->has(Keys->Find(Key));
}

bool FHtnNativeWorldStateView::TryGet(const FName Key, FHtnWorldValue& OutValue) const
{
	const htn::Value* Value = State->find(Keys->Find(Key));
	if (Value == nullptr)
	{
		return false;
	}
	OutValue = UE::HtnGraph::Private::FromNative(*Value, *State);
	return true;
}

bool FHtnNativeWorldStateView::IsBool(const FName Key, const bool bExpected) const
{
	const htn::Value* Value = State->find(Keys->Find(Key));
	return Value != nullptr && Value->kind() == htn::ValueKind::Bool && Value->as_bool() == bExpected;
}

int32 FHtnNativeWorldStateView::Num() const
{
	return State->count();
}
