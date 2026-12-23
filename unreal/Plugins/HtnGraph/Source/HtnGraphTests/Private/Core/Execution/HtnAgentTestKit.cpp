#include "Core/Execution/HtnAgentTestKit.h"

#include "Containers/Set.h"
#include "Execution/HtnAction.h"
#include "Native/HtnNativeCompoundBuilder.h"
#include "Native/HtnNativeConditionListBuilder.h"
#include "Native/HtnNativeDomainBuilder.h"
#include "Native/HtnNativeEffectListBuilder.h"
#include "Native/HtnNativeMethodBuilder.h"
#include "Native/HtnNativePrimitiveBuilder.h"
#include "Planning/HtnDepthFirstStrategy.h"
#include "Planning/HtnPlanner.h"

namespace UE::HtnGraph::Private::AgentTests
{
	namespace Kit
	{
		/** A scripted action of a kit: logs its calls and returns the kit's scripted statuses (C# RecordingAction). */
		class FScriptedAction final : public FHtnAction
		{
		public:
			FScriptedAction(FAgentTestKit& InKit, const FName InPrimitive) : Owner(InKit), Primitive(InPrimitive) {}

			virtual void OnStart(FHtnAgentContext&) override
			{
				Owner.Note(TEXT("OnStart:") + Primitive.ToString());
			}

			virtual EHtnTaskStatus Tick(FHtnAgentContext&) override
			{
				Owner.Note(TEXT("Tick:") + Primitive.ToString());
				return Owner.Next(Primitive);
			}

			virtual void OnEnd(FHtnAgentContext&, const EHtnTaskStatus Status) override
			{
				Owner.Note(FString::Printf(TEXT("OnEnd:%s:%s"), *Primitive.ToString(), LexToString(Status)));
			}

			virtual void OnAbort(FHtnAgentContext&) override
			{
				Owner.Note(TEXT("OnAbort:") + Primitive.ToString());
			}

		private:
			FAgentTestKit& Owner;
			FName Primitive;
		};

		void Define(FHtnNativeConditionListBuilder& Conditions, const FRequirement& Requirement)
		{
			for (const TPair<FName, FHtnWorldValue>& Condition : Requirement.Conditions)
			{
				Conditions.Is(Condition.Key, Condition.Value);
			}
		}
	} // namespace Kit

	FHtnWorldValue Yes()
	{
		return FHtnWorldValue::FromBool(true);
	}

	FHtnWorldValue No()
	{
		return FHtnWorldValue::FromBool(false);
	}

	FHtnWorldValue Num(const int64 Value)
	{
		return FHtnWorldValue::FromInt(Value);
	}

	FSub Prim(const FName Id, TArray<FRequirement> Preconditions, TArray<FChange> Effects)
	{
		return FSub{false, Id, MoveTemp(Preconditions), MoveTemp(Effects)};
	}

	FSub Call(const FName Id)
	{
		return FSub{true, Id, {}, {}};
	}

	FCompoundSpec Patrol()
	{
		return FCompoundSpec{TEXT("patrol"), {FMethodSpec{TEXT("patrol.loop"), {}, {}, {Prim(TEXT("walk")), Prim(TEXT("look"))}}}};
	}

	FCompoundSpec Enter()
	{
		return FCompoundSpec{TEXT("enter"), {FMethodSpec{TEXT("enter.walk_in"), {}, {}, {Prim(TEXT("walk")), Prim(TEXT("open_door"), {ExecutionTests::Requires(TEXT("door_locked"), No())})}}}};
	}

	FCompoundSpec ReachExit()
	{
		const FRequirement Dangerous = ExecutionTests::Requires(TEXT("route_is_dangerous"), Yes());
		return FCompoundSpec{TEXT("reach_exit"),
		                     {FMethodSpec{TEXT("reach_exit.safe_route"), {Dangerous}, {Dangerous}, {Prim(TEXT("take_detour")), Prim(TEXT("cross_detour"))}},
		                      FMethodSpec{TEXT("reach_exit.direct"), {ExecutionTests::Requires(TEXT("route_is_dangerous"), No())}, {}, {Prim(TEXT("walk_direct"))}}}};
	}

	FCompoundSpec Watch()
	{
		const FRequirement Calm = ExecutionTests::Requires(TEXT("alarm_raised"), No());
		return FCompoundSpec{TEXT("watch"),
		                     {FMethodSpec{TEXT("watch.calm"), {Calm}, {Calm}, {Prim(TEXT("idle"))}},
		                      FMethodSpec{TEXT("watch.alert"), {ExecutionTests::Requires(TEXT("alarm_raised"), Yes())}, {}, {Prim(TEXT("run"))}}}};
	}

	FCompoundSpec Sequence(const FName Id, TArray<FSub> Subtasks)
	{
		return FCompoundSpec{Id, {FMethodSpec{FName(*(Id.ToString() + TEXT(".only"))), {}, {}, MoveTemp(Subtasks)}}};
	}

	FCompoundSpec Impossible()
	{
		return FCompoundSpec{TEXT("impossible"), {FMethodSpec{TEXT("impossible.never"), {ExecutionTests::Requires(TEXT("never"), Yes())}, {}, {Prim(TEXT("walk"))}}}};
	}

	FCompoundSpec Wander()
	{
		return FCompoundSpec{TEXT("wander"),
		                     {FMethodSpec{TEXT("wander.left"), {}, {}, {Prim(TEXT("left"))}}, FMethodSpec{TEXT("wander.right"), {}, {}, {Prim(TEXT("right"))}},
		                      FMethodSpec{TEXT("wander.stay"), {}, {}, {Prim(TEXT("stay"))}}}};
	}

	TArray<FName> StandardKeys()
	{
		return {TEXT("noise"), TEXT("alarm_raised"), TEXT("door_open"), TEXT("door_locked"), TEXT("at_goal"), TEXT("never"), TEXT("has_key"), TEXT("route_is_dangerous")};
	}

	TSharedRef<const FHtnNativeDomain> BuildDomain(const TArray<FCompoundSpec>& Compounds, const TArray<FRequirement>& Constraints, const TArray<FName>& Keys)
	{
		FHtnNativeDomainBuilder Builder(TEXT("Test"), TEXT("test"));
		for (const FName Key : Keys)
		{
			Builder.Key(Key);
		}
		for (const FRequirement& Constraint : Constraints)
		{
			Builder.AddConstraint(Constraint.Name, [&Constraint](FHtnNativeConditionListBuilder& Conditions)
			{
				Kit::Define(Conditions, Constraint);
			});
		}
		TSet<FName> Declared;
		for (const FCompoundSpec& Compound : Compounds)
		{
			FHtnNativeCompoundBuilder CompoundBuilder = Builder.Compound(Compound.Id.ToString(), Compound.Id);
			for (const FMethodSpec& Spec : Compound.Methods)
			{
				FHtnNativeMethodBuilder Method = CompoundBuilder.Method(Spec.Id.ToString(), Spec.Id);
				for (const FRequirement& Requirement : Spec.Preconditions)
				{
					Method.Condition(Requirement.Name, [&Requirement](FHtnNativeConditionListBuilder& Conditions)
					{
						Kit::Define(Conditions, Requirement);
					});
				}
				for (const FRequirement& Requirement : Spec.Invariants)
				{
					Method.Invariant(Requirement.Name, [&Requirement](FHtnNativeConditionListBuilder& Conditions)
					{
						Kit::Define(Conditions, Requirement);
					});
				}
				for (const FSub& Sub : Spec.Subtasks)
				{
					if (Sub.bCompound)
					{
						Method.Call(Sub.Id.ToString());
						continue;
					}
					if (Declared.Contains(Sub.Id))
					{
						Method.UsePrimitive(Sub.Id.ToString());
						continue;
					}
					Declared.Add(Sub.Id);
					FHtnNativePrimitiveBuilder Primitive = Method.Action(Sub.Id.ToString(), Sub.Id);
					Primitive.Do(FName(*(TEXT("test.") + Sub.Id.ToString())));
					for (const FRequirement& Requirement : Sub.Preconditions)
					{
						Primitive.Condition(Requirement.Name, [&Requirement](FHtnNativeConditionListBuilder& Conditions)
						{
							Kit::Define(Conditions, Requirement);
						});
					}
					for (const FChange& Change : Sub.Effects)
					{
						Primitive.Effect(Change.Name, Change.Type, [&Change](FHtnNativeEffectListBuilder& Effects)
						{
							Effects.Set(Change.Key, Change.Value);
						});
					}
				}
			}
		}
		THtnResult<TSharedRef<const FHtnNativeDomain>> Built = Builder.Build();
		checkf(Built.HasValue(), TEXT("The test domain does not build: %s"), Built.HasError() ? *Built.GetError().ToString() : TEXT(""));
		return Built.StealValue();
	}

	TFunction<double()> SteppingClock(const double MillisecondsPerCall)
	{
		return [MillisecondsPerCall, Calls = int64(0)]() mutable
		{
			return MillisecondsPerCall / 1000.0 * static_cast<double>(Calls++);
		};
	}

	TSharedRef<FHtnPlanningQueue> MakeQueue(const int32 MaxPlans, const double Milliseconds, TFunction<double()> Clock)
	{
		THtnResult<TSharedRef<FHtnPlanningQueue>> Made = FHtnPlanningQueue::Make(MaxPlans, Milliseconds, MoveTemp(Clock));
		checkf(Made.HasValue(), TEXT("The test queue was rejected: %s"), Made.HasError() ? *Made.GetError().ToString() : TEXT(""));
		return Made.StealValue();
	}

	int32 ProcessFrame(FHtnPlanningQueue& Queue)
	{
		const THtnResult<int32> Built = Queue.ProcessFrame();
		return Built.HasValue() ? Built.GetValue() : INDEX_NONE;
	}

	FAgentTestKit::~FAgentTestKit()
	{
		AgentPtr.Reset();
	}

	void FAgentTestKit::Script(const FName Primitive, TArray<EHtnTaskStatus> Statuses)
	{
		Scripts.Add(Primitive, FScript{MoveTemp(Statuses), 0});
	}

	void FAgentTestKit::Set(const FName Key, const FHtnWorldValue& Value)
	{
		if (!Context.IsValid())
		{
			Pending.Emplace(Key, Value);
			return;
		}
		const FHtnVoidResult Written = Context->GetBlackboard().Set(Key, Value);
		checkf(Written.HasValue(), TEXT("Key '%s' is not interned in the test domain."), *Key.ToString());
	}

	bool FAgentTestKit::Has(const FName Key) const
	{
		return Context->GetBlackboard().Contains(Key);
	}

	FHtnWorldValue FAgentTestKit::Get(const FName Key) const
	{
		FHtnWorldValue Value;
		Context->GetBlackboard().TryGet(Key, Value);
		return Value;
	}

	FHtnAgent& FAgentTestKit::Agent(const TArray<FCompoundSpec>& Roots, const FKitOptions& Options, TSharedPtr<IHtnMethodSelectionStrategy> Strategy)
	{
		TArray<FRequirement> Constraints;
		if (Options.Goal.IsSet())
		{
			Constraints.Add(Options.Goal.GetValue());
		}
		TArray<FName> Ids;
		for (const FCompoundSpec& Root : Roots)
		{
			Ids.Add(Root.Id);
		}
		return AgentOver(BuildDomain(Roots, Constraints), Ids, Options, MoveTemp(Strategy));
	}

	FHtnAgent& FAgentTestKit::AgentOver(const TSharedRef<const FHtnNativeDomain>& InDomain, const TArray<FName>& Roots, const FKitOptions& Options,
	                                    TSharedPtr<IHtnMethodSelectionStrategy> Strategy)
	{
		Domain = InDomain;
		const TSharedRef<FHtnActionRegistry> Registry = MakeShared<FHtnActionRegistry>();
		for (const FHtnNativePrimitive& Primitive : InDomain->GetPrimitives())
		{
			if (Primitive.ActionId.IsNone() || Registry->Contains(Primitive.ActionId))
			{
				continue;
			}
			const FName PrimitiveId = Primitive.Id;
			static_cast<void>(Registry->Register(Primitive.ActionId, [this, PrimitiveId]()
			{
				++Created;
				return TUniquePtr<FHtnAction>(MakeUnique<Kit::FScriptedAction>(*this, PrimitiveId));
			}));
		}
		Context = MakeShared<FHtnAgentContext>(AgentId, FHtnNativeWorldState(InDomain));
		for (const TPair<FName, FHtnWorldValue>& Entry : Pending)
		{
			Set(Entry.Key, Entry.Value);
		}
		Pending.Reset();
		TArray<FHtnNativeTaskRef> Refs;
		for (const FName Id : Roots)
		{
			Refs.Add(FHtnNativeTaskRef::Compound(InDomain->FindCompound(Id)));
		}
		FHtnAgentOptions AgentOptions;
		if (Options.Goal.IsSet())
		{
			AgentOptions.Goal = InDomain->FindConstraint(Options.Goal->Name);
		}
		AgentOptions.StallLimit = Options.StallLimit;
		AgentOptions.bValidateOnlyWhenChanged = Options.bValidateOnlyWhenChanged;
		AgentOptions.PlanningQueue = Options.PlanningQueue;
		AgentOptions.Authority = Options.Authority;
		FHtnAgentTestHooks Hooks;
		Hooks.Validate = [this](const FHtnExecutablePlan&, const FHtnNativeWorldState&)
		{
			++Validations;
			return FHtnVoidResult(MakeValue());
		};
		TUniquePtr<FHtnPlanner> Planner = MakeUnique<FHtnPlanner>(InDomain, Strategy.IsValid() ? Strategy.ToSharedRef() : TSharedRef<IHtnMethodSelectionStrategy>(MakeShared<FHtnDepthFirstStrategy>()));
		THtnResult<TUniquePtr<FHtnAgent>> Made = FHtnAgent::Create(MoveTemp(Planner), Registry, Context.ToSharedRef(), MoveTemp(Refs), MoveTemp(AgentOptions), MoveTemp(Hooks));
		checkf(Made.HasValue(), TEXT("The test agent was not created: %s"), Made.HasError() ? *Made.GetError().ToString() : TEXT(""));
		AgentPtr = Made.StealValue();
		Subscriptions.Add(AgentPtr->OnTicked().Subscribe([this](const FHtnAgentTickResult& Result)
		{
			Ticks.Add(Result);
		}));
		Subscriptions.Add(AgentPtr->OnPlanChanged().Subscribe([this](const FHtnPlanChange& Change)
		{
			Changes.Add(Change);
		}));
		Subscriptions.Add(AgentPtr->OnStopped().Subscribe([this](const EHtnAgentStopReason& Reason)
		{
			Stops.Add(Reason);
		}));
		Subscriptions.Add(AgentPtr->OnBlackboardChanged().Subscribe([this](const TSharedRef<const FHtnNativeWorldState>& Snapshot)
		{
			Snapshots.Add(Snapshot);
		}));
		return *AgentPtr;
	}

	void FAgentTestKit::DestroyAgent()
	{
		AgentPtr.Reset();
	}

	FHtnAgentTickResult FAgentTestKit::Tick()
	{
		THtnResult<FHtnAgentTickResult> Result = AgentPtr->Tick();
		if (Result.HasError())
		{
			LastError = Result.StealError();
			return FHtnAgentTickResult();
		}
		LastError.Reset();
		return Result.StealValue();
	}

	FHtnAgentTickResult FAgentTestKit::TickTimes(const int32 Count)
	{
		FHtnAgentTickResult Last;
		for (int32 Index = 0; Index < Count; ++Index)
		{
			Last = Tick();
		}
		return Last;
	}

	FHtnNativeTaskRef FAgentTestKit::Root(const FName Id) const
	{
		return FHtnNativeTaskRef::Compound(Domain->FindCompound(Id));
	}

	FString FAgentTestKit::Id(const int32 Task) const
	{
		return Task == INDEX_NONE ? FString() : Domain->GetPrimitives()[Task].Id.ToString();
	}

	TArray<FString> FAgentTestKit::Ids(const TConstArrayView<int32> Tasks) const
	{
		TArray<FString> Result;
		for (const int32 Task : Tasks)
		{
			Result.Add(Id(Task));
		}
		return Result;
	}

	int32 FAgentTestKit::Count(const FString& Entry) const
	{
		int32 Found = 0;
		for (const FString& Logged : Log)
		{
			Found += Logged == Entry ? 1 : 0;
		}
		return Found;
	}

	bool FAgentTestKit::Logged(const FString& Entry) const
	{
		return Count(Entry) > 0;
	}

	EHtnTaskStatus FAgentTestKit::Next(const FName Primitive)
	{
		FScript* Found = Scripts.Find(Primitive);
		if (Found == nullptr || Found->Next >= Found->Statuses.Num())
		{
			return EHtnTaskStatus::Success;
		}
		return Found->Statuses[Found->Next++];
	}
} // namespace UE::HtnGraph::Private::AgentTests
