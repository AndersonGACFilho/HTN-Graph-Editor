#include "Core/Execution/HtnTestPlans.h"

#include "HtnError.h"
#include "Native/HtnNativeCompoundBuilder.h"
#include "Native/HtnNativeConditionListBuilder.h"
#include "Native/HtnNativeDomainBuilder.h"
#include "Native/HtnNativeEffectListBuilder.h"
#include "Native/HtnNativeMethod.h"
#include "Native/HtnNativeMethodBuilder.h"
#include "Native/HtnNativePrimitiveBuilder.h"
#include "Native/HtnNativeTaskRef.h"
#include "Planning/HtnDepthFirstStrategy.h"
#include "Planning/HtnPlanner.h"
#include "Planning/HtnPlanningResult.h"
#include "Templates/Function.h"

namespace UE::HtnGraph::Private::ExecutionTests
{
	namespace
	{
		FHtnWorldValue Yes()
		{
			return FHtnWorldValue::FromBool(true);
		}

		template <typename BuilderType>
		void AddConditions(BuilderType& Builder, const FRequirement& Requirement)
		{
			Builder.Condition(Requirement.Name, [&Requirement](FHtnNativeConditionListBuilder& Conditions)
			{
				for (const TPair<FName, FHtnWorldValue>& Condition : Requirement.Conditions)
				{
					Conditions.Is(Condition.Key, Condition.Value);
				}
			});
		}

		void AddInvariant(FHtnNativeMethodBuilder& Builder, const FRequirement& Requirement)
		{
			Builder.Invariant(Requirement.Name, [&Requirement](FHtnNativeConditionListBuilder& Conditions)
			{
				for (const TPair<FName, FHtnWorldValue>& Condition : Requirement.Conditions)
				{
					Conditions.Is(Condition.Key, Condition.Value);
				}
			});
		}

		/** Builds Define's domain, plans Root from the state of Entries, and keeps the plan's tasks and records. */
		FExecutionCase Planned(const TArray<FName>& Keys, TFunctionRef<void(FHtnNativeDomainBuilder&)> Define, const FName Root,
		                       const TArray<TPair<FName, FHtnWorldValue>>& Entries)
		{
			FExecutionCase Result;
			FHtnNativeDomainBuilder Builder(TEXT("Test"), TEXT("test"));
			for (const FName Key : Keys)
			{
				Builder.Key(Key);
			}
			Define(Builder);
			THtnResult<TSharedRef<const FHtnNativeDomain>> Built = Builder.Build();
			if (Built.HasError())
			{
				Result.Error = Built.GetError().ToString();
				return Result;
			}
			const TSharedRef<const FHtnNativeDomain> Domain = Built.StealValue();
			FHtnPlanner Planner(Domain, MakeShared<FHtnDepthFirstStrategy>());
			const TUniquePtr<FHtnNativeWorldState> State = FExecutionCase{Domain}.State(Entries);
			const FHtnNativeTaskRef Roots[] = {FHtnNativeTaskRef::Compound(Domain->FindCompound(Root))};
			THtnResult<FHtnPlanningResult> Plan = Planner.Plan(Roots, *State);
			if (Plan.HasError())
			{
				Result.Error = Plan.GetError().ToString();
				return Result;
			}
			Result.Domain = Domain;
			Result.Tasks = Plan.GetValue().Tasks;
			Result.Records = Plan.GetValue().Decompositions;
			return Result;
		}
	} // namespace

	FRequirement Requires(const FName Key, const FHtnWorldValue& Value)
	{
		FRequirement Requirement;
		Requirement.Name = FString::Printf(TEXT("%s is %s"), *Key.ToString(), *Value.ToString());
		Requirement.Conditions.Emplace(Key, Value);
		return Requirement;
	}

	FChange SetTo(const FName Key, const FHtnWorldValue& Value, const EHtnEffectType Type)
	{
		FChange Change;
		Change.Name = TEXT("Set ") + Key.ToString();
		Change.Key = Key;
		Change.Value = Value;
		Change.Type = Type;
		return Change;
	}

	FExecutionCase FExecutionCase::Make(const TArray<FTaskSpec>& TaskSpecs, const TArray<FRecordSpec>& RecordSpecs, const TArray<FName>& Keys)
	{
		FHtnNativeDomainBuilder Builder(TEXT("Test"), TEXT("test"));
		for (const FName Key : Keys)
		{
			Builder.Key(Key);
		}
		FHtnNativeMethodBuilder Holder = Builder.Compound(TEXT("holder"), TEXT("holder")).Method(TEXT("holder.all"), TEXT("holder.all"));
		for (const FTaskSpec& Task : TaskSpecs)
		{
			FHtnNativePrimitiveBuilder Primitive = Holder.Action(Task.Id.ToString(), Task.Id);
			Primitive.Do(FName(*(TEXT("test.") + Task.Id.ToString())));
			for (const FRequirement& Requirement : Task.Preconditions)
			{
				AddConditions(Primitive, Requirement);
			}
			for (const FChange& Change : Task.Effects)
			{
				Primitive.Effect(Change.Name, Change.Type, [&Change](FHtnNativeEffectListBuilder& Effects)
				{
					if (Change.bNot)
					{
						Effects.Not(Change.Key);
					}
					else
					{
						Effects.Set(Change.Key, Change.Value);
					}
				});
			}
		}
		for (const FRecordSpec& Record : RecordSpecs)
		{
			FHtnNativeMethodBuilder Method = Builder.Compound(Record.Compound, FName(*Record.Compound)).Method(Record.Method, FName(*(Record.Compound + TEXT(".") + Record.Method)));
			for (const FRequirement& Requirement : Record.Preconditions)
			{
				AddConditions(Method, Requirement);
			}
			for (const FRequirement& Requirement : Record.Invariants)
			{
				AddInvariant(Method, Requirement);
			}
		}
		FExecutionCase Result;
		THtnResult<TSharedRef<const FHtnNativeDomain>> Built = Builder.Build();
		if (Built.HasError())
		{
			Result.Error = Built.GetError().ToString();
			return Result;
		}
		Result.Domain = Built.StealValue();
		for (const FTaskSpec& Task : TaskSpecs)
		{
			Result.Tasks.Add(Result.Domain->FindPrimitive(Task.Id));
		}
		for (const FRecordSpec& Record : RecordSpecs)
		{
			const int32 Method = Result.Domain->FindMethod(FName(*(Record.Compound + TEXT(".") + Record.Method)));
			Result.Records.Emplace(Method, Result.Domain->FindCompound(FName(*Record.Compound)), Record.Start, Record.End, Record.Depth, TArray<int32>{Method}, 0,
			                       Record.bOpened);
		}
		return Result;
	}

	TUniquePtr<FHtnNativeWorldState> FExecutionCase::State(const TArray<TPair<FName, FHtnWorldValue>>& Entries) const
	{
		TUniquePtr<FHtnNativeWorldState> State = MakeUnique<FHtnNativeWorldState>(Domain.ToSharedRef());
		for (const TPair<FName, FHtnWorldValue>& Entry : Entries)
		{
			static_cast<void>(State->Set(Entry.Key, Entry.Value));
		}
		return State;
	}

	FHtnExecutablePlan FExecutionCase::Plan() const
	{
		if (!IsValid())
		{
			return FHtnExecutablePlan();
		}
		TArray<FHtnMethodDecomposition> Closed;
		for (const FHtnMethodDecomposition& Record : Records)
		{
			Closed.Add(Record.Rebased(Record.GetStartIndex(), Record.GetEndIndex(), false));
		}
		THtnResult<FHtnExecutablePlan> Made = FHtnExecutablePlan::Make(Domain.ToSharedRef(), Tasks, MoveTemp(Closed));
		return Made.HasValue() ? Made.StealValue() : FHtnExecutablePlan();
	}

	FString FExecutionCase::CompoundId(const int32 Compound) const
	{
		return Compound == INDEX_NONE ? FString(TEXT("-")) : Domain->GetCompounds()[Compound].Id.ToString();
	}

	FString FExecutionCase::MethodId(const int32 Method) const
	{
		return Method == INDEX_NONE ? FString(TEXT("-")) : Domain->GetMethods()[Method].Id.ToString();
	}

	FString FExecutionCase::RecordText(const FHtnMethodDecomposition& Record) const
	{
		return FString::Printf(TEXT("%s [%d,%d) depth %d %s"), *MethodId(Record.GetMethod()), Record.GetStartIndex(), Record.GetEndIndex(), Record.GetDepth(),
		                       Record.IsOpened() ? TEXT("opened") : TEXT("closed"));
	}

	FString FExecutionCase::RecordsText(const TConstArrayView<FHtnMethodDecomposition> InRecords) const
	{
		TArray<FString> Texts;
		for (const FHtnMethodDecomposition& Record : InRecords)
		{
			Texts.Add(RecordText(Record));
		}
		return FString::Join(Texts, TEXT("; "));
	}

	FString FExecutionCase::KeysText(const TConstArrayView<FName> Keys)
	{
		TArray<FString> Texts;
		for (const FName Key : Keys)
		{
			Texts.Add(Key.ToString());
		}
		return FString::Join(Texts, TEXT(", "));
	}

	FHtnExecutablePlan At(const FHtnExecutablePlan& Plan, const int32 Executed, const bool bStarted)
	{
		FHtnExecutablePlan Result = Plan;
		for (int32 Index = 0; Index < Executed; ++Index)
		{
			Result = Result.Advance();
		}
		return bStarted ? Result.StartCurrent() : Result;
	}

	FExecutionCase PlannedCaseThree()
	{
		return Planned({TEXT("route_is_dangerous")}, [](FHtnNativeDomainBuilder& B)
		{
			FHtnNativeCompoundBuilder Exit = B.Compound(TEXT("reach_exit"), TEXT("reach_exit"));
			FHtnNativeMethodBuilder Safe = Exit.Method(TEXT("safe_route"), TEXT("reach_exit.safe_route"));
			AddConditions(Safe, Requires(TEXT("route_is_dangerous"), Yes()));
			AddInvariant(Safe, Requires(TEXT("route_is_dangerous"), Yes()));
			Safe.Action(TEXT("take_detour"), TEXT("take_detour"));
			Safe.Action(TEXT("cross_detour"), TEXT("cross_detour"));
			Exit.Method(TEXT("direct_route"), TEXT("reach_exit.direct_route")).Action(TEXT("walk_out"), TEXT("walk_out"));
		}, TEXT("reach_exit"), {{TEXT("route_is_dangerous"), Yes()}});
	}

	FExecutionCase PlannedCaseFour()
	{
		return Planned({TEXT("has_crowbar")}, [](FHtnNativeDomainBuilder& B)
		{
			B.Compound(TEXT("loot"), TEXT("loot")).Method(TEXT("both"), TEXT("loot.both")).Call(TEXT("loot_room_a")).Call(TEXT("loot_room_b"));
			FHtnNativePrimitiveBuilder Open = B.Compound(TEXT("loot_room_a"), TEXT("loot_room_a")).Method(TEXT("open"), TEXT("loot_room_a.open")).Action(TEXT("open_crate"), TEXT("open_crate"));
			AddConditions(Open, Requires(TEXT("has_crowbar"), Yes()));
			B.Compound(TEXT("loot_room_b"), TEXT("loot_room_b")).Method(TEXT("pry"), TEXT("loot_room_b.pry")).UsePrimitive(TEXT("open_crate"));
		}, TEXT("loot"), {{TEXT("has_crowbar"), Yes()}});
	}

	FExecutionCase PlannedCaseSix()
	{
		return Planned({TEXT("enemy_visible")}, [](FHtnNativeDomainBuilder& B)
		{
			FHtnNativeMethodBuilder Hide = B.Compound(TEXT("take_cover"), TEXT("take_cover")).Method(TEXT("run_and_hide"), TEXT("take_cover.run_and_hide"));
			AddConditions(Hide, Requires(TEXT("enemy_visible"), Yes()));
			Hide.Action(TEXT("run_to_cover"), TEXT("run_to_cover"));
			Hide.Action(TEXT("crouch"), TEXT("crouch"));
		}, TEXT("take_cover"), {{TEXT("enemy_visible"), Yes()}});
	}

	FExecutionCase PlannedCaseSeven()
	{
		return Planned({TEXT("armed")}, [](FHtnNativeDomainBuilder& B)
		{
			B.Compound(TEXT("attack"), TEXT("attack")).Method(TEXT("go"), TEXT("attack.go")).Call(TEXT("approach")).Call(TEXT("ensure_armed")).Call(TEXT("strike_target"));
			B.Compound(TEXT("approach"), TEXT("approach")).Method(TEXT("walk"), TEXT("approach.walk")).Action(TEXT("walk"), TEXT("walk"));
			FHtnNativeCompoundBuilder Armed = B.Compound(TEXT("ensure_armed"), TEXT("ensure_armed"));
			FHtnNativeMethodBuilder Already = Armed.Method(TEXT("already_armed"), TEXT("ensure_armed.already_armed"));
			AddConditions(Already, Requires(TEXT("armed"), Yes()));
			Armed.Method(TEXT("arm"), TEXT("ensure_armed.arm")).Action(TEXT("arm"), TEXT("arm"));
			B.Compound(TEXT("strike_target"), TEXT("strike_target")).Method(TEXT("strike"), TEXT("strike_target.strike")).Action(TEXT("strike"), TEXT("strike"));
		}, TEXT("attack"), {{TEXT("armed"), Yes()}});
	}

	FExecutionCase PlannedCaseTen()
	{
		return Planned({TEXT("is_night")}, [](FHtnNativeDomainBuilder& B)
		{
			FHtnNativeMethodBuilder Night = B.Compound(TEXT("patrol"), TEXT("patrol")).Method(TEXT("night_shift"), TEXT("patrol.night_shift"));
			AddInvariant(Night, Requires(TEXT("is_night"), Yes()));
			Night.Call(TEXT("check_area"));
			FHtnNativeMethodBuilder Sweep = B.Compound(TEXT("check_area"), TEXT("check_area")).Method(TEXT("sweep"), TEXT("check_area.sweep"));
			AddInvariant(Sweep, Requires(TEXT("is_night"), Yes()));
			Sweep.Action(TEXT("walk_north"), TEXT("walk_north"));
			Sweep.Action(TEXT("walk_south"), TEXT("walk_south"));
		}, TEXT("patrol"), {{TEXT("is_night"), Yes()}});
	}
} // namespace UE::HtnGraph::Private::ExecutionTests
