#include "Execution/HtnActionExecutionState.h"
#include "Execution/HtnAgentStopReason.h"
#include "Execution/HtnReplanTrigger.h"
#include "Execution/HtnTaskStatus.h"

#include "Native/HtnNativeCore.h"

namespace UE::HtnGraph::Private::ExecutionEnums
{
	template <typename AdapterType, typename CoreType>
	constexpr bool SameValue(const AdapterType Adapter, const CoreType Core)
	{
		return static_cast<int32>(Adapter) == static_cast<int32>(Core);
	}

	static_assert(SameValue(EHtnTaskStatus::Running, htn::TaskStatus::Running) && SameValue(EHtnTaskStatus::Success, htn::TaskStatus::Success) && SameValue(EHtnTaskStatus::Failure, htn::TaskStatus::Failure),
	              "EHtnTaskStatus must equal htn::TaskStatus");
	static_assert(SameValue(EHtnActionExecutionState::NotStarted, htn::ActionExecutionState::NotStarted) && SameValue(EHtnActionExecutionState::Running, htn::ActionExecutionState::Running) && SameValue(EHtnActionExecutionState::Ended, htn::ActionExecutionState::Ended) && SameValue(EHtnActionExecutionState::Aborted, htn::ActionExecutionState::Aborted),
	              "EHtnActionExecutionState must equal htn::ActionExecutionState");
	static_assert(SameValue(EHtnAgentStopReason::GoalReached, htn::AgentStopReason::GoalReached) && SameValue(EHtnAgentStopReason::NoPlan, htn::AgentStopReason::NoPlan) && SameValue(EHtnAgentStopReason::Stalled, htn::AgentStopReason::Stalled),
	              "EHtnAgentStopReason must equal htn::AgentStopReason");
	static_assert(SameValue(EHtnReplanTrigger::NoPlan, htn::ReplanTrigger::NoPlan) && SameValue(EHtnReplanTrigger::PlanCompleted, htn::ReplanTrigger::PlanCompleted) && SameValue(EHtnReplanTrigger::ActionFailed, htn::ReplanTrigger::ActionFailed) && SameValue(EHtnReplanTrigger::InfeasibleTask, htn::ReplanTrigger::InfeasibleTask) && SameValue(EHtnReplanTrigger::UnjustifiedMethod, htn::ReplanTrigger::UnjustifiedMethod) && SameValue(EHtnReplanTrigger::Requested, htn::ReplanTrigger::Requested) && SameValue(EHtnReplanTrigger::RootTasksChanged, htn::ReplanTrigger::RootTasksChanged) && SameValue(EHtnReplanTrigger::AuthorityGained, htn::ReplanTrigger::AuthorityGained),
	              "EHtnReplanTrigger must equal htn::ReplanTrigger");
} // namespace UE::HtnGraph::Private::ExecutionEnums

const TCHAR* LexToString(const EHtnTaskStatus Status)
{
	switch (Status)
	{
	case EHtnTaskStatus::Running:
		return TEXT("Running");
	case EHtnTaskStatus::Success:
		return TEXT("Success");
	case EHtnTaskStatus::Failure:
		return TEXT("Failure");
	}
	return TEXT("Undefined");
}

const TCHAR* LexToString(const EHtnAgentStopReason Reason)
{
	switch (Reason)
	{
	case EHtnAgentStopReason::GoalReached:
		return TEXT("GoalReached");
	case EHtnAgentStopReason::NoPlan:
		return TEXT("NoPlan");
	case EHtnAgentStopReason::Stalled:
		return TEXT("Stalled");
	}
	return TEXT("Undefined");
}

const TCHAR* LexToString(const EHtnReplanTrigger Trigger)
{
	switch (Trigger)
	{
	case EHtnReplanTrigger::NoPlan:
		return TEXT("NoPlan");
	case EHtnReplanTrigger::PlanCompleted:
		return TEXT("PlanCompleted");
	case EHtnReplanTrigger::ActionFailed:
		return TEXT("ActionFailed");
	case EHtnReplanTrigger::InfeasibleTask:
		return TEXT("InfeasibleTask");
	case EHtnReplanTrigger::UnjustifiedMethod:
		return TEXT("UnjustifiedMethod");
	case EHtnReplanTrigger::Requested:
		return TEXT("Requested");
	case EHtnReplanTrigger::RootTasksChanged:
		return TEXT("RootTasksChanged");
	case EHtnReplanTrigger::AuthorityGained:
		return TEXT("AuthorityGained");
	}
	return TEXT("Undefined");
}
