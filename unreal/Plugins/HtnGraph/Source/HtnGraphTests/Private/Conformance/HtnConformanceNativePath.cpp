#include "Conformance/HtnConformanceNativePath.h"

#include "Containers/Map.h"
#include "Containers/Set.h"
#include "Dom/JsonObject.h"
#include "Dom/JsonValue.h"
#include "Execution/HtnAction.h"
#include "Execution/HtnActionRegistry.h"
#include "Execution/HtnAgent.h"
#include "Execution/HtnAgentContext.h"
#include "Math/UnrealMathUtility.h"
#include "Native/HtnNativeConditionListBuilder.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeDomainBuilder.h"
#include "Native/HtnNativeEffectListBuilder.h"
#include "Planning/HtnDeclaredHeuristicStrategy.h"
#include "Planning/HtnDepthFirstStrategy.h"
#include "Planning/HtnPlanner.h"
#include "Planning/HtnPlanningCostRecorder.h"
#include "Native/HtnNativeWorldState.h"
#include "World/HtnOperatorSymbols.h"
#include "World/HtnWorldValue.h"

namespace UE::HtnGraph::Private::ConformanceNativePath
{
	/** The strategy kinds the native path builds (those of the C# harness). */
	constexpr const TCHAR* StrategyKinds[] = {TEXT("depthFirst"), TEXT("declaredHeuristic")};

	/** Library names of the episode's goal and terminal conditions. */
	constexpr const TCHAR* GoalConstraint = TEXT("conformance goal");
	constexpr const TCHAR* TerminalConstraint = TEXT("conformance terminal");

	FHtnWorldValue ToValue(const FHtnScenarioValue& Value)
	{
		switch (Value.Kind)
		{
		case EHtnScenarioValueKind::Bool:
			return FHtnWorldValue::FromBool(Value.BoolValue);
		case EHtnScenarioValueKind::Int:
			return FHtnWorldValue::FromInt(Value.IntValue);
		case EHtnScenarioValueKind::Float:
			return FHtnWorldValue::FromFloat(Value.FloatValue);
		case EHtnScenarioValueKind::String:
			return FHtnWorldValue::FromString(Value.StringValue);
		}
		return FHtnWorldValue();
	}

	void AddConditions(FHtnNativeConditionListBuilder& Builder, const TArray<FHtnScenarioCondition>& Conditions)
	{
		for (const FHtnScenarioCondition& Condition : Conditions)
		{
			EHtnConditionOperator Op = EHtnConditionOperator::Equal;
			FHtnOperatorSymbols::TryParseCondition(Condition.Operator, Op);
			Builder.AddCondition(Condition.Key, Op, ToValue(Condition.Expected));
		}
	}

	FString Text(const TArray<FString>& Tasks, const TArray<FString>& Records, const FString& Stats, const FString& Cost)
	{
		FString Result = FString::Printf(TEXT("tasks: %s; records: %s; stats: %s"), *FString::Join(Tasks, TEXT(", ")), *FString::Join(Records, TEXT(", ")), *Stats);
		return Cost.IsEmpty() ? Result : Result + TEXT("; cost: ") + Cost;
	}

	FString JsonText(const TSharedPtr<FJsonValue>& Value)
	{
		FString Result;
		if (Value.IsValid() && Value->Type == EJson::Number)
		{
			return FString::Printf(TEXT("%lld"), static_cast<long long>(Value->AsNumber()));
		}
		return Value.IsValid() && Value->TryGetString(Result) ? Result : FString(TEXT("?"));
	}

	/** "a, b" from a JSON array of strings. */
	FString JsonList(const TSharedPtr<FJsonObject>& Object, const TCHAR* Field)
	{
		TArray<FString> Items;
		const TArray<TSharedPtr<FJsonValue>>* Values = nullptr;
		if (Object.IsValid() && Object->TryGetArrayField(Field, Values))
		{
			for (const TSharedPtr<FJsonValue>& Value : *Values)
			{
				Items.Add(JsonText(Value));
			}
		}
		return FString::Join(Items, TEXT(", "));
	}

	FString StatsText(const FString& Feasible, const FString& Tried, const int64 Backtracks, const int64 MaxDepth)
	{
		return FString::Printf(TEXT("feasible [%s] tried [%s] backtracks %lld depth %lld"), *Feasible, *Tried, static_cast<long long>(Backtracks), static_cast<long long>(MaxDepth));
	}

	FString CostText(const int64 Plans, const int64 Feasible, const int64 Tried, const int64 Backtracks, const int64 MaxDepth, const int64 Decisions)
	{
		return FString::Printf(TEXT("plans %lld feasible %lld tried %lld backtracks %lld depth %lld decisions %lld"), static_cast<long long>(Plans), static_cast<long long>(Feasible),
		                       static_cast<long long>(Tried), static_cast<long long>(Backtracks), static_cast<long long>(MaxDepth), static_cast<long long>(Decisions));
	}

	/** Whether the fixture builds exactly one plan, so its cost is the first plan's. */
	bool SinglePlan(const FHtnScenario& Scenario)
	{
		const TSharedPtr<FJsonObject>* Cost = nullptr;
		double Plans = 0;
		return Scenario.Expected.IsValid() && Scenario.Expected->TryGetObjectField(TEXT("cost"), Cost) && (*Cost)->TryGetNumberField(TEXT("plansBuilt"), Plans) && Plans == 1;
	}

	/** The scenario's strategy, as the C# harness builds it. */
	TSharedRef<IHtnMethodSelectionStrategy> MakeStrategy(const FHtnScenario& Scenario)
	{
		if (Scenario.Strategy.Kind != TEXT("declaredHeuristic"))
		{
			return MakeShared<FHtnDepthFirstStrategy>();
		}
		TMap<FName, FHtnMethodScore> Scores;
		for (const FHtnScenarioScore& Score : Scenario.Strategy.Scores)
		{
			Scores.Add(Score.MethodId, Score.Constant.IsSet() ? FHtnMethodScores::Constant(Score.Constant.GetValue()) : FHtnMethodScores::FromKey(Score.StateKey));
		}
		return MakeShared<FHtnDeclaredHeuristicStrategy>(Scores);
	}

	/** The scenario's domain through the adapter's builder, or the build error. */
	THtnResult<TSharedRef<const FHtnNativeDomain>> BuildDomain(const FHtnScenario& Scenario)
	{
		const FHtnScenarioDomain& Data = Scenario.Domain;
		FHtnNativeDomainBuilder Builder(Scenario.Id.Replace(TEXT("-"), TEXT(" ")), TEXT("conformance"));
		for (const TPair<FName, FHtnScenarioValue>& Entry : Scenario.InitialState)
		{
			Builder.Key(Entry.Key);
		}
		// A native blackboard holds only the domain's keys: the scripted sensor's keys are interned too.
		for (const FHtnScenarioChange& Change : Scenario.Changes)
		{
			for (const TPair<FName, FHtnScenarioValue>& Fact : Change.Facts)
			{
				Builder.Key(Fact.Key);
			}
		}
		// The episode's goal and terminal conditions, evaluated by the harness (not by the agent).
		if (!Scenario.Goal.IsEmpty())
		{
			Builder.AddConstraint(GoalConstraint, [&Scenario](FHtnNativeConditionListBuilder& Conditions)
			{
				AddConditions(Conditions, Scenario.Goal);
			});
		}
		if (!Scenario.Terminal.IsEmpty())
		{
			Builder.AddConstraint(TerminalConstraint, [&Scenario](FHtnNativeConditionListBuilder& Conditions)
			{
				AddConditions(Conditions, Scenario.Terminal);
			});
		}
		TMap<FName, FHtnNativeCompoundBuilder> Compounds;
		for (const FHtnScenarioCompound& Compound : Data.Compounds)
		{
			Compounds.Add(Compound.Id, Builder.Compound(Compound.Id.ToString(), Compound.Id));
		}
		TSet<FName> Declared;
		for (const FHtnScenarioCompound& Compound : Data.Compounds)
		{
			for (const FHtnScenarioMethod& Method : Compound.Methods)
			{
				const FString MethodId = Method.Id.ToString();
				FHtnNativeMethodBuilder MethodBuilder = Compounds.FindChecked(Compound.Id).Method(MethodId, Method.Id);
				if (!Method.Preconditions.IsEmpty())
				{
					MethodBuilder.Condition(MethodId + TEXT(" pre"), [&Method](FHtnNativeConditionListBuilder& Conditions)
					{
						AddConditions(Conditions, Method.Preconditions);
					});
				}
				if (!Method.Invariants.IsEmpty())
				{
					MethodBuilder.Invariant(MethodId + TEXT(" inv"), [&Method](FHtnNativeConditionListBuilder& Conditions)
					{
						AddConditions(Conditions, Method.Invariants);
					});
				}
				for (const FName Subtask : Method.Subtasks)
				{
					const FString SubtaskId = Subtask.ToString();
					if (Compounds.Contains(Subtask))
					{
						MethodBuilder.Call(SubtaskId);
						continue;
					}
					if (Declared.Contains(Subtask))
					{
						MethodBuilder.UsePrimitive(SubtaskId);
						continue;
					}
					Declared.Add(Subtask);
					const FHtnScenarioPrimitive* Primitive = Data.Primitives.FindByPredicate([Subtask](const FHtnScenarioPrimitive& Candidate)
					{
						return Candidate.Id == Subtask;
					});
					FHtnNativePrimitiveBuilder PrimitiveBuilder = MethodBuilder.Action(SubtaskId, Subtask);
					PrimitiveBuilder.Do(FName(*(TEXT("conformance.") + SubtaskId)));
					if (Primitive == nullptr)
					{
						continue;
					}
					if (!Primitive->Preconditions.IsEmpty())
					{
						PrimitiveBuilder.Condition(SubtaskId + TEXT(" pre"), [Primitive](FHtnNativeConditionListBuilder& Conditions)
						{
							AddConditions(Conditions, Primitive->Preconditions);
						});
					}
					if (!Primitive->Effects.IsEmpty())
					{
						PrimitiveBuilder.Effect(SubtaskId + TEXT(" eff"), EHtnEffectType::PlanAndExecute, [Primitive](FHtnNativeEffectListBuilder& Effects)
						{
							for (const FHtnScenarioEffect& Effect : Primitive->Effects)
							{
								EHtnEffectOperator Op = EHtnEffectOperator::Set;
								FHtnOperatorSymbols::TryParseEffect(Effect.Operator, Op);
								Effects.AddEffect(Effect.Key, Op, Effect.Value.IsSet() ? ToValue(Effect.Value.GetValue()) : FHtnWorldValue());
							}
						});
					}
				}
			}
		}
		return Builder.Build();
	}
} // namespace UE::HtnGraph::Private::ConformanceNativePath

FString FHtnConformanceNativePath::DisabledReason(const FHtnScenario& Scenario)
{
	using namespace UE::HtnGraph::Private::ConformanceNativePath;
	const FString Kind = Scenario.Strategy.Kind.IsEmpty() ? FString(TEXT("depthFirst")) : Scenario.Strategy.Kind;
	for (const TCHAR* Supported : StrategyKinds)
	{
		if (Kind == Supported)
		{
			return FString();
		}
	}
	return NotImplemented;
}

FString FHtnConformanceNativePath::Run(const FHtnScenario& Scenario)
{
	using namespace UE::HtnGraph::Private::ConformanceNativePath;
	THtnResult<TSharedRef<const FHtnNativeDomain>> Built = BuildDomain(Scenario);
	if (Built.HasError())
	{
		return Built.GetError().ToString();
	}
	const TSharedRef<const FHtnNativeDomain> Domain = Built.StealValue();
	FHtnNativeWorldState State(Domain);
	for (const TPair<FName, FHtnScenarioValue>& Entry : Scenario.InitialState)
	{
		const FHtnVoidResult Written = State.Set(Entry.Key, ToValue(Entry.Value));
		if (Written.HasError())
		{
			return Written.GetError().ToString();
		}
	}
	TArray<FHtnNativeTaskRef> Roots;
	for (const FName Root : Scenario.Domain.Roots)
	{
		const int32 Compound = Domain->FindCompound(Root);
		Roots.Add(Compound != INDEX_NONE ? FHtnNativeTaskRef::Compound(Compound) : FHtnNativeTaskRef::Primitive(Domain->FindPrimitive(Root)));
	}
	FHtnPlannerOptions Options;
	if (Scenario.MaxDepth.IsSet())
	{
		THtnResult<FHtnPlannerOptions> Made = FHtnPlannerOptions::Make(Scenario.MaxDepth.GetValue());
		if (Made.HasError())
		{
			return Made.GetError().ToString();
		}
		Options = Made.GetValue();
	}
	FHtnPlanner Planner(Domain, MakeStrategy(Scenario), Options);
	FHtnPlanningCostRecorder Recorder;
	const FHtnEventSubscriptionSet Attached = Recorder.Attach(Planner);
	FString Stats;
	const FHtnEventSubscription StatsSubscription = Planner.OnPlanBuilt().Subscribe([&Stats](const FHtnPlanningStats& Payload)
	{
		TArray<FString> Feasible;
		TArray<FString> Tried;
		for (const FName Id : Payload.FeasibleMethodIds)
		{
			Feasible.Add(Id.ToString());
		}
		for (const FName Id : Payload.TriedMethodIds)
		{
			Tried.Add(Id.ToString());
		}
		Stats = StatsText(FString::Join(Feasible, TEXT(", ")), FString::Join(Tried, TEXT(", ")), Payload.Backtracks, Payload.MaxDepth);
	});
	const THtnResult<FHtnPlanningResult> Planned = Planner.Plan(Roots, State);
	if (Planned.HasError())
	{
		return Planned.GetError().ToString();
	}
	TArray<FString> Tasks;
	for (const int32 Task : Planned.GetValue().Tasks)
	{
		Tasks.Add(Domain->GetPrimitives()[Task].Id.ToString());
	}
	auto MethodList = [&Domain](const TConstArrayView<int32> Methods)
	{
		TArray<FString> Ids;
		for (const int32 Method : Methods)
		{
			Ids.Add(Domain->GetMethods()[Method].Id.ToString());
		}
		return FString::Join(Ids, TEXT(", "));
	};
	TArray<FString> Records;
	for (const FHtnMethodDecomposition& Record : Planned.GetValue().Decompositions)
	{
		Records.Add(FString::Printf(TEXT("%s %s [%d,%d) %d candidates [%s] failed [%s]"), *Domain->GetMethods()[Record.GetMethod()].Id.ToString(),
		                            *Domain->GetCompounds()[Record.GetCompoundTask()].Id.ToString(), Record.GetStartIndex(), Record.GetEndIndex(), Record.GetDepth(),
		                            *MethodList(Record.GetCandidates()), *MethodList(Record.GetFailed())));
	}
	const FHtnPlanningCost Cost = Recorder.Snapshot();
	return Text(Tasks, Records, Stats,
	            SinglePlan(Scenario) ? CostText(Cost.PlansBuilt, Cost.FeasibleMethods, Cost.TriedMethods, Cost.Backtracks, Cost.MaxDepth, Cost.Decisions) : FString());
}

FString FHtnConformanceNativePath::Expected(const FHtnScenario& Scenario)
{
	using namespace UE::HtnGraph::Private::ConformanceNativePath;
	TArray<FString> Tasks;
	TArray<FString> Records;
	const TArray<TSharedPtr<FJsonValue>>* Ticks = nullptr;
	const TSharedPtr<FJsonObject>* FirstTick = nullptr;
	const TArray<TSharedPtr<FJsonValue>>* Planned = nullptr;
	if (Scenario.Expected.IsValid() && Scenario.Expected->TryGetArrayField(TEXT("ticksLog"), Ticks) && !Ticks->IsEmpty() && (*Ticks)[0]->TryGetObject(FirstTick) && (*FirstTick)->TryGetArrayField(TEXT("planned"), Planned))
	{
		for (const TSharedPtr<FJsonValue>& Task : *Planned)
		{
			Tasks.Add(JsonText(Task));
		}
	}
	const TArray<TSharedPtr<FJsonValue>>* Plans = nullptr;
	const TArray<TSharedPtr<FJsonValue>>* FirstPlan = nullptr;
	if (Scenario.Expected.IsValid() && Scenario.Expected->TryGetArrayField(TEXT("plans"), Plans) && !Plans->IsEmpty() && (*Plans)[0]->TryGetArray(FirstPlan))
	{
		for (const TSharedPtr<FJsonValue>& Entry : *FirstPlan)
		{
			const TSharedPtr<FJsonObject>* Record = nullptr;
			if (!Entry->TryGetObject(Record))
			{
				continue;
			}
			Records.Add(FString::Printf(TEXT("%s %s [%s,%s) %s candidates [%s] failed [%s]"), *JsonText((*Record)->TryGetField(TEXT("method"))),
			                            *JsonText((*Record)->TryGetField(TEXT("compound"))), *JsonText((*Record)->TryGetField(TEXT("start"))),
			                            *JsonText((*Record)->TryGetField(TEXT("end"))), *JsonText((*Record)->TryGetField(TEXT("depth"))), *JsonList(*Record, TEXT("candidates")),
			                            *JsonList(*Record, TEXT("failed"))));
		}
	}
	FString Stats;
	const TArray<TSharedPtr<FJsonValue>>* AllStats = nullptr;
	const TSharedPtr<FJsonObject>* FirstStats = nullptr;
	if (Scenario.Expected.IsValid() && Scenario.Expected->TryGetArrayField(TEXT("planStats"), AllStats) && !AllStats->IsEmpty() && (*AllStats)[0]->TryGetObject(FirstStats))
	{
		Stats = StatsText(JsonList(*FirstStats, TEXT("feasible")), JsonList(*FirstStats, TEXT("tried")), static_cast<int64>((*FirstStats)->GetNumberField(TEXT("backtracks"))),
		                  static_cast<int64>((*FirstStats)->GetNumberField(TEXT("maxDepth"))));
	}
	FString Cost;
	const TSharedPtr<FJsonObject>* CostObject = nullptr;
	if (SinglePlan(Scenario) && Scenario.Expected->TryGetObjectField(TEXT("cost"), CostObject))
	{
		auto Field = [CostObject](const TCHAR* Name)
		{
			return static_cast<int64>((*CostObject)->GetNumberField(Name));
		};
		Cost = CostText(Field(TEXT("plansBuilt")), Field(TEXT("feasible")), Field(TEXT("tried")), Field(TEXT("backtracks")), Field(TEXT("maxDepth")), Field(TEXT("decisions")));
	}
	return Text(Tasks, Records, Stats, Cost);
}

namespace UE::HtnGraph::Private::ConformanceNativePath
{
	/** Discount of the span returns (C# SpanReturnCalculator.Gamma). */
	constexpr double Gamma = 0.99;

	/** The statuses scripted for one primitive, shared by every instance of its action (C# ScriptedAction's queue). */
	struct FScript
	{
		TArray<EHtnTaskStatus> Statuses;
		int32 Next = 0;
	};

	/** A scripted action: each Tick returns the next scripted status, then Success (C# ScriptedAction). */
	class FScriptedAction final : public FHtnAction
	{
	public:
		explicit FScriptedAction(TSharedRef<FScript> InScript) : Script(MoveTemp(InScript)) {}

		virtual EHtnTaskStatus Tick(FHtnAgentContext&) override
		{
			return Script->Next < Script->Statuses.Num() ? Script->Statuses[Script->Next++] : EHtnTaskStatus::Success;
		}

	private:
		TSharedRef<FScript> Script;
	};

	EHtnTaskStatus ParseStatus(const FString& Text)
	{
		if (Text == TEXT("running"))
		{
			return EHtnTaskStatus::Running;
		}
		return Text == TEXT("failure") ? EHtnTaskStatus::Failure : EHtnTaskStatus::Success;
	}

	TSharedRef<FJsonValue> JsonString(const FString& Text)
	{
		return MakeShared<FJsonValueString>(Text);
	}

	TSharedRef<FJsonValue> JsonNumber(const double Number)
	{
		return MakeShared<FJsonValueNumber>(Number);
	}

	TSharedRef<FJsonValue> JsonNull()
	{
		return MakeShared<FJsonValueNull>();
	}

	TSharedRef<FJsonValue> JsonIds(const TArray<FString>& Ids)
	{
		TArray<TSharedPtr<FJsonValue>> Values;
		for (const FString& Id : Ids)
		{
			Values.Add(JsonString(Id));
		}
		return MakeShared<FJsonValueArray>(Values);
	}

	/** Runs one scenario through FHtnAgent and records its result in the fixture's shape (C# PluginConformanceHarness.Episode). */
	class FEpisode
	{
	public:
		explicit FEpisode(const FHtnScenario& InScenario) : Scenario(InScenario) {}

		TSharedRef<FJsonObject> Run()
		{
			THtnResult<TSharedRef<const FHtnNativeDomain>> Built = BuildDomain(Scenario);
			if (Built.HasError())
			{
				return Failed(Built.GetError());
			}
			Domain = Built.StealValue();
			GoalId = Domain->FindConstraint(GoalConstraint);
			TerminalId = Domain->FindConstraint(TerminalConstraint);
			FHtnPlannerOptions Options;
			if (Scenario.MaxDepth.IsSet())
			{
				THtnResult<FHtnPlannerOptions> Made = FHtnPlannerOptions::Make(Scenario.MaxDepth.GetValue());
				if (Made.HasError())
				{
					return Failed(Made.GetError());
				}
				Options = Made.GetValue();
			}
			TUniquePtr<FHtnPlanner> Planner = MakeUnique<FHtnPlanner>(Domain.ToSharedRef(), MakeStrategy(Scenario), Options);
			PlannerSubscriptions = Recorder.Attach(*Planner);
			PlannerSubscriptions.Add(Planner->OnPlanBuilt().Subscribe([this](const FHtnPlanningStats& Stats)
			{
				OnPlanBuilt(Stats);
			}));
			PlannerSubscriptions.Add(Planner->OnPlanDecided().Subscribe([this](const TArray<FHtnMethodDecomposition>& Records)
			{
				OnPlanDecided(Records);
			}));
			const TSharedRef<FHtnAgentContext> Context = MakeShared<FHtnAgentContext>(FName(*Scenario.Id), FHtnNativeWorldState(Domain.ToSharedRef()));
			Blackboard = &Context->GetBlackboard();
			for (const TPair<FName, FHtnScenarioValue>& Fact : Scenario.InitialState)
			{
				const FHtnVoidResult Written = Blackboard->Set(Fact.Key, ToValue(Fact.Value));
				if (Written.HasError())
				{
					return Failed(Written.GetError());
				}
			}
			ApplyChanges(0);
			TArray<FHtnNativeTaskRef> Roots;
			for (const FName Root : Scenario.Domain.Roots)
			{
				const int32 Compound = Domain->FindCompound(Root);
				Roots.Add(Compound != INDEX_NONE ? FHtnNativeTaskRef::Compound(Compound) : FHtnNativeTaskRef::Primitive(Domain->FindPrimitive(Root)));
			}
			FHtnAgentOptions AgentOptions;
			AgentOptions.StallLimit = Scenario.StallLimit;
			THtnResult<TUniquePtr<FHtnAgent>> Created = FHtnAgent::Create(MoveTemp(Planner), Actions(), Context, MoveTemp(Roots), MoveTemp(AgentOptions));
			if (Created.HasError())
			{
				return Failed(Created.GetError());
			}
			Agent = Created.StealValue();
			if (!Scenario.Rewards.IsEmpty())
			{
				bReturns = true;
				AgentSubscriptions.Add(Agent->OnPlanChanged().Subscribe([this](const FHtnPlanChange& Change)
				{
					OnPlanChanged(Change);
				}));
				AgentSubscriptions.Add(Agent->OnTicked().Subscribe([this](const FHtnAgentTickResult& Tick)
				{
					OnTicked(Tick);
				}));
			}
			return Loop();
		}

	private:
		TSharedRef<FJsonObject> Loop()
		{
			bool bNoPlan = false;
			bool bStalled = false;
			Evaluate();
			while (!bDone && TickNumber < Scenario.MaxTicks)
			{
				++TickNumber;
				THtnResult<FHtnAgentTickResult> Ticked = Agent->Tick();
				if (Ticked.HasError())
				{
					return Failed(Ticked.GetError());
				}
				const FHtnAgentTickResult& Tick = Ticked.GetValue();
				if (Tick.bReplanned && Tick.GetPlannedTasks().IsEmpty())
				{
					bNoPlan = true;
					break;
				}
				ApplyChanges(TickNumber);
				Evaluate();
				TickLog.Add(MakeShared<FJsonValueObject>(TickObject(Tick)));
				if (Tick.StopReason.IsSet() && Tick.StopReason.GetValue() == EHtnAgentStopReason::Stalled)
				{
					bStalled = true;
					break;
				}
			}
			CloseSegment(TEXT("end"));
			const TSharedRef<FJsonObject> Result = MakeShared<FJsonObject>();
			Result->SetStringField(TEXT("end"), bSucceeded ? TEXT("goal") : bDone  ? TEXT("failure")
			                                                            : bNoPlan  ? TEXT("no_plan")
			                                                            : bStalled ? TEXT("stall")
			                                                                       : TEXT("budget"));
			Result->SetNumberField(TEXT("ticks"), TickNumber);
			Result->SetBoolField(TEXT("succeeded"), bSucceeded);
			Result->SetArrayField(TEXT("plans"), Plans);
			Result->SetArrayField(TEXT("planStats"), PlanStats);
			const FHtnPlanningCost Cost = Recorder.Snapshot();
			const TSharedRef<FJsonObject> CostObject = MakeShared<FJsonObject>();
			CostObject->SetNumberField(TEXT("plansBuilt"), Cost.PlansBuilt);
			CostObject->SetNumberField(TEXT("replans"), Cost.GetReplans());
			CostObject->SetNumberField(TEXT("feasible"), Cost.FeasibleMethods);
			CostObject->SetNumberField(TEXT("tried"), Cost.TriedMethods);
			CostObject->SetNumberField(TEXT("backtracks"), Cost.Backtracks);
			CostObject->SetNumberField(TEXT("maxDepth"), Cost.MaxDepth);
			CostObject->SetNumberField(TEXT("decisions"), Cost.Decisions);
			Result->SetObjectField(TEXT("cost"), CostObject);
			Result->SetArrayField(TEXT("ticksLog"), TickLog);
			if (bReturns)
			{
				Result->SetArrayField(TEXT("returns"), Returns);
			}
			return Result;
		}

		/** A result whose end names the error, so every aspect reports it. */
		TSharedRef<FJsonObject> Failed(const FHtnError& Error) const
		{
			const TSharedRef<FJsonObject> Result = MakeShared<FJsonObject>();
			Result->SetStringField(TEXT("end"), TEXT("error: ") + Error.ToString());
			return Result;
		}

		TSharedRef<const FHtnActionRegistry> Actions() const
		{
			const TSharedRef<FHtnActionRegistry> Registry = MakeShared<FHtnActionRegistry>();
			for (const FHtnNativePrimitive& Primitive : Domain->GetPrimitives())
			{
				const TSharedRef<FScript> Script = MakeShared<FScript>();
				if (const TPair<FName, TArray<FString>>* Scripted = Scenario.ActionScripts.FindByPredicate([&Primitive](const TPair<FName, TArray<FString>>& Entry)
				{
					return Entry.Key == Primitive.Id;
				}))
				{
					for (const FString& Status : Scripted->Value)
					{
						Script->Statuses.Add(ParseStatus(Status));
					}
				}
				static_cast<void>(Registry->Register(Primitive.ActionId, [Script]()
				{
					return TUniquePtr<FHtnAction>(MakeUnique<FScriptedAction>(Script));
				}));
			}
			return Registry;
		}

		void ApplyChanges(const int32 Update)
		{
			for (const FHtnScenarioChange& Change : Scenario.Changes)
			{
				if (Change.Update != Update)
				{
					continue;
				}
				for (const TPair<FName, FHtnScenarioValue>& Fact : Change.Facts)
				{
					static_cast<void>(Blackboard->Set(Fact.Key, ToValue(Fact.Value)));
				}
			}
		}

		bool Holds(const int32 Constraint) const
		{
			if (Constraint == INDEX_NONE)
			{
				return false;
			}
			const THtnResult<bool> Satisfied = Blackboard->IsSatisfied(Constraint);
			return Satisfied.HasValue() && Satisfied.GetValue();
		}

		void Evaluate()
		{
			if (Holds(GoalId))
			{
				bDone = true;
				bSucceeded = true;
			}
			else if (Holds(TerminalId))
			{
				bDone = true;
			}
		}

		FString PrimitiveId(const int32 Task) const
		{
			return Domain->GetPrimitives()[Task].Id.ToString();
		}

		FString MethodId(const int32 Method) const
		{
			return Domain->GetMethods()[Method].Id.ToString();
		}

		TArray<FString> PrimitiveIds(const TConstArrayView<int32> Tasks) const
		{
			TArray<FString> Ids;
			for (const int32 Task : Tasks)
			{
				Ids.Add(PrimitiveId(Task));
			}
			return Ids;
		}

		TArray<FString> MethodIds(const TConstArrayView<int32> Methods) const
		{
			TArray<FString> Ids;
			for (const int32 Method : Methods)
			{
				Ids.Add(MethodId(Method));
			}
			return Ids;
		}

		void OnPlanBuilt(const FHtnPlanningStats& Stats)
		{
			TArray<FString> Feasible;
			TArray<FString> Tried;
			for (const FName Id : Stats.FeasibleMethodIds)
			{
				Feasible.Add(Id.ToString());
			}
			for (const FName Id : Stats.TriedMethodIds)
			{
				Tried.Add(Id.ToString());
			}
			const TSharedRef<FJsonObject> Object = MakeShared<FJsonObject>();
			Object->SetField(TEXT("feasible"), JsonIds(Feasible));
			Object->SetField(TEXT("tried"), JsonIds(Tried));
			Object->SetNumberField(TEXT("backtracks"), Stats.Backtracks);
			Object->SetNumberField(TEXT("maxDepth"), Stats.MaxDepth);
			PlanStats.Add(MakeShared<FJsonValueObject>(Object));
		}

		void OnPlanDecided(const TArray<FHtnMethodDecomposition>& Records)
		{
			TArray<TSharedPtr<FJsonValue>> Plan;
			for (const FHtnMethodDecomposition& Record : Records)
			{
				const TSharedRef<FJsonObject> Object = MakeShared<FJsonObject>();
				Object->SetStringField(TEXT("method"), MethodId(Record.GetMethod()));
				Object->SetStringField(TEXT("compound"), Domain->GetCompounds()[Record.GetCompoundTask()].Id.ToString());
				Object->SetNumberField(TEXT("start"), Record.GetStartIndex());
				Object->SetNumberField(TEXT("end"), Record.GetEndIndex());
				Object->SetNumberField(TEXT("depth"), Record.GetDepth());
				Object->SetField(TEXT("candidates"), JsonIds(MethodIds(Record.GetCandidates())));
				Object->SetField(TEXT("failed"), JsonIds(MethodIds(Record.GetFailed())));
				Plan.Add(MakeShared<FJsonValueObject>(Object));
			}
			Plans.Add(MakeShared<FJsonValueArray>(Plan));
		}

		TSharedRef<FJsonObject> TickObject(const FHtnAgentTickResult& Tick) const
		{
			const TSharedRef<FJsonObject> Object = MakeShared<FJsonObject>();
			Object->SetNumberField(TEXT("tick"), TickNumber);
			Object->SetField(TEXT("task"), Tick.Task == INDEX_NONE ? JsonNull() : JsonString(PrimitiveId(Tick.Task)));
			const TCHAR* Status = nullptr;
			if (Tick.Status.IsSet())
			{
				Status = Tick.Status.GetValue() == EHtnTaskStatus::Running ? TEXT("running") : Tick.Status.GetValue() == EHtnTaskStatus::Success ? TEXT("success")
				                                                                                                                                 : TEXT("failure");
			}
			Object->SetField(TEXT("status"), Status == nullptr ? JsonNull() : JsonString(Status));
			Object->SetBoolField(TEXT("replanned"), Tick.bReplanned);
			Object->SetField(TEXT("planned"), JsonIds(PrimitiveIds(Tick.GetPlannedTasks())));
			Object->SetField(TEXT("remaining"), JsonIds(PrimitiveIds(Tick.GetRemainingPlan())));
			if (const FHtnPlanViolation* Violation = Tick.Violation.Get())
			{
				const TSharedRef<FJsonObject> Found = MakeShared<FJsonObject>();
				Found->SetStringField(TEXT("kind"), Violation->Kind == EHtnPlanViolationKind::InfeasibleTask ? TEXT("INFEASIBLE_TASK") : TEXT("UNJUSTIFIED_METHOD"));
				Found->SetNumberField(TEXT("planIndex"), Violation->PlanIndex);
				Found->SetField(TEXT("replanTarget"), Violation->ReplanTarget == INDEX_NONE ? JsonNull() : JsonString(Domain->GetCompounds()[Violation->ReplanTarget].Id.ToString()));
				Found->SetField(TEXT("method"), Violation->Method == INDEX_NONE ? JsonNull() : JsonString(MethodId(Violation->Method)));
				TArray<FString> Keys;
				for (const FName Key : Violation->FailedConditionKeys)
				{
					Keys.Add(Key.ToString());
				}
				Found->SetField(TEXT("failedConditions"), JsonIds(Keys));
				Object->SetObjectField(TEXT("violation"), Found);
			}
			else
			{
				Object->SetField(TEXT("violation"), JsonNull());
			}
			return Object;
		}

		void OnPlanChanged(const FHtnPlanChange& Change)
		{
			CloseSegment(Change.Violation.IsValid() ? TEXT("violation") : TEXT("replan"));
			if (!Change.NewPlan.GetTasks().IsEmpty())
			{
				SegmentRecords = TArray<FHtnMethodDecomposition>(Change.NewPlan.GetDecompositions());
				SegmentRewards.Emplace();
			}
		}

		void OnTicked(const FHtnAgentTickResult& Tick)
		{
			if (Tick.Status.IsSet() && Tick.Status.GetValue() == EHtnTaskStatus::Success && SegmentRewards.IsSet())
			{
				const FName Task = Domain->GetPrimitives()[Tick.Task].Id;
				const TPair<FName, double>* Reward = Scenario.Rewards.FindByPredicate([Task](const TPair<FName, double>& Entry)
				{
					return Entry.Key == Task;
				});
				SegmentRewards->Add(Reward != nullptr ? Reward->Value : 0.0);
			}
			else if (Tick.Status.IsSet() && Tick.Status.GetValue() == EHtnTaskStatus::Failure)
			{
				CloseSegment(TEXT("failure"));
			}
		}

		/** Closes the open segment with its span returns (C# SpanReturnCalculator.Compute). */
		void CloseSegment(const TCHAR* Reason)
		{
			if (!SegmentRewards.IsSet() || !bReturns)
			{
				return;
			}
			const TArray<double>& Rewards = SegmentRewards.GetValue();
			const int32 Count = Rewards.Num();
			TArray<TSharedPtr<FJsonValue>> Entries;
			for (const FHtnMethodDecomposition& Record : SegmentRecords)
			{
				const bool bComplete = Record.GetEndIndex() <= Count;
				if (Record.GetStartIndex() >= Count && !bComplete)
				{
					continue;
				}
				const int32 Reached = FMath::Min(Record.GetEndIndex(), Count);
				double Value = 0.0;
				for (int32 Index = Record.GetStartIndex(); Index < Reached; ++Index)
				{
					Value += FMath::Pow(Gamma, static_cast<double>(Index - Record.GetStartIndex())) * Rewards[Index];
				}
				const int32 Steps = Reached - Record.GetStartIndex();
				const TSharedRef<FJsonObject> Entry = MakeShared<FJsonObject>();
				Entry->SetStringField(TEXT("method"), MethodId(Record.GetMethod()));
				Entry->SetNumberField(TEXT("value"), Value);
				Entry->SetNumberField(TEXT("steps"), Steps);
				Entry->SetNumberField(TEXT("duration"), Steps);
				Entry->SetBoolField(TEXT("complete"), bComplete);
				Entries.Add(MakeShared<FJsonValueObject>(Entry));
			}
			const TSharedRef<FJsonObject> Segment = MakeShared<FJsonObject>();
			Segment->SetStringField(TEXT("reason"), Reason);
			Segment->SetArrayField(TEXT("returns"), Entries);
			Returns.Add(MakeShared<FJsonValueObject>(Segment));
			SegmentRecords.Reset();
			SegmentRewards.Reset();
		}

		const FHtnScenario& Scenario;
		TSharedPtr<const FHtnNativeDomain> Domain;
		int32 GoalId = INDEX_NONE;
		int32 TerminalId = INDEX_NONE;
		FHtnPlanningCostRecorder Recorder;
		FHtnEventSubscriptionSet PlannerSubscriptions;
		FHtnEventSubscriptionSet AgentSubscriptions;
		FHtnNativeWorldState* Blackboard = nullptr;
		TArray<TSharedPtr<FJsonValue>> Plans;
		TArray<TSharedPtr<FJsonValue>> PlanStats;
		TArray<TSharedPtr<FJsonValue>> TickLog;
		TArray<TSharedPtr<FJsonValue>> Returns;
		TArray<FHtnMethodDecomposition> SegmentRecords;
		TOptional<TArray<double>> SegmentRewards;
		int32 TickNumber = 0;
		bool bDone = false;
		bool bSucceeded = false;
		bool bReturns = false;
		TUniquePtr<FHtnAgent> Agent;
	};
} // namespace UE::HtnGraph::Private::ConformanceNativePath

FString FHtnConformanceNativePath::ScenarioDisabledReason(const FHtnScenario& Scenario)
{
	const FString Reason = DisabledReason(Scenario);
	if (!Reason.IsEmpty())
	{
		return Reason;
	}
	return Scenario.ReplanMode == TEXT("full") ? FString() : FString(PartialReplanning);
}

FHtnScenarioResult FHtnConformanceNativePath::RunScenario(const FHtnScenario& Scenario)
{
	FHtnScenarioResult Result;
	Result.Json = UE::HtnGraph::Private::ConformanceNativePath::FEpisode(Scenario).Run();
	return Result;
}
