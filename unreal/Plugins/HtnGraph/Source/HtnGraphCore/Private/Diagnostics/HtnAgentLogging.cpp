#include "Diagnostics/HtnAgentLogging.h"

#include "Diagnostics/HtnLogFormat.h"
#include "Diagnostics/HtnLogger.h"
#include "Execution/HtnAgent.h"
#include "Native/HtnNativeDomain.h"
#include "Planning/HtnPlanner.h"
#include "Planning/HtnPlanningStats.h"
#include "Planning/HtnPlanningTraceEntry.h"

namespace UE::HtnGraph::Private::AgentLogging
{
	/** The C# words of a trigger in "Replanning: <words>"; the enumerator's name for the others. */
	const TCHAR* TriggerInWords(const EHtnReplanTrigger Trigger)
	{
		switch (Trigger)
		{
		case EHtnReplanTrigger::PlanCompleted:
			return TEXT("plan completed");
		case EHtnReplanTrigger::ActionFailed:
			return TEXT("action failed");
		case EHtnReplanTrigger::Requested:
			return TEXT("requested");
		case EHtnReplanTrigger::RootTasksChanged:
			return TEXT("root tasks changed");
		case EHtnReplanTrigger::AuthorityGained:
			return TEXT("authority gained");
		default:
			return LexToString(Trigger);
		}
	}

	/** Turns the events of one agent into lines (C# AgentLogging.Writer); the last plan duration is its only state. */
	class FWriter
	{
	public:
		FWriter(FHtnAgent& InAgent, TSharedRef<IHtnLogger> InLogger)
		    : Agent(InAgent), Domain(InAgent.GetPlanner().GetDomain()), Logger(MoveTemp(InLogger)), Prefix(TEXT("[") + InAgent.GetId().ToString() + TEXT("] "))
		{
		}

		void OnPlanBuilt(const FHtnPlanningStats& Stats)
		{
			LastDuration = Stats.Duration;
		}

		void OnTrace(const FHtnPlanningTraceEntry& Entry)
		{
			switch (Entry.Kind)
			{
			case EHtnPlanningTraceKind::RootStarted:
				Write(EHtnLogLevel::Debug, TEXT("Root "), TaskId(Entry.Task), TEXT(": planning"));
				break;
			case EHtnPlanningTraceKind::CompoundExpanded:
				if (Logger->IsEnabled(EHtnLogLevel::Debug))
				{
					Logger->Log(EHtnLogLevel::Debug, FString::Printf(TEXT("%sTask %s at depth %d: feasible %s, offered %s"), *Prefix, *TaskId(Entry.Task), Entry.Depth,
					                                                 *FHtnLogFormat::Ids(MethodIds(Entry.FeasibleMethods)), *FHtnLogFormat::Ids(MethodIds(Entry.OfferedMethods))));
					for (const FHtnInfeasibleMethod& Infeasible : Entry.InfeasibleMethods)
					{
						Logger->Log(EHtnLogLevel::Debug, FString::Printf(TEXT("%sTask %s: method %s not feasible, failed %s"), *Prefix, *TaskId(Entry.Task),
						                                                 *MethodId(Infeasible.Method), *FHtnLogFormat::Conditions(*Domain, Infeasible.FailedConditions)));
					}
				}
				break;
			case EHtnPlanningTraceKind::MethodFailed:
				if (Logger->IsEnabled(EHtnLogLevel::Debug))
				{
					Logger->Log(EHtnLogLevel::Debug, FString::Printf(TEXT("%sTask %s: method %s failed, backtracking"), *Prefix, *TaskId(Entry.Task), *MethodId(Entry.Method)));
				}
				break;
			case EHtnPlanningTraceKind::MethodApplied:
				if (Logger->IsEnabled(EHtnLogLevel::Debug))
				{
					Logger->Log(EHtnLogLevel::Debug, FString::Printf(TEXT("%sTask %s: method %s applied over [%d,%d)"), *Prefix, *TaskId(Entry.Task), *MethodId(Entry.Method),
					                                                 Entry.StartIndex, Entry.EndIndex));
				}
				break;
			case EHtnPlanningTraceKind::PrimitivePlanned:
				if (Logger->IsEnabled(EHtnLogLevel::Debug))
				{
					Logger->Log(EHtnLogLevel::Debug, FString::Printf(TEXT("%sPrimitive %s planned at position %d"), *Prefix, *TaskId(Entry.Task), Entry.StartIndex));
				}
				break;
			case EHtnPlanningTraceKind::PrimitiveRejected:
				if (Logger->IsEnabled(EHtnLogLevel::Debug))
				{
					Logger->Log(EHtnLogLevel::Debug, FString::Printf(TEXT("%sPrimitive %s: preconditions do not hold %s"), *Prefix, *TaskId(Entry.Task),
					                                                 *FHtnLogFormat::Conditions(*Domain, Entry.FailedConditions)));
				}
				break;
			case EHtnPlanningTraceKind::DepthLimitReached:
				if (Logger->IsEnabled(EHtnLogLevel::Warning))
				{
					Logger->Log(EHtnLogLevel::Warning, FString::Printf(TEXT("%sTask %s: depth limit %d reached"), *Prefix, *TaskId(Entry.Task),
					                                                   Agent.GetPlanner().GetOptions().GetMaxDepth()));
				}
				break;
			case EHtnPlanningTraceKind::RootUnplanned:
				Write(EHtnLogLevel::Warning, TEXT("Root task "), TaskId(Entry.Task), TEXT(" has no plan"));
				break;
			}
		}

		void OnPlanChanged(const FHtnPlanChange& Change)
		{
			const TConstArrayView<int32> Tasks = Change.NewPlan.GetTasks();
			if (Logger->IsEnabled(EHtnLogLevel::Info))
			{
				Logger->Log(EHtnLogLevel::Info, Prefix + ReplanningLine(Change));
				if (Tasks.Num() > 0)
				{
					TArray<FString> Ids;
					Ids.Reserve(Tasks.Num());
					for (const int32 Task : Tasks)
					{
						Ids.Add(Domain->GetPrimitives()[Task].Id.ToString());
					}
					Logger->Log(EHtnLogLevel::Info, FString::Printf(TEXT("%sPlan built in %.2f ms with %d tasks: %s"), *Prefix, LastDuration.GetTotalMilliseconds(), Tasks.Num(),
					                                                *FString::Join(Ids, TEXT(", "))));
				}
			}
			if (Tasks.Num() == 0)
			{
				Write(EHtnLogLevel::Warning, TEXT("Plan is empty"));
			}
			if (Change.UnplannedRoots.Num() > 0 && Logger->IsEnabled(EHtnLogLevel::Warning))
			{
				TArray<FName> Ids;
				Ids.Reserve(Change.UnplannedRoots.Num());
				for (const FHtnNativeTaskRef& Root : Change.UnplannedRoots)
				{
					Ids.Add(FName(*TaskId(Root)));
				}
				Logger->Log(EHtnLogLevel::Warning, Prefix + TEXT("Roots left out: ") + FHtnLogFormat::Ids(Ids));
			}
		}

		void OnTicked(const FHtnAgentTickResult& Result)
		{
			if (Result.AbortedTask != INDEX_NONE)
			{
				Write(EHtnLogLevel::Info, TEXT("Task "), PrimitiveId(Result.AbortedTask), TEXT(" aborted"));
			}
			if (Result.Task == INDEX_NONE || !Result.Status.IsSet())
			{
				return;
			}
			if (Logger->IsEnabled(EHtnLogLevel::Debug))
			{
				Logger->Log(EHtnLogLevel::Debug, FString::Printf(TEXT("%sTask %s returned %s"), *Prefix, *PrimitiveId(Result.Task), LexToString(Result.Status.GetValue())));
			}
			if (Result.Status.GetValue() == EHtnTaskStatus::Failure)
			{
				Write(EHtnLogLevel::Info, TEXT("Task "), PrimitiveId(Result.Task), TEXT(" failed; plan discarded"));
			}
		}

		void OnStopped(const EHtnAgentStopReason Reason)
		{
			switch (Reason)
			{
			case EHtnAgentStopReason::GoalReached:
				Write(EHtnLogLevel::Info, TEXT("Stopped: goal reached"));
				break;
			case EHtnAgentStopReason::NoPlan:
				Write(EHtnLogLevel::Warning, TEXT("Stopped: no plan"));
				break;
			default:
				if (Logger->IsEnabled(EHtnLogLevel::Warning))
				{
					Logger->Log(EHtnLogLevel::Warning, FString::Printf(TEXT("%sStopped: stalled after %d failing ticks"), *Prefix, Agent.GetOptions().StallLimit));
				}
				break;
			}
		}

	private:
		FString PrimitiveId(const int32 Task) const
		{
			return Domain->GetPrimitives().IsValidIndex(Task) ? Domain->GetPrimitives()[Task].Id.ToString() : FString(TEXT("none"));
		}

		FString TaskId(const FHtnNativeTaskRef& Task) const
		{
			if (Task.Kind == EHtnTaskKind::Primitive)
			{
				return PrimitiveId(Task.Index);
			}
			return Domain->GetCompounds().IsValidIndex(Task.Index) ? Domain->GetCompounds()[Task.Index].Id.ToString() : FString(TEXT("none"));
		}

		FString MethodId(const int32 Method) const
		{
			return Domain->GetMethods().IsValidIndex(Method) ? Domain->GetMethods()[Method].Id.ToString() : FString(TEXT("none"));
		}

		FString CompoundId(const int32 Compound) const
		{
			return Domain->GetCompounds().IsValidIndex(Compound) ? Domain->GetCompounds()[Compound].Id.ToString() : FString(TEXT("none"));
		}

		TArray<FName> MethodIds(const TConstArrayView<int32> Methods) const
		{
			TArray<FName> Ids;
			Ids.Reserve(Methods.Num());
			for (const int32 Method : Methods)
			{
				Ids.Add(Domain->GetMethods()[Method].Id);
			}
			return Ids;
		}

		FString ReplanningLine(const FHtnPlanChange& Change) const
		{
			if (const FHtnPlanViolation* Violation = Change.Violation.Get())
			{
				return FString::Printf(TEXT("Replanning: %s at plan position %d, target %s, method %s, failed %s"),
				                       Violation->Kind == EHtnPlanViolationKind::InfeasibleTask ? TEXT("InfeasibleTask") : TEXT("UnjustifiedMethod"), Violation->PlanIndex,
				                       *CompoundId(Violation->ReplanTarget), *MethodId(Violation->Method), *FHtnLogFormat::Conditions(*Domain, Violation->FailedConditions));
			}
			return Change.Trigger == EHtnReplanTrigger::NoPlan ? FString(TEXT("Replanning: no current plan")) : FString(TEXT("Replanning: ")) + TriggerInWords(Change.Trigger);
		}

		void Write(const EHtnLogLevel Level, const TCHAR* First, const FString& Second = FString(), const TCHAR* Third = TEXT(""))
		{
			if (Logger->IsEnabled(Level))
			{
				Logger->Log(Level, Prefix + First + Second + Third);
			}
		}

		FHtnAgent& Agent;
		TSharedRef<const FHtnNativeDomain> Domain;
		TSharedRef<IHtnLogger> Logger;
		FString Prefix;
		FTimespan LastDuration;
	};
} // namespace UE::HtnGraph::Private::AgentLogging

FHtnEventSubscriptionSet FHtnAgentLogging::Attach(FHtnAgent& Agent, TSharedRef<IHtnLogger> Logger)
{
	using namespace UE::HtnGraph::Private::AgentLogging;
	const bool bDebug = Logger->IsEnabled(EHtnLogLevel::Debug);
	const bool bInfo = Logger->IsEnabled(EHtnLogLevel::Info);
	const TSharedRef<FWriter> Writer = MakeShared<FWriter>(Agent, MoveTemp(Logger));
	FHtnEventSubscriptionSet Subscriptions;
	if (bDebug)
	{
		Subscriptions.Add(Agent.GetPlanner().OnTraceRecorded().Subscribe([Writer](const FHtnPlanningTraceEntry& Entry)
		{
			Writer->OnTrace(Entry);
		}));
	}
	if (bInfo)
	{
		Subscriptions.Add(Agent.GetPlanner().OnPlanBuilt().Subscribe([Writer](const FHtnPlanningStats& Stats)
		{
			Writer->OnPlanBuilt(Stats);
		}));
	}
	Subscriptions.Add(Agent.OnPlanChanged().Subscribe([Writer](const FHtnPlanChange& Change)
	{
		Writer->OnPlanChanged(Change);
	}));
	Subscriptions.Add(Agent.OnTicked().Subscribe([Writer](const FHtnAgentTickResult& Result)
	{
		Writer->OnTicked(Result);
	}));
	Subscriptions.Add(Agent.OnStopped().Subscribe([Writer](const EHtnAgentStopReason& Reason)
	{
		Writer->OnStopped(Reason);
	}));
	return Subscriptions;
}
