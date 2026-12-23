#include "Conformance/HtnConformanceNativePath.h"

#include "Containers/Map.h"
#include "Containers/Set.h"
#include "Dom/JsonObject.h"
#include "Dom/JsonValue.h"
#include "Native/HtnNativeConditionListBuilder.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeDomainBuilder.h"
#include "Native/HtnNativeEffectListBuilder.h"
#include "Native/HtnNativePlanner.h"
#include "Native/HtnNativeWorldState.h"
#include "World/HtnOperatorSymbols.h"
#include "World/HtnWorldValue.h"

namespace UE::HtnGraph::Private::ConformanceNativePath
{
	/** Fixtures whose expectations the native core can produce today (#150 rule 11). */
	constexpr const TCHAR* Supported[] = {TEXT("01-key-door-single-plan")};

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

	FString Text(const TArray<FString>& Tasks, const TArray<FString>& Records)
	{
		return FString::Printf(TEXT("tasks: %s; records: %s"), *FString::Join(Tasks, TEXT(", ")), *FString::Join(Records, TEXT(", ")));
	}

	FString JsonText(const TSharedPtr<FJsonValue>& Value)
	{
		FString Result;
		return Value.IsValid() && Value->TryGetString(Result) ? Result : FString(TEXT("?"));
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
	for (const TCHAR* Id : Supported)
	{
		if (Scenario.Id == Id)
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
	FHtnNativePlanner Planner(Domain, Scenario.MaxDepth.Get(FHtnNativePlanner::DefaultMaxDepth));
	const THtnResult<bool> Planned = Planner.Plan(State, Roots);
	if (Planned.HasError())
	{
		return Planned.GetError().ToString();
	}
	TArray<FString> Tasks;
	for (const int32 Task : Planner.GetTasks())
	{
		Tasks.Add(Domain->GetPrimitives()[Task].Id.ToString());
	}
	TArray<FString> Records;
	for (const FHtnNativeDecomposition& Record : Planner.GetRecords())
	{
		Records.Add(FString::Printf(TEXT("%s %s [%d,%d) %d"), *Domain->GetMethods()[Record.Method].Id.ToString(),
		                            *Domain->GetCompounds()[Record.Compound].Id.ToString(), Record.Start, Record.End, Record.Depth));
	}
	return Text(Tasks, Records);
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
			Records.Add(FString::Printf(TEXT("%s %s [%s,%s) %s"), *JsonText((*Record)->TryGetField(TEXT("method"))),
			                            *JsonText((*Record)->TryGetField(TEXT("compound"))), *JsonText((*Record)->TryGetField(TEXT("start"))),
			                            *JsonText((*Record)->TryGetField(TEXT("end"))), *JsonText((*Record)->TryGetField(TEXT("depth")))));
		}
	}
	return Text(Tasks, Records);
}
