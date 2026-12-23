#include "Planning/HtnPlanner.h"

#include "Misc/Optional.h"
#include "Misc/ScopeExit.h"
#include "Native/HtnNativeAccess.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeWorldState.h"
#include "Native/HtnNativeWorldStateView.h"

#include <algorithm>
#include <span>
#include <vector>

namespace UE::HtnGraph::Private::Planner
{
	/**
	 * Runs an engine strategy as the core's callback strategy: the core calls it once per expansion and
	 * checks that its order is a permutation of the feasible methods (MethodOrdering with GetDebugName()
	 * otherwise). A strategy error goes to the plan call's context and aborts the call.
	 */
	class FStrategyAdapter final : public htn::CallbackStrategy
	{
	public:
		FStrategyAdapter(IHtnMethodSelectionStrategy& InStrategy, const FHtnNativeDomain& InDomain)
		    : htn::CallbackStrategy(ToUtf8(InStrategy.GetDebugName())), Strategy(InStrategy), Domain(InDomain)
		{
		}

	private:
		int32_t order_external(const htn::Domain&, const int32_t Compound, const std::span<const int32_t> Feasible, const int32_t Depth,
		                       const htn::WorldState& State, void* Context, const std::span<int32_t> Out) override
		{
			FCallContext& Call = *static_cast<FCallContext*>(Context);
			const FHtnVoidResult Result = Strategy.OrderMethods(Domain, Compound, TConstArrayView<int32>(Feasible.data(), static_cast<int32>(Feasible.size())),
			                                                    Depth, FNativeAccess::MakeView(State, Domain.GetKeys()), Ordered);
			if (Result.HasError())
			{
				if (Call.Error != nullptr && !Call.Error->IsSet())
				{
					Call.Error->Emplace(Result.GetError());
				}
				return -1;
			}
			const std::size_t Written = std::min(Out.size(), static_cast<std::size_t>(Ordered.Num()));
			for (std::size_t Index = 0; Index < Written; ++Index)
			{
				Out[Index] = Ordered[static_cast<int32>(Index)];
			}
			return Ordered.Num();
		}

		IHtnMethodSelectionStrategy& Strategy;
		const FHtnNativeDomain& Domain;
		TArray<int32> Ordered;
	};

	TArray<int32> ToArray(const std::span<const int32_t> Items)
	{
		return TArray<int32>(Items.data(), static_cast<int32>(Items.size()));
	}

	TArray<FName> MethodIds(const FHtnNativeDomain& Domain, const std::span<const int32_t> Methods)
	{
		TArray<FName> Ids;
		Ids.Reserve(static_cast<int32>(Methods.size()));
		for (const int32_t Method : Methods)
		{
			Ids.Add(Domain.GetMethods()[Method].Id);
		}
		return Ids;
	}

	TArray<FHtnNativeUnsatisfiedCondition> Conditions(const std::span<const htn::Unsatisfied> Entries, const htn::Domain& Domain,
	                                                  const htn::WorldState& State, const FHtnKeyTable& Keys)
	{
		TArray<FHtnNativeUnsatisfiedCondition> Result;
		Result.Reserve(static_cast<int32>(Entries.size()));
		for (const htn::Unsatisfied& Entry : Entries)
		{
			Result.Add(FNativeAccess::Unsatisfied(Entry, Domain, State, Keys));
		}
		return Result;
	}
} // namespace UE::HtnGraph::Private::Planner

/** The domain, the strategy and its adapter, the core planner, the engine events and their native subscriptions. */
struct FHtnPlanner::FImpl
{
	FImpl(TSharedRef<const FHtnNativeDomain> InDomain, TSharedRef<IHtnMethodSelectionStrategy> InStrategy, const FHtnPlannerOptions InOptions)
	    : Domain(MoveTemp(InDomain)), Strategy(MoveTemp(InStrategy)), Options(InOptions), Adapter(*Strategy, *Domain),
	      Native(UE::HtnGraph::Private::FNativeAccess::Native(*Domain), &Adapter, htn::PlannerOptions{InOptions.GetMaxDepth()})
	{
	}

	TSharedRef<const FHtnNativeDomain> Domain;
	TSharedRef<IHtnMethodSelectionStrategy> Strategy;
	FHtnPlannerOptions Options;
	UE::HtnGraph::Private::Planner::FStrategyAdapter Adapter;
	htn::Planner Native;
	THtnEvent<FHtnPlanningStats> PlanBuilt;
	THtnEvent<TArray<FHtnMethodDecomposition>> PlanDecided;
	THtnEvent<FHtnPlanningTraceEntry> TraceRecorded;
	htn::EventSubscription BuiltSubscription;
	htn::EventSubscription TraceSubscription;
	/** The core's plan_decided, subscribed only for the plan calls an agent makes (Plan raises PlanDecided itself). */
	htn::EventSubscription DecidedSubscription;
	TOptional<FHtnError> CallbackError;
	int32 BuiltPayloads = 0;
	bool bPlanning = false;

	/** Subscribes the core events whose engine events have subscribers, and only those (read at the start of a call). */
	void SyncSubscriptions()
	{
		if (PlanBuilt.HasSubscribers() && !BuiltSubscription.is_active())
		{
			BuiltSubscription = Native.plan_built().subscribe([this](const htn::PlanningStats& Stats)
			{
				RaiseBuilt(Stats);
			});
		}
		else if (!PlanBuilt.HasSubscribers() && BuiltSubscription.is_active())
		{
			BuiltSubscription.reset();
		}
		if (TraceRecorded.HasSubscribers() && !TraceSubscription.is_active())
		{
			TraceSubscription = Native.trace_recorded().subscribe([this](const htn::PlanningTraceEntry& Entry)
			{
				RaiseTrace(Entry);
			});
		}
		else if (!TraceRecorded.HasSubscribers() && TraceSubscription.is_active())
		{
			TraceSubscription.reset();
		}
	}

	/**
	 * Before the plan calls an agent makes directly on the core planner: subscribes the core events whose engine
	 * events have subscribers, plan_decided included, and only those.
	 */
	void SyncForAgent()
	{
		SyncSubscriptions();
		if (PlanDecided.HasSubscribers() && !DecidedSubscription.is_active())
		{
			DecidedSubscription = Native.plan_decided().subscribe([this](const htn::PlanDecision& Decision)
			{
				RaiseDecided(Decision);
			});
		}
		else if (!PlanDecided.HasSubscribers() && DecidedSubscription.is_active())
		{
			DecidedSubscription.reset();
		}
	}

	void RaiseDecided(const htn::PlanDecision& Decision)
	{
		TArray<FHtnMethodDecomposition> Records;
		Records.Reserve(static_cast<int32>(Decision.records.size()));
		for (const htn::Decomposition& Record : Decision.records)
		{
			Records.Emplace(Record.method, Record.compound, Record.start, Record.end, Record.depth, UE::HtnGraph::Private::Planner::ToArray(Decision.candidates_of(Record)),
			                Record.failed_count);
		}
		PlanDecided.Invoke(Records);
	}

	void RaiseBuilt(const htn::PlanningStats& Stats)
	{
		using namespace UE::HtnGraph::Private::Planner;
		++BuiltPayloads;
		FHtnPlanningStats Payload;
		Payload.Duration = FTimespan(Stats.duration_ticks);
		Payload.FeasibleMethodIds = MethodIds(*Domain, Stats.feasible_methods);
		Payload.TriedMethodIds = MethodIds(*Domain, Stats.tried_methods);
		Payload.Backtracks = Stats.backtracks;
		Payload.MaxDepth = Stats.max_depth;
		PlanBuilt.Invoke(Payload);
	}

	void RaiseTrace(const htn::PlanningTraceEntry& Entry)
	{
		using namespace UE::HtnGraph::Private;
		using namespace UE::HtnGraph::Private::Planner;
		++BuiltPayloads;
		const htn::Domain& NativeDomain = FNativeAccess::Native(*Domain);
		FHtnPlanningTraceEntry Payload;
		Payload.Kind = static_cast<EHtnPlanningTraceKind>(Entry.kind);
		Payload.Task = FHtnNativeTaskRef{static_cast<EHtnTaskKind>(Entry.task.kind), Entry.task.index};
		Payload.Depth = Entry.depth;
		Payload.Method = Entry.method;
		Payload.StartIndex = Entry.start;
		Payload.EndIndex = Entry.end;
		Payload.FeasibleMethods = ToArray(Entry.feasible);
		Payload.OfferedMethods = ToArray(Entry.offered);
		for (const htn::InfeasibleMethod& Method : Entry.infeasible)
		{
			FHtnInfeasibleMethod& Infeasible = Payload.InfeasibleMethods.AddDefaulted_GetRef();
			Infeasible.Method = Method.method;
			Infeasible.FailedConditions = Conditions(Entry.conditions.subspan(static_cast<std::size_t>(Method.conditions_start), static_cast<std::size_t>(Method.condition_count)),
			                                         NativeDomain, *Entry.state, Domain->GetKeys());
		}
		if (Entry.kind == htn::PlanningTraceKind::PrimitiveRejected)
		{
			Payload.FailedConditions = Conditions(Entry.conditions, NativeDomain, *Entry.state, Domain->GetKeys());
		}
		TraceRecorded.Invoke(Payload);
	}
};

static_assert(static_cast<int32>(EHtnPlanningTraceKind::RootUnplanned) == static_cast<int32>(htn::PlanningTraceKind::RootUnplanned) &&
                  static_cast<int32>(EHtnPlanningTraceKind::CompoundExpanded) == static_cast<int32>(htn::PlanningTraceKind::CompoundExpanded) &&
                  static_cast<int32>(EHtnPlanningTraceKind::PrimitiveRejected) == static_cast<int32>(htn::PlanningTraceKind::PrimitiveRejected),
              "EHtnPlanningTraceKind must equal htn::PlanningTraceKind");

FHtnPlanner::FHtnPlanner(TSharedRef<const FHtnNativeDomain> Domain, TSharedRef<IHtnMethodSelectionStrategy> Strategy, const FHtnPlannerOptions Options)
    : Impl(MakePimpl<FImpl>(MoveTemp(Domain), MoveTemp(Strategy), Options))
{
}

FHtnPlanner::~FHtnPlanner() = default;

const TSharedRef<const FHtnNativeDomain>& FHtnPlanner::GetDomain() const
{
	return Impl->Domain;
}

IHtnMethodSelectionStrategy& FHtnPlanner::GetStrategy() const
{
	return *Impl->Strategy;
}

const FHtnPlannerOptions& FHtnPlanner::GetOptions() const
{
	return Impl->Options;
}

THtnResult<FHtnPlanningResult> FHtnPlanner::Plan(const TConstArrayView<FHtnNativeTaskRef> RootTasks, const FHtnNativeWorldState& State)
{
	using namespace UE::HtnGraph::Private;
	checkf(!Impl->bPlanning, TEXT("FHtnPlanner::Plan is not reentrant."));
	checkf(&State.GetDomain() == &Impl->Domain.Get(), TEXT("The state belongs to another domain."));
	Impl->bPlanning = true;
	ON_SCOPE_EXIT
	{
		Impl->bPlanning = false;
	};
	// Subscriber presence is read once, at the start of the call (#18 rule 6); the core reads its own then.
	const bool bDecidedOn = Impl->PlanDecided.HasSubscribers();
	Impl->SyncSubscriptions();
	Impl->DecidedSubscription.reset();
	std::vector<htn::TaskRef>& Roots = Impl->Native.root_buffer();
	Roots.clear();
	for (const FHtnNativeTaskRef& Root : RootTasks)
	{
		Roots.push_back(htn::TaskRef{static_cast<htn::TaskKind>(Root.Kind), Root.Index});
	}
	Impl->CallbackError.Reset();
	FCallContext Context{&Impl->Domain->GetKeys(), &Impl->CallbackError};
	const htn::Status Status = Impl->Native.plan(FNativeAccess::Native(State), std::span<const htn::TaskRef>(Roots), &Context);
	if (Status != htn::Status::Ok && Status != htn::Status::NoPlan)
	{
		if (Impl->CallbackError.IsSet())
		{
			FHtnError Error = MoveTemp(Impl->CallbackError.GetValue());
			Impl->CallbackError.Reset();
			return MakeError(MoveTemp(Error));
		}
		return MakeError(ToHtnError(Impl->Native.last_error(), &FNativeAccess::Native(*Impl->Domain), &Impl->Domain->GetKeys()));
	}
	FHtnPlanningResult Result(Impl->Domain, FNativeAccess::CopyState(Impl->Domain, Impl->Native.simulated()));
	Result.Tasks = Planner::ToArray(Impl->Native.tasks());
	Result.Decompositions.Reserve(static_cast<int32>(Impl->Native.records().size()));
	for (const htn::Decomposition& Record : Impl->Native.records())
	{
		Result.Decompositions.Emplace(Record.method, Record.compound, Record.start, Record.end, Record.depth, Planner::ToArray(Impl->Native.candidates(Record)),
		                              Record.failed_count);
	}
	const int32 Planned = Impl->Native.planned_roots();
	for (int32 Index = 0; Index < RootTasks.Num(); ++Index)
	{
		(Index < Planned ? Result.PlannedRoots : Result.UnplannedRoots).Add(RootTasks[Index]);
	}
	if (bDecidedOn)
	{
		Impl->PlanDecided.Invoke(Result.Decompositions);
	}
	return MakeValue(MoveTemp(Result));
}

THtnEvent<FHtnPlanningStats>& FHtnPlanner::OnPlanBuilt()
{
	return Impl->PlanBuilt;
}

THtnEvent<TArray<FHtnMethodDecomposition>>& FHtnPlanner::OnPlanDecided()
{
	return Impl->PlanDecided;
}

THtnEvent<FHtnPlanningTraceEntry>& FHtnPlanner::OnTraceRecorded()
{
	return Impl->TraceRecorded;
}

int32 FHtnPlanner::GetBuiltPayloadCount() const
{
	return Impl->BuiltPayloads;
}

namespace UE::HtnGraph::Private
{
	htn::Planner& FNativeAccess::Native(FHtnPlanner& Planner)
	{
		return Planner.Impl->Native;
	}

	void FNativeAccess::SyncForAgent(FHtnPlanner& Planner)
	{
		Planner.Impl->SyncForAgent();
	}
} // namespace UE::HtnGraph::Private
