#include "Native/HtnNativeTrialScope.h"

#include "Native/HtnNativeAccess.h"

FHtnNativeTrialScope::FHtnNativeTrialScope(FHtnNativeTrialScope&& Other) : State(Other.State), Id(Other.Id)
{
	Other.State = nullptr;
	Other.Id = 0;
}

FHtnNativeTrialScope::~FHtnNativeTrialScope()
{
	if (State != nullptr)
	{
		static_cast<void>(State->close_trial(Id));
	}
}

bool FHtnNativeTrialScope::IsOpen() const
{
	return State != nullptr && State->is_trial_open(Id);
}

FHtnVoidResult FHtnNativeTrialScope::Commit()
{
	using namespace UE::HtnGraph::Private;
	if (State == nullptr)
	{
		return MakeError(FHtnError::Make(EHtnErrorKind::InvalidOperation, TEXT("The trial is not open")));
	}
	if (State->commit_trial(Id) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(State->last_error(), nullptr, nullptr));
	}
	return MakeValue();
}

FHtnVoidResult FHtnNativeTrialScope::Close()
{
	using namespace UE::HtnGraph::Private;
	if (State == nullptr)
	{
		return MakeValue();
	}
	if (State->close_trial(Id) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(State->last_error(), nullptr, nullptr));
	}
	return MakeValue();
}
