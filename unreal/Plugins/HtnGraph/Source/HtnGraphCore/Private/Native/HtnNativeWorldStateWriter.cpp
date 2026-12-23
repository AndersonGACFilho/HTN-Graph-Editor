#include "Native/HtnNativeWorldStateWriter.h"

#include "Native/HtnNativeAccess.h"
#include "Native/HtnNativeWorldStateSet.h"

bool FHtnNativeWorldStateWriter::TryGet(const FName Key, FHtnWorldValue& OutValue) const
{
	const htn::Value* Value = State->find(Keys->Find(Key));
	if (Value == nullptr)
	{
		return false;
	}
	OutValue = UE::HtnGraph::Private::FromNative(*Value, *State);
	return true;
}

FHtnVoidResult FHtnNativeWorldStateWriter::Set(const FName Key, const FHtnWorldValue& Value)
{
	return UE::HtnGraph::Private::SetValue(*State, *Keys, Key, Value);
}
