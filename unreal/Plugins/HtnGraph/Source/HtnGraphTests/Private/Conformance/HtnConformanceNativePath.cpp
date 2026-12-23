#include "Conformance/HtnConformanceNativePath.h"

#include "Containers/Map.h"
#include "Containers/Set.h"
#include "Dom/JsonObject.h"
#include "Dom/JsonValue.h"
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
