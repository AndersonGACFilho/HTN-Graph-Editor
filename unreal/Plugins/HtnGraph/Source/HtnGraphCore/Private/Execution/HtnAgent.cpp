#include "Execution/HtnAgent.h"

#include "Containers/StaticArray.h"
#include "Execution/HtnAuthority.h"
#include "Execution/HtnExecutionAccess.h"
#include "Execution/HtnPlanningQueue.h"
#include "Execution/HtnSharedFactChannel.h"
#include "Misc/ScopeExit.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeWorldState.h"
#include "Planning/HtnPlanner.h"

#include <span>
#include <string>
#include <utility>
#include <vector>

namespace UE::HtnGraph::Private::Agent
{
	/** Plans remembered with their engine records, so copies of one core plan share them. */
	constexpr int32 PlanCacheSize = 4;

	/** The core roots of engine roots (indices checked against Domain; INDEX_NONE is a root of unknown type). */
	std::vector<htn::TaskRef> ToNativeRoots(const FHtnNativeDomain& Domain, const TConstArrayView<FHtnNativeTaskRef> Roots)
	{
		std::vector<htn::TaskRef> Native;
		Native.reserve(static_cast<std::size_t>(Roots.Num()));
		for (const FHtnNativeTaskRef& Root : Roots)
		{
			const int32 Count = Root.Kind == EHtnTaskKind::Primitive ? Domain.GetPrimitives().Num() : Domain.GetCompounds().Num();
			checkf(Root.Index == INDEX_NONE || (Root.Index >= 0 && Root.Index < Count), TEXT("Root task index %d is outside the domain."), Root.Index);
			Native.push_back(htn::TaskRef{static_cast<htn::TaskKind>(Root.Kind), Root.Index});
		}
		return Native;
	}

	/** The core authority callback over an engine authority. */
	int32_t AskAuthority(void* User, void*)
	{
		return static_cast<const IHtnAuthority*>(User)->HasAuthority() ? 1 : 0;
	}
} // namespace UE::HtnGraph::Private::Agent

/**
 * The owned planner, the shared registry, context, queue and authority, the action pool and call context, the engine
 * events and the caches that let results share plans and violations; the core agent is the last member, so it is
 * destroyed (aborting the running action into the pool) before everything it refers to.
 */
struct FHtnAgent::FImpl
{
	FImpl(TUniquePtr<FHtnPlanner> InPlanner, TSharedRef<const FHtnActionRegistry> InActions, TSharedRef<FHtnAgentContext> InContext, FHtnAgentOptions InOptions,
	      FHtnAgentTestHooks InHooks)
	    : Planner(MoveTemp(InPlanner)), Actions(MoveTemp(InActions)), Context(MoveTemp(InContext)), Options(MoveTemp(InOptions)), Hooks(MoveTemp(InHooks)),
	      Domain(Planner->GetDomain()), Pool(*Actions), Call(*Context, *Planner, *Domain, Pool)
	{
	}

	TUniquePtr<FHtnPlanner> Planner;
	TSharedRef<const FHtnActionRegistry> Actions;
	TSharedRef<FHtnAgentContext> Context;
	FHtnAgentOptions Options;
	FHtnAgentTestHooks Hooks;
	TSharedRef<const FHtnNativeDomain> Domain;
	UE::HtnGraph::Private::FActionInstancePool Pool;
	UE::HtnGraph::Private::FAgentCallContext Call;
	htn::PlanValidator Validator;
	TArray<FHtnNativeTaskRef> Roots;

	THtnEvent<FHtnAgentTickResult> Ticked;
	THtnEvent<FHtnPlanChange> PlanChanged;
	THtnEvent<EHtnAgentStopReason> Stopped;
	THtnEvent<TSharedRef<const FHtnNativeWorldState>> BlackboardChanged;
	htn::EventSubscription TickedSubscription;
	htn::EventSubscription PlanChangedSubscription;
	htn::EventSubscription StoppedSubscription;
	htn::EventSubscription BlackboardSubscription;

	/** A core plan and the engine plan made from it (the latest cursor seen). */
	struct FCachedPlan
	{
		htn::ExecutablePlan Native;
		FHtnExecutablePlan Plan;
	};

	TArray<FCachedPlan> Plans;
	/** The engine violation of each core validation buffer, made on first use and forgotten when the buffer is rewritten. */
	TStaticArray<TSharedPtr<const FHtnPlanViolation>, htn::Agent::kValidationBuffers> Violations;
	FHtnExecutablePlan Plan;
	TOptional<FHtnActionExecution> Execution;
	bool bTicking = false;

	std::unique_ptr<htn::Agent> Native;

	/** The core validation seam: forgets the buffer's engine violation, runs the test seam, then the core validator. */
	static htn::Status ValidateThunk(const htn::ExecutablePlan& NativePlan, const htn::WorldState& State, void* CallContext, htn::PlanValidation& Out,
	                                 htn::ErrorInfo& Error, void* User)
	{
		FImpl& Self = *static_cast<FImpl*>(User);
		Self.Forget(Out);
		if (Self.Hooks.Validate)
		{
			FHtnVoidResult Seam = Self.Hooks.Validate(Self.ToPlan(NativePlan), Self.Context->GetBlackboard());
			if (Seam.HasError())
			{
				if (!Self.Call.CallbackError.IsSet())
				{
					Self.Call.CallbackError.Emplace(Seam.StealError());
				}
				Error = htn::ErrorInfo{};
				Error.code = htn::Status::Callback;
				return htn::Status::Callback;
			}
		}
		return Self.Validator.validate(NativePlan, State, CallContext, Out, Error);
	}

	int32 BufferIndex(const htn::PlanValidation* Buffer) const
	{
		if (!Native || Buffer == nullptr)
		{
			return INDEX_NONE;
		}
		const std::span<htn::PlanValidation* const> Buffers = Native->validation_buffers();
		for (std::size_t Index = 0; Index < Buffers.size(); ++Index)
		{
			if (Buffers[Index] == Buffer)
			{
				return static_cast<int32>(Index);
			}
		}
		return INDEX_NONE;
	}

	void Forget(const htn::PlanValidation& Buffer)
	{
		const int32 Index = BufferIndex(&Buffer);
		if (Index != INDEX_NONE)
		{
			Violations[Index].Reset();
		}
	}

	TSharedPtr<const FHtnPlanViolation> ToViolation(const htn::PlanValidation* Buffer)
	{
		if (Buffer == nullptr || Buffer->is_valid())
		{
			return nullptr;
		}
		const int32 Index = BufferIndex(Buffer);
		if (Index == INDEX_NONE)
		{
			return UE::HtnGraph::Private::FNativeAccess::MakeViolation(*Buffer, Domain);
		}
		if (!Violations[Index].IsValid())
		{
			Violations[Index] = UE::HtnGraph::Private::FNativeAccess::MakeViolation(*Buffer, Domain);
		}
		return Violations[Index];
	}

	/** The engine records of a core plan (candidates copied per record). */
	TSharedRef<const TArray<FHtnMethodDecomposition>> RecordsOf(const htn::ExecutablePlan& NativePlan) const
	{
		TArray<FHtnMethodDecomposition> Records;
		Records.Reserve(static_cast<int32>(NativePlan.records().size()));
		for (const htn::Decomposition& Record : NativePlan.records())
		{
			const std::span<const int32_t> Candidates = NativePlan.candidates(Record);
			Records.Emplace(Record.method, Record.compound, Record.start, Record.end, Record.depth,
			                TArray<int32>(Candidates.data(), static_cast<int32>(Candidates.size())), Record.failed_count);
		}
		return MakeShared<const TArray<FHtnMethodDecomposition>>(MoveTemp(Records));
	}

	/** The engine plan of a core plan; copies of one core plan share their records, and the same cursor reuses the plan. */
	FHtnExecutablePlan ToPlan(const htn::ExecutablePlan& NativePlan)
	{
		using namespace UE::HtnGraph::Private;
		if (NativePlan.domain() == nullptr)
		{
			return FHtnExecutablePlan();
		}
		for (FCachedPlan& Cached : Plans)
		{
			if (!Cached.Native.shares_data(NativePlan))
			{
				continue;
			}
			if (Cached.Native.executed_count() != NativePlan.executed_count() || Cached.Native.current_started() != NativePlan.current_started())
			{
				Cached.Plan = FNativeAccess::MakePlan(Domain, NativePlan, FNativeAccess::Decompositions(Cached.Plan));
				Cached.Native = NativePlan;
			}
			return Cached.Plan;
		}
		if (Plans.Num() >= UE::HtnGraph::Private::Agent::PlanCacheSize)
		{
			Plans.RemoveAt(0, EAllowShrinking::No);
		}
		FCachedPlan& Added = Plans.AddDefaulted_GetRef();
		Added.Native = NativePlan;
		Added.Plan = FNativeAccess::MakePlan(Domain, NativePlan, RecordsOf(NativePlan));
		return Added.Plan;
	}

	/** Refreshes the plan and the execution the getters return. */
	void Refresh()
	{
		Plan = ToPlan(Native->plan());
		const htn::ActionExecution* Current = Native->current_execution();
		if (Current == nullptr)
		{
			Execution.Reset();
			return;
		}
		FHtnActionExecution Snapshot;
		Snapshot.Task = Current->task;
		Snapshot.ActionId = UE::HtnGraph::Private::FExecutionAccess::Impl(*Actions).Ids[Current->action];
		Snapshot.State = static_cast<EHtnActionExecutionState>(Current->state);
		if (Current->has_last_status)
		{
			Snapshot.LastStatus = static_cast<EHtnTaskStatus>(Current->last_status);
		}
		Snapshot.Action = Call.Current.Get();
		Execution = Snapshot;
	}

	FHtnAgentTickResult ToResult(const htn::AgentTickResult& Result)
	{
		using namespace UE::HtnGraph::Private;
		FHtnAgentTickResult Out;
		Out.TickIndex = Result.tick_index;
		Out.Task = Result.task;
		if (Result.has_status)
		{
			Out.Status = static_cast<EHtnTaskStatus>(Result.status);
		}
		Out.bReplanned = Result.replanned;
		if (Result.replanned)
		{
			Out.ReplanTrigger = static_cast<EHtnReplanTrigger>(Result.trigger);
		}
		Out.PlanAfterTick = ToPlan(Result.plan_after_tick);
		Out.NewPlan = ToPlan(Result.new_plan);
		Out.Violation = ToViolation(Result.violation);
		Out.AbortedTask = Result.aborted_task;
		if (Result.has_stop_reason)
		{
			Out.StopReason = static_cast<EHtnAgentStopReason>(Result.stop_reason);
		}
		if (!Result.message.empty())
		{
			Out.Message = FromUtf8(Result.message);
		}
		Out.bWaitingForPlanning = Result.waiting_for_planning;
		Out.bSkippedWithoutAuthority = Result.skipped_without_authority;
		return Out;
	}

	FHtnPlanChange ToChange(const htn::PlanChange& Change)
	{
		FHtnPlanChange Out;
		Out.TickIndex = Change.tick_index;
		Out.PreviousPlan = ToPlan(Change.previous_plan);
		Out.NewPlan = ToPlan(Change.new_plan);
		Out.Trigger = static_cast<EHtnReplanTrigger>(Change.trigger);
		Out.Violation = ToViolation(Change.violation);
		Out.UnplannedRoots.Reserve(static_cast<int32>(Change.unplanned_roots.size()));
		for (const htn::TaskRef& Root : Change.unplanned_roots)
		{
			Out.UnplannedRoots.Add(FHtnNativeTaskRef{static_cast<EHtnTaskKind>(Root.kind), Root.index});
		}
		return Out;
	}

	/** Subscribes Native's event when Engine has subscribers, and only then (read at the start of a tick). */
	template <typename EngineType, typename SubscribeType>
	static void Sync(const EngineType& Engine, htn::EventSubscription& Subscription, SubscribeType&& Subscribe)
	{
		if (Engine.HasSubscribers() && !Subscription.is_active())
		{
			Subscription = Subscribe();
		}
		else if (!Engine.HasSubscribers() && Subscription.is_active())
		{
			Subscription.reset();
		}
	}

	void SyncEvents()
	{
		using namespace UE::HtnGraph::Private;
		Sync(Ticked, TickedSubscription, [this]()
		{
			return Native->ticked().subscribe([this](const htn::AgentTickResult& Result)
			{
				Refresh();
				Ticked.Invoke(ToResult(Result));
			});
		});
		Sync(PlanChanged, PlanChangedSubscription, [this]()
		{
			return Native->plan_changed().subscribe([this](const htn::PlanChange& Change)
			{
				Refresh();
				PlanChanged.Invoke(ToChange(Change));
			});
		});
		Sync(Stopped, StoppedSubscription, [this]()
		{
			return Native->stopped().subscribe([this](const htn::AgentStopReason& Reason)
			{
				Refresh();
				Stopped.Invoke(static_cast<EHtnAgentStopReason>(Reason));
			});
		});
		Sync(BlackboardChanged, BlackboardSubscription, [this]()
		{
			return Native->blackboard_changed().subscribe([this](const htn::WorldState& Snapshot)
			{
				BlackboardChanged.Invoke(MakeShared<const FHtnNativeWorldState>(FNativeAccess::CopyState(Domain, Snapshot)));
			});
		});
	}

	/** The engine error of a failed core call of this agent. */
	FHtnError ToError(const htn::ErrorInfo& Error)
	{
		using namespace UE::HtnGraph::Private;
		if (Call.CallbackError.IsSet())
		{
			FHtnError Callback = MoveTemp(Call.CallbackError.GetValue());
			Call.CallbackError.Reset();
			return Callback;
		}
		return ToHtnError(Error, &FNativeAccess::Native(*Domain), &Domain->GetKeys());
	}
};

FHtnAgent::FHtnAgent() = default;

FHtnAgent::~FHtnAgent()
{
	if (!Impl.IsValid() || !Impl->Native)
	{
		return;
	}
	// The core agent aborts the running action into the pool, leaves its queue and its channels.
	Impl->Native.reset();
	if (Impl->Options.PlanningQueue.IsValid())
	{
		UE::HtnGraph::Private::FExecutionAccess::Detach(*Impl->Options.PlanningQueue, Impl->Call);
	}
}

THtnResult<TUniquePtr<FHtnAgent>> FHtnAgent::Create(TUniquePtr<FHtnPlanner> Planner, TSharedRef<const FHtnActionRegistry> Actions, TSharedRef<FHtnAgentContext> Context,
                                                    TArray<FHtnNativeTaskRef> RootTasks, FHtnAgentOptions Options)
{
	return Create(MoveTemp(Planner), MoveTemp(Actions), MoveTemp(Context), MoveTemp(RootTasks), MoveTemp(Options), FHtnAgentTestHooks());
}

THtnResult<TUniquePtr<FHtnAgent>> FHtnAgent::Create(TUniquePtr<FHtnPlanner> Planner, TSharedRef<const FHtnActionRegistry> Actions, TSharedRef<FHtnAgentContext> Context,
                                                    TArray<FHtnNativeTaskRef> RootTasks, FHtnAgentOptions Options, FHtnAgentTestHooks Hooks)
{
	using namespace UE::HtnGraph::Private;
	checkf(Planner.IsValid(), TEXT("FHtnAgent::Create requires a planner."));
	const FHtnNativeDomain& Domain = Planner->GetDomain().Get();
	checkf(&Context->GetBlackboard().GetDomain() == &Domain, TEXT("The blackboard belongs to another domain."));
	checkf(!Options.Goal.IsSet() || Domain.GetConstraints().IsValidIndex(Options.Goal.GetValue()), TEXT("Goal constraint %d is outside the domain's library."),
	       Options.Goal.Get(INDEX_NONE));
	const std::vector<htn::TaskRef> Roots = Agent::ToNativeRoots(Domain, RootTasks);

	TUniquePtr<FHtnAgent> Created(new FHtnAgent());
	Created->Impl = MakePimpl<FImpl>(MoveTemp(Planner), MoveTemp(Actions), MoveTemp(Context), MoveTemp(Options), MoveTemp(Hooks));
	FImpl& Self = *Created->Impl;
	const htn::Domain& NativeDomain = FNativeAccess::Native(*Self.Domain);
	htn::AgentOptions NativeOptions;
	if (Self.Options.Goal.IsSet())
	{
		NativeOptions.goal = NativeDomain.constraints().at(Self.Options.Goal.GetValue());
	}
	NativeOptions.stall_limit = Self.Options.StallLimit;
	NativeOptions.validate_only_when_changed = Self.Options.bValidateOnlyWhenChanged;
	NativeOptions.planning_queue = Self.Options.PlanningQueue.IsValid() ? &FExecutionAccess::Native(*Self.Options.PlanningQueue) : nullptr;
	if (Self.Options.Authority.IsValid())
	{
		NativeOptions.authority = htn::AuthorityCallback{&Agent::AskAuthority, const_cast<IHtnAuthority*>(Self.Options.Authority.Get())};
	}
	const FName Id = Self.Context->GetAgentId();
	htn::ErrorInfo Error;
	if (htn::Agent::create(Id.IsNone() ? std::string() : ToUtf8(Id), FNativeAccess::Native(*Self.Planner), FExecutionAccess::Native(*Self.Actions),
	                       FNativeAccess::Native(Self.Context->GetBlackboard()), Roots, std::move(NativeOptions), Self.Call.AsContext(), Self.Native, Error, {},
	                       htn::AgentTestHooks{&FImpl::ValidateThunk, &Self}) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(Error, &NativeDomain, &Self.Domain->GetKeys()));
	}
	Self.Roots = MoveTemp(RootTasks);
	if (Self.Options.PlanningQueue.IsValid())
	{
		FExecutionAccess::Attach(*Self.Options.PlanningQueue, Self.Call);
	}
	return MakeValue(MoveTemp(Created));
}

FName FHtnAgent::GetId() const
{
	return Impl->Context->GetAgentId();
}

FHtnPlanner& FHtnAgent::GetPlanner() const
{
	return *Impl->Planner;
}

FHtnAgentContext& FHtnAgent::GetContext() const
{
	return *Impl->Context;
}

FHtnNativeWorldState& FHtnAgent::GetBlackboard() const
{
	return Impl->Context->GetBlackboard();
}

const FHtnAgentOptions& FHtnAgent::GetOptions() const
{
	return Impl->Options;
}

TConstArrayView<FHtnNativeTaskRef> FHtnAgent::GetRootTasks() const
{
	return Impl->Roots;
}

const FHtnExecutablePlan& FHtnAgent::GetPlan() const
{
	return Impl->Plan;
}

const FHtnActionExecution* FHtnAgent::GetCurrentExecution() const
{
	return Impl->Execution.GetPtrOrNull();
}

int64 FHtnAgent::GetTickCount() const
{
	return Impl->Native->tick_count();
}

bool FHtnAgent::IsStopped() const
{
	return Impl->Native->is_stopped();
}

TOptional<EHtnAgentStopReason> FHtnAgent::GetStopReason() const
{
	const std::optional<htn::AgentStopReason> Reason = Impl->Native->stop_reason();
	return Reason.has_value() ? TOptional<EHtnAgentStopReason>(static_cast<EHtnAgentStopReason>(*Reason)) : TOptional<EHtnAgentStopReason>();
}

bool FHtnAgent::IsWaitingForPlanning() const
{
	return Impl->Native->is_waiting_for_planning();
}

bool FHtnAgent::HadAuthority() const
{
	return Impl->Native->had_authority();
}

THtnEvent<FHtnAgentTickResult>& FHtnAgent::OnTicked()
{
	return Impl->Ticked;
}

THtnEvent<FHtnPlanChange>& FHtnAgent::OnPlanChanged()
{
	return Impl->PlanChanged;
}

THtnEvent<EHtnAgentStopReason>& FHtnAgent::OnStopped()
{
	return Impl->Stopped;
}

THtnEvent<TSharedRef<const FHtnNativeWorldState>>& FHtnAgent::OnBlackboardChanged()
{
	return Impl->BlackboardChanged;
}

THtnResult<FHtnAgentTickResult> FHtnAgent::Tick()
{
	using namespace UE::HtnGraph::Private;
	FImpl& Self = *Impl;
	checkf(!Self.bTicking, TEXT("FHtnAgent::Tick is not reentrant: agent '%s' was ticked from one of its own event handlers."), *GetId().ToString());
	Self.bTicking = true;
	ON_SCOPE_EXIT
	{
		Self.bTicking = false;
	};
	// Subscriber presence is read once, at the start of the tick (the core reads its own then).
	Self.SyncEvents();
	FNativeAccess::SyncForAgent(*Self.Planner);
	Self.Call.CallbackError.Reset();
	htn::ErrorInfo Error;
	const htn::Status Status = Self.Native->tick(Error);
	Self.Refresh();
	if (Status != htn::Status::Ok)
	{
		return MakeError(Self.ToError(Error));
	}
	return MakeValue(Self.ToResult(Self.Native->last_result()));
}

FHtnVoidResult FHtnAgent::SetRootTasks(TArray<FHtnNativeTaskRef> RootTasks)
{
	using namespace UE::HtnGraph::Private;
	const std::vector<htn::TaskRef> Roots = Agent::ToNativeRoots(*Impl->Domain, RootTasks);
	htn::ErrorInfo Error;
	if (Impl->Native->set_root_tasks(Roots, Error) != htn::Status::Ok)
	{
		return MakeError(Impl->ToError(Error));
	}
	Impl->Roots = MoveTemp(RootTasks);
	return MakeValue();
}

void FHtnAgent::RequestReplan()
{
	htn::ErrorInfo Error;
	static_cast<void>(Impl->Native->request_replan(Error));
}

void FHtnAgent::Resume()
{
	htn::ErrorInfo Error;
	static_cast<void>(Impl->Native->resume(Error));
}

void FHtnAgent::ListenTo(FHtnSharedFactChannel& Channel, TOptional<TSet<FName>> AcceptedKeys)
{
	using namespace UE::HtnGraph::Private;
	htn::SharedFactChannel& Native = FExecutionAccess::Native(Channel);
	Impl->Native->stop_listening(Native);
	std::vector<std::string> Keys;
	if (AcceptedKeys.IsSet())
	{
		Keys.reserve(static_cast<std::size_t>(AcceptedKeys->Num()));
		for (const FName Key : AcceptedKeys.GetValue())
		{
			Keys.push_back(ToUtf8(Key));
		}
	}
	int64_t Listener = 0;
	htn::ErrorInfo Error;
	static_cast<void>(Impl->Native->listen_to(Native, AcceptedKeys.IsSet() ? &Keys : nullptr, Listener, Error));
}

void FHtnAgent::StopListening(const FHtnSharedFactChannel& Channel)
{
	Impl->Native->stop_listening(UE::HtnGraph::Private::FExecutionAccess::Native(Channel));
}

namespace UE::HtnGraph::Private
{
	const htn::Agent& FExecutionAccess::Native(const FHtnAgent& Agent)
	{
		return *Agent.Impl->Native;
	}
} // namespace UE::HtnGraph::Private
