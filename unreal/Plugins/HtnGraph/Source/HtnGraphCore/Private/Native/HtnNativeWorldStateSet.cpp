#include "Native/HtnNativeWorldStateSet.h"

#include "Native/HtnNativeAccess.h"

namespace UE::HtnGraph::Private
{
	FHtnVoidResult SetValue(htn::WorldState& State, const FHtnKeyTable& Keys, const FName Key, const FHtnWorldValue& Value)
	{
		const int32 Id = Keys.Find(Key);
		if (!State.is_key(Id))
		{
			return MakeError(FHtnError::Make(EHtnErrorKind::InvalidArgument, FString::Printf(TEXT("Unknown key '%s' for this domain."), *Key.ToString())));
		}
		if (Value.GetKind() == EHtnWorldValueKind::String)
		{
			const htn::Status Status = State.set_string(Id, ToUtf8(FStringView(Value.AsString())));
			if (Status != htn::Status::Ok)
			{
				htn::ErrorInfo Error;
				Error.code = Status;
				return MakeError(ToHtnError(Error, nullptr, &Keys));
			}
			return MakeValue();
		}
		State.set(Id, ToNative(Value));
		return MakeValue();
	}
} // namespace UE::HtnGraph::Private
