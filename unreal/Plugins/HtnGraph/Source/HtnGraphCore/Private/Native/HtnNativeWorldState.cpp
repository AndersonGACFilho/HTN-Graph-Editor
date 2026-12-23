#include "Native/HtnNativeWorldState.h"

#include "Native/HtnNativeAccess.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeWorldStateSet.h"

#include <span>
#include <vector>

namespace UE::HtnGraph::Private::WorldState
{
	std::span<const htn::ConstraintId> Ids(const TConstArrayView<int32> Constraints)
	{
		return std::span<const htn::ConstraintId>(Constraints.GetData(), static_cast<std::size_t>(Constraints.Num()));
	}

	void CheckConstraints(const htn::Domain& Domain, const TConstArrayView<int32> Constraints)
	{
		for (const int32 Constraint : Constraints)
		{
			checkf(Domain.constraints().contains(Constraint), TEXT("Constraint id %d is not in the domain's library."), Constraint);
		}
	}
} // namespace UE::HtnGraph::Private::WorldState

FHtnNativeWorldState::FHtnNativeWorldState(const TSharedRef<const FHtnNativeDomain>& Domain)
    : Impl(MakePimpl<FImpl>(Domain, std::make_unique<htn::WorldState>(UE::HtnGraph::Private::FNativeAccess::Native(*Domain).symbols())))
{
}

FHtnNativeWorldState::FHtnNativeWorldState(TPimplPtr<FImpl> InImpl) : Impl(MoveTemp(InImpl)) {}
FHtnNativeWorldState::FHtnNativeWorldState(FHtnNativeWorldState&& Other) = default;
FHtnNativeWorldState& FHtnNativeWorldState::operator=(FHtnNativeWorldState&& Other) = default;

FHtnNativeWorldState::~FHtnNativeWorldState()
{
	if (Impl.IsValid())
	{
		checkf(Impl->State->trial_depth() == 0, TEXT("A world state must outlive its open trials."));
	}
}

const FHtnNativeDomain& FHtnNativeWorldState::GetDomain() const
{
	checkf(Impl.IsValid(), TEXT("The world state was moved from."));
	return *Impl->Domain;
}

int32 FHtnNativeWorldState::Num() const
{
	return UE::HtnGraph::Private::FNativeAccess::Native(*this).count();
}

int64 FHtnNativeWorldState::GetVersion() const
{
	return UE::HtnGraph::Private::FNativeAccess::Native(*this).version();
}

int32 FHtnNativeWorldState::GetTrialDepth() const
{
	return UE::HtnGraph::Private::FNativeAccess::Native(*this).trial_depth();
}

bool FHtnNativeWorldState::Contains(const FName Key) const
{
	return GetView().Contains(Key);
}

bool FHtnNativeWorldState::TryGet(const FName Key, FHtnWorldValue& OutValue) const
{
	return GetView().TryGet(Key, OutValue);
}

FHtnVoidResult FHtnNativeWorldState::Set(const FName Key, const FHtnWorldValue& Value)
{
	using namespace UE::HtnGraph::Private;
	return SetValue(FNativeAccess::Native(*this), GetDomain().GetKeys(), Key, Value);
}

FHtnNativeTrialScope FHtnNativeWorldState::BeginTrial()
{
	using namespace UE::HtnGraph::Private;
	return FNativeAccess::MakeTrial(FNativeAccess::Native(*this));
}

FHtnNativeWorldState FHtnNativeWorldState::Copy() const
{
	using namespace UE::HtnGraph::Private;
	const htn::WorldState& Source = FNativeAccess::Native(*this);
	std::unique_ptr<htn::WorldState> Target = std::make_unique<htn::WorldState>(Source.symbols());
	Target->assign(Source);
	return FHtnNativeWorldState(MakePimpl<FImpl>(Impl->Domain, std::move(Target)));
}

FHtnNativeWorldStateView FHtnNativeWorldState::GetView() const
{
	using namespace UE::HtnGraph::Private;
	return FNativeAccess::MakeView(FNativeAccess::Native(*this), GetDomain().GetKeys());
}

FString FHtnNativeWorldState::ToString() const
{
	using namespace UE::HtnGraph::Private;
	return FromUtf8(FNativeAccess::Native(*this).to_string());
}

THtnResult<bool> FHtnNativeWorldState::IsSatisfied(const int32 Constraint) const
{
	return AreSatisfied(MakeArrayView(&Constraint, 1));
}

THtnResult<bool> FHtnNativeWorldState::AreSatisfied(const TConstArrayView<int32> Constraints) const
{
	using namespace UE::HtnGraph::Private;
	const htn::Domain& Domain = FNativeAccess::Native(GetDomain());
	WorldState::CheckConstraints(Domain, Constraints);
	FCallContext Context{&GetDomain().GetKeys()};
	htn::ErrorInfo Error;
	bool bSatisfied = false;
	if (htn::are_satisfied(Domain.constraints(), WorldState::Ids(Constraints), FNativeAccess::Native(*this), &Context, bSatisfied, Error) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(Error, &Domain, &GetDomain().GetKeys()));
	}
	return MakeValue(bSatisfied);
}

THtnResult<TArray<FHtnNativeUnsatisfiedCondition>> FHtnNativeWorldState::FindUnsatisfied(const TConstArrayView<int32> Constraints) const
{
	using namespace UE::HtnGraph::Private;
	const htn::Domain& Domain = FNativeAccess::Native(GetDomain());
	const htn::WorldState& State = FNativeAccess::Native(*this);
	const FHtnKeyTable& Keys = GetDomain().GetKeys();
	WorldState::CheckConstraints(Domain, Constraints);
	FCallContext Context{&Keys};
	htn::ErrorInfo Error;
	std::vector<htn::Unsatisfied> Entries;
	if (htn::find_unsatisfied(Domain.constraints(), WorldState::Ids(Constraints), State, &Context, Entries, Error) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(Error, &Domain, &Keys));
	}
	TArray<FHtnNativeUnsatisfiedCondition> Result;
	Result.Reserve(static_cast<int32>(Entries.size()));
	for (const htn::Unsatisfied& Entry : Entries)
	{
		const htn::Constraint& Constraint = Domain.constraints().at(Entry.constraint);
		FHtnNativeUnsatisfiedCondition& Item = Result.AddDefaulted_GetRef();
		Item.Constraint = Entry.constraint;
		Item.Condition = Entry.condition;
		if (!Entry.is_opaque())
		{
			Item.Key = Keys.GetName(Constraint.conditions()[static_cast<std::size_t>(Entry.condition)].key);
		}
		if (Entry.has_actual)
		{
			Item.Actual = FromNative(Entry.actual, State);
		}
		std::string Text;
		htn::append_text(Text, Entry, Constraint, State);
		Item.Text = FromUtf8(Text);
	}
	return MakeValue(MoveTemp(Result));
}

THtnResult<TArray<FName>> FHtnNativeWorldState::FindUnsatisfiedKeys(const TConstArrayView<int32> Constraints) const
{
	using namespace UE::HtnGraph::Private;
	const htn::Domain& Domain = FNativeAccess::Native(GetDomain());
	const FHtnKeyTable& Keys = GetDomain().GetKeys();
	WorldState::CheckConstraints(Domain, Constraints);
	FCallContext Context{&Keys};
	htn::ErrorInfo Error;
	std::vector<htn::KeyId> Found;
	if (htn::find_unsatisfied_keys(Domain.constraints(), WorldState::Ids(Constraints), FNativeAccess::Native(*this), &Context, Found, Error) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(Error, &Domain, &Keys));
	}
	TArray<FName> Result;
	Result.Reserve(static_cast<int32>(Found.size()));
	for (const htn::KeyId Key : Found)
	{
		Result.Add(Keys.GetName(Key));
	}
	return MakeValue(MoveTemp(Result));
}

FHtnVoidResult FHtnNativeWorldState::ApplyEffectSet(const int32 EffectSet)
{
	using namespace UE::HtnGraph::Private;
	const htn::Domain& Domain = FNativeAccess::Native(GetDomain());
	checkf(Domain.effect_sets().contains(EffectSet), TEXT("Effect set id %d is not in the domain's library."), EffectSet);
	FCallContext Context{&GetDomain().GetKeys()};
	htn::ErrorInfo Error;
	if (Domain.effect_sets().apply(EffectSet, FNativeAccess::Native(*this), &Context, Error) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(Error, &Domain, &GetDomain().GetKeys()));
	}
	return MakeValue();
}
