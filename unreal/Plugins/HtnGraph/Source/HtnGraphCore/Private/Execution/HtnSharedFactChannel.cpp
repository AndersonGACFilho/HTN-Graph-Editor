#include "Execution/HtnSharedFactChannel.h"

#include "Execution/HtnExecutionAccess.h"

#include <string>

bool FHtnSharedFact::operator==(const FHtnSharedFact& Other) const
{
	return Key == Other.Key && Value.StrictEquals(Other.Value);
}

FHtnSharedFactChannel::FHtnSharedFactChannel() : Impl(MakePimpl<FImpl>())
{
}

FHtnSharedFactChannel::~FHtnSharedFactChannel() = default;

THtnEvent<FHtnSharedFact>& FHtnSharedFactChannel::OnFactRaised()
{
	return Impl->FactRaised;
}

void FHtnSharedFactChannel::Raise(const FName Key, const FHtnWorldValue& Value)
{
	Raise(FHtnSharedFact{Key, Value});
}

void FHtnSharedFactChannel::Raise(const FHtnSharedFact& Fact)
{
	using namespace UE::HtnGraph::Private;
	checkf(!Fact.Key.IsNone(), TEXT("A shared fact needs a key."));
	const std::string Key = ToUtf8(Fact.Key);
	// A String travels as text: each listening agent interns it into its own blackboard.
	const std::string Text = Fact.Value.GetKind() == EHtnWorldValueKind::String ? ToUtf8(FStringView(Fact.Value.AsString())) : std::string();
	htn::ErrorInfo Error;
	const htn::Status Status = Impl->Native.raise(htn::SharedFact{Key, ToNative(Fact.Value), Text}, nullptr, Error);
	checkf(Status == htn::Status::Ok, TEXT("Raising the fact '%s' failed: %s"), *Fact.Key.ToString(), *ToHtnError(Error, nullptr, nullptr).ToString());
	if (Impl->FactRaised.HasSubscribers())
	{
		Impl->FactRaised.Invoke(Fact);
	}
}
