#include "Execution/HtnPlanValidator.h"

#include "Execution/HtnExecutablePlan.h"
#include "Misc/Optional.h"
#include "Native/HtnNativeAccess.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeWorldState.h"

#include <span>
#include <vector>

namespace UE::HtnGraph::Private::PlanValidator
{
	static_assert(static_cast<int32>(EHtnPlanViolationKind::InfeasibleTask) == static_cast<int32>(htn::PlanViolationKind::InfeasibleTask) &&
	                  static_cast<int32>(EHtnPlanViolationKind::UnjustifiedMethod) == static_cast<int32>(htn::PlanViolationKind::UnjustifiedMethod),
	              "EHtnPlanViolationKind must equal htn::PlanViolationKind");

	/**
	 * Runs one core validation into a result of its own (the validator holds nothing) and converts its outcome: the
	 * violation with an independent copy of the state reaching it, or the first error.
	 */
	template <typename RunType>
	THtnResult<FHtnPlanValidation> Run(const FHtnNativeWorldState& State, RunType&& RunCore)
	{
		const TSharedRef<const FHtnNativeDomain>& Domain = FNativeAccess::DomainOf(State);
		const htn::Domain& Native = FNativeAccess::Native(*Domain);
		htn::PlanValidation Result(Native.symbols());
		TOptional<FHtnError> CallbackError;
		FCallContext Context{&Domain->GetKeys(), &CallbackError};
		htn::ErrorInfo Error;
		if (RunCore(Native, Result, static_cast<void*>(&Context), Error) != htn::Status::Ok)
		{
			if (CallbackError.IsSet())
			{
				return MakeError(MoveTemp(CallbackError.GetValue()));
			}
			return MakeError(ToHtnError(Error, &Native, &Domain->GetKeys()));
		}
		FHtnPlanValidation Validation;
		if (Result.is_valid())
		{
			return MakeValue(MoveTemp(Validation));
		}
		Validation.Violation = FNativeAccess::MakeViolation(Result, Domain);
		return MakeValue(MoveTemp(Validation));
	}
} // namespace UE::HtnGraph::Private::PlanValidator

THtnResult<FHtnPlanValidation> FHtnPlanValidator::Validate(const TConstArrayView<int32> RemainingTasks,
                                                           const TConstArrayView<FHtnMethodDecomposition> RemainingDecompositions,
                                                           const FHtnNativeWorldState& State) const
{
	using namespace UE::HtnGraph::Private;
	std::vector<htn::RemainingDecomposition> Records;
	Records.reserve(static_cast<std::size_t>(RemainingDecompositions.Num()));
	for (const FHtnMethodDecomposition& Record : RemainingDecompositions)
	{
		Records.push_back(htn::RemainingDecomposition{Record.GetMethod(), Record.GetCompoundTask(), Record.GetStartIndex(), Record.GetEndIndex(), Record.GetDepth(),
		                                              Record.IsOpened(), INDEX_NONE});
	}
	const htn::WorldState& Native = FNativeAccess::Native(State);
	return PlanValidator::Run(State, [&](const htn::Domain& Domain, htn::PlanValidation& Result, void* Context, htn::ErrorInfo& Error)
	{
		const std::span<const int32_t> Tasks(RemainingTasks.GetData(), static_cast<std::size_t>(RemainingTasks.Num()));
		return htn::PlanValidator().validate(Domain, Tasks, Records, Native, Context, Result, Error);
	});
}

THtnResult<FHtnPlanValidation> FHtnPlanValidator::Validate(const FHtnExecutablePlan& Plan, const FHtnNativeWorldState& State) const
{
	using namespace UE::HtnGraph::Private;
	const htn::ExecutablePlan* NativePlan = FNativeAccess::Native(Plan);
	if (NativePlan == nullptr)
	{
		// The empty plan: no remaining task and no record (#20 rule 9).
		return MakeValue(FHtnPlanValidation());
	}
	checkf(Plan.GetDomain().Get() == &State.GetDomain(), TEXT("The state belongs to another domain."));
	const htn::WorldState& Native = FNativeAccess::Native(State);
	return PlanValidator::Run(State, [&](const htn::Domain&, htn::PlanValidation& Result, void* Context, htn::ErrorInfo& Error)
	{
		return htn::PlanValidator().validate(*NativePlan, Native, Context, Result, Error);
	});
}

namespace UE::HtnGraph::Private
{
	TSharedRef<const FHtnPlanViolation> FNativeAccess::MakeViolation(const htn::PlanValidation& Validation, const TSharedRef<const FHtnNativeDomain>& Domain)
	{
		const htn::Domain& Native = FNativeAccess::Native(*Domain);
		const htn::PlanViolation& Violation = Validation.violation();
		const htn::WorldState& Reached = Validation.state_before_violation();
		TArray<FHtnNativeUnsatisfiedCondition> Conditions;
		Conditions.Reserve(static_cast<int32>(Validation.failed_conditions().size()));
		for (const htn::Unsatisfied& Entry : Validation.failed_conditions())
		{
			Conditions.Add(FNativeAccess::Unsatisfied(Entry, Native, Reached, Domain->GetKeys()));
		}
		TArray<FName> Keys;
		Keys.Reserve(static_cast<int32>(Validation.failed_condition_keys().size()));
		for (const htn::KeyId Key : Validation.failed_condition_keys())
		{
			Keys.Add(Domain->GetKeys().GetName(Key));
		}
		return MakeShared<const FHtnPlanViolation>(static_cast<EHtnPlanViolationKind>(Violation.kind), Violation.plan_index,
		                                           MakeShared<const FHtnNativeWorldState>(FNativeAccess::CopyState(Domain, Reached)), Violation.replan_target,
		                                           Violation.method, Violation.task, MoveTemp(Conditions), MoveTemp(Keys));
	}
} // namespace UE::HtnGraph::Private
