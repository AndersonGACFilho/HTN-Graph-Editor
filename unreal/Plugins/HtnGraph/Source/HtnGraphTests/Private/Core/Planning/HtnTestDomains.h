#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "Containers/UnrealString.h"
#include "HtnError.h"
#include "Native/HtnNativeCompoundBuilder.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeDomainBuilder.h"
#include "Native/HtnNativeEffectListBuilder.h"
#include "Native/HtnNativeConditionListBuilder.h"
#include "Native/HtnNativePrimitiveBuilder.h"
#include "Native/HtnNativeTaskRef.h"
#include "Templates/Function.h"
#include "Native/HtnNativeMethod.h"
#include "Native/HtnNativeMethodBuilder.h"
#include "Native/HtnNativeWorldState.h"
#include "Native/HtnNativeWorldStateView.h"
#include "Planning/HtnMethodSelectionStrategy.h"
#include "Templates/SharedPointer.h"
#include "Templates/UniquePtr.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

namespace UE::HtnGraph::Private::PlanningTests
{
	/**
	 * Small domains for the strategy specs (the C# TestDomains): one compound with its methods, a state of the
	 * domain, and the compound's methods in port order.
	 */
	struct FStrategyDomain
	{
		TSharedPtr<const FHtnNativeDomain> Domain;
		TUniquePtr<FHtnNativeWorldState> State;
		int32 Compound = INDEX_NONE;
		TArray<int32> Methods;
		/** Why the domain did not build; empty when it did. */
		FString Error;

		/** One compound "pick" with methods pick.m0 ... pick.m(Count-1), each calling primitive step<i>; Keys are interned. */
		static FStrategyDomain Pick(const int32 Count, const TArray<FName>& Keys = {})
		{
			FHtnNativeDomainBuilder Builder(TEXT("Test"), TEXT("test"));
			for (const FName Key : Keys)
			{
				Builder.Key(Key);
			}
			FHtnNativeCompoundBuilder Pick = Builder.Compound(TEXT("Pick"), TEXT("pick"));
			for (int32 Index = 0; Index < Count; ++Index)
			{
				Pick.Method(FString::Printf(TEXT("M%d"), Index), FName(*FString::Printf(TEXT("pick.m%d"), Index)))
				    .Action(FString::Printf(TEXT("Step %d"), Index), FName(*FString::Printf(TEXT("step%d"), Index)));
			}
			return Finish(Builder, TEXT("pick"));
		}

		/** One compound whose methods "<Compound>.<Name>" have no subtasks (C# conformance case 9). */
		static FStrategyDomain Named(const TCHAR* CompoundId, const TArray<FString>& Names, const TArray<FName>& Keys = {})
		{
			FHtnNativeDomainBuilder Builder(TEXT("Test"), TEXT("test"));
			for (const FName Key : Keys)
			{
				Builder.Key(Key);
			}
			FHtnNativeCompoundBuilder Declared = Builder.Compound(CompoundId, FName(CompoundId));
			for (const FString& Name : Names)
			{
				Declared.Method(Name, FName(*(FString(CompoundId) + TEXT(".") + Name)));
			}
			return Finish(Builder, CompoundId);
		}

		bool IsValid() const { return Domain.IsValid(); }

		/** Orders Input (every method by default) with Strategy: the method IDs joined with ", ", or the error text. */
		FString OrderText(IHtnMethodSelectionStrategy& Strategy, const TArray<int32>* Input = nullptr, const int32 Depth = 0) const
		{
			TArray<int32> Ordered;
			const FHtnVoidResult Result = Strategy.OrderMethods(*Domain, Compound, Input != nullptr ? *Input : Methods, Depth, State->GetView(), Ordered);
			if (Result.HasError())
			{
				return Result.GetError().ToString();
			}
			TArray<FString> Ids;
			for (const int32 Method : Ordered)
			{
				Ids.Add(Domain->GetMethods()[Method].Id.ToString());
			}
			return FString::Join(Ids, TEXT(", "));
		}

		/** "a | b | c": the orders of several calls. */
		static FString JoinOrders(const TArray<FString>& Orders) { return FString::Join(Orders, TEXT(" | ")); }

		/** Values as "0.9, 0.1, 0.5" (shortest round-trip text). */
		static FString Values(const TConstArrayView<double> Values)
		{
			TArray<FString> Texts;
			for (const double Value : Values)
			{
				Texts.Add(FString::Printf(TEXT("%.17g"), Value));
			}
			return FString::Join(Texts, TEXT(", "));
		}

		/** Indices as "0, 1, 2". */
		static FString Indices(const TConstArrayView<int32> Indices)
		{
			TArray<FString> Texts;
			for (const int32 Index : Indices)
			{
				Texts.Add(FString::FromInt(Index));
			}
			return FString::Join(Texts, TEXT(", "));
		}

	private:
		static FStrategyDomain Finish(FHtnNativeDomainBuilder& Builder, const TCHAR* CompoundId)
		{
			FStrategyDomain Result;
			THtnResult<TSharedRef<const FHtnNativeDomain>> Built = Builder.Build();
			if (Built.HasError())
			{
				Result.Error = Built.GetError().ToString();
				return Result;
			}
			Result.Domain = Built.StealValue();
			Result.State = MakeUnique<FHtnNativeWorldState>(Result.Domain.ToSharedRef());
			Result.Compound = Result.Domain->FindCompound(FName(CompoundId));
			for (const FHtnNativeMethod& Method : Result.Domain->GetMethods())
			{
				if (Method.Compound == Result.Compound)
				{
					Result.Methods.Add(Method.Index);
				}
			}
			return Result;
		}
	};
	/**
	 * A planning domain built through the adapter's builder and a state of it (the C# TestDomains and the
	 * domains of the C# planner tests): key-door, backtracking, recursive loop, counter loop, empty method,
	 * roots and the others the planner, event, trace and cost specs use.
	 */
	struct FPlanDomain
	{
		TSharedPtr<const FHtnNativeDomain> Domain;
		TUniquePtr<FHtnNativeWorldState> State;
		/** Why the domain did not build; empty when it did. */
		FString Error;

		bool IsValid() const { return Domain.IsValid(); }

		/** Builds with Define on a builder named "Test", keys Keys interned. */
		static FPlanDomain Make(const TArray<FName>& Keys, TFunctionRef<void(FHtnNativeDomainBuilder&)> Define)
		{
			FHtnNativeDomainBuilder Builder(TEXT("Test"), TEXT("test"));
			for (const FName Key : Keys)
			{
				Builder.Key(Key);
			}
			Define(Builder);
			FPlanDomain Result;
			THtnResult<TSharedRef<const FHtnNativeDomain>> Built = Builder.Build();
			if (Built.HasError())
			{
				Result.Error = Built.GetError().ToString();
				return Result;
			}
			Result.Domain = Built.StealValue();
			Result.State = MakeUnique<FHtnNativeWorldState>(Result.Domain.ToSharedRef());
			return Result;
		}

		/** Writes a value at a key interned when building. */
		FPlanDomain& Set(const FName Key, const FHtnWorldValue& Value)
		{
			if (IsValid())
			{
				static_cast<void>(State->Set(Key, Value));
			}
			return *this;
		}

		/** The compound with this ID, else the primitive. */
		FHtnNativeTaskRef Task(const FName Id) const
		{
			const int32 Compound = Domain->FindCompound(Id);
			return Compound != INDEX_NONE ? FHtnNativeTaskRef::Compound(Compound) : FHtnNativeTaskRef::Primitive(Domain->FindPrimitive(Id));
		}

		/** "go_to_key, pickup_key": IDs of primitives. */
		FString TaskIds(const TConstArrayView<int32> Tasks) const
		{
			TArray<FString> Ids;
			for (const int32 Task : Tasks)
			{
				Ids.Add(Domain->GetPrimitives()[Task].Id.ToString());
			}
			return FString::Join(Ids, TEXT(", "));
		}

		/** "pick.m0, pick.m1": IDs of methods. */
		FString MethodIds(const TConstArrayView<int32> Methods) const
		{
			TArray<FString> Ids;
			for (const int32 Method : Methods)
			{
				Ids.Add(Domain->GetMethods()[Method].Id.ToString());
			}
			return FString::Join(Ids, TEXT(", "));
		}

		/** The ID of a root, compound or primitive task. */
		FString TaskId(const FHtnNativeTaskRef& Task) const
		{
			if (Task.Index == INDEX_NONE)
			{
				return TEXT("<none>");
			}
			return Task.Kind == EHtnTaskKind::Compound ? Domain->GetCompounds()[Task.Index].Id.ToString() : Domain->GetPrimitives()[Task.Index].Id.ToString();
		}

		/** C# TestDomains.Is: "key = value" as a named precondition. */
		template <typename BuilderType>
		static BuilderType& Is(BuilderType& Builder, const FName Key, const FHtnWorldValue& Value, const TCHAR* Text)
		{
			Builder.Condition(FString::Printf(TEXT("%s is %s"), *Key.ToString(), Text), [Key, Value](FHtnNativeConditionListBuilder& Conditions)
			{
				Conditions.Is(Key, Value);
			});
			return Builder;
		}

		/** C# TestDomains.Set: the effect "key = value". */
		static FHtnNativePrimitiveBuilder& Sets(FHtnNativePrimitiveBuilder& Builder, const FName Key, const FHtnWorldValue& Value, const TCHAR* Text,
		                                        const EHtnEffectType Type = EHtnEffectType::PlanOnly)
		{
			Builder.Effect(FString::Printf(TEXT("Set %s %s"), *Key.ToString(), Text), Type, [Key, Value](FHtnNativeEffectListBuilder& Effects)
			{
				Effects.Set(Key, Value);
			});
			return Builder;
		}

		/** The key-door domain of conformance case 1 with its state (C# TestDomains.KeyDoor and KeyDoorState). */
		static FPlanDomain KeyDoor()
		{
			const FHtnWorldValue Yes = FHtnWorldValue::FromBool(true);
			const FHtnWorldValue No = FHtnWorldValue::FromBool(false);
			FPlanDomain Result = Make({TEXT("has_key"), TEXT("door_open"), TEXT("at_goal")}, [&](FHtnNativeDomainBuilder& B)
			{
				FHtnNativeMethodBuilder Escape = B.Compound(TEXT("escape"), TEXT("escape")).Method(TEXT("escape.prepare_and_exit"), TEXT("escape.prepare_and_exit"));
				Escape.Call(TEXT("ensure_has_key")).Call(TEXT("ensure_door_open"));
				FHtnNativePrimitiveBuilder Goal = Escape.Action(TEXT("go_to_goal"), TEXT("go_to_goal"));
				Goal.Do(TEXT("test.go_to_goal"));
				Is(Goal, TEXT("door_open"), Yes, TEXT("True"));
				Sets(Goal, TEXT("at_goal"), Yes, TEXT("True"));
				FHtnNativeCompoundBuilder Key = B.Compound(TEXT("ensure_has_key"), TEXT("ensure_has_key"));
				FHtnNativeMethodBuilder Already = Key.Method(TEXT("ensure_has_key.already_has_key"), TEXT("ensure_has_key.already_has_key"));
				Is(Already, TEXT("has_key"), Yes, TEXT("True"));
				FHtnNativeMethodBuilder Acquire = Key.Method(TEXT("ensure_has_key.acquire_key"), TEXT("ensure_has_key.acquire_key"));
				Is(Acquire, TEXT("has_key"), No, TEXT("False"));
				Acquire.Action(TEXT("go_to_key"), TEXT("go_to_key")).Do(TEXT("test.go_to_key"));
				FHtnNativePrimitiveBuilder Pickup = Acquire.Action(TEXT("pickup_key"), TEXT("pickup_key"));
				Pickup.Do(TEXT("test.pickup_key"));
				Sets(Pickup, TEXT("has_key"), Yes, TEXT("True"));
				FHtnNativeCompoundBuilder Door = B.Compound(TEXT("ensure_door_open"), TEXT("ensure_door_open"));
				FHtnNativeMethodBuilder Open = Door.Method(TEXT("ensure_door_open.already_open"), TEXT("ensure_door_open.already_open"));
				Is(Open, TEXT("door_open"), Yes, TEXT("True"));
				FHtnNativeMethodBuilder OpenDoor = Door.Method(TEXT("ensure_door_open.open_door"), TEXT("ensure_door_open.open_door"));
				Is(OpenDoor, TEXT("door_open"), No, TEXT("False"));
				OpenDoor.Action(TEXT("go_to_door"), TEXT("go_to_door")).Do(TEXT("test.go_to_door"));
				FHtnNativePrimitiveBuilder OpenIt = OpenDoor.Action(TEXT("open_door"), TEXT("open_door"));
				OpenIt.Do(TEXT("test.open_door"));
				Is(OpenIt, TEXT("has_key"), Yes, TEXT("True"));
				Sets(OpenIt, TEXT("door_open"), Yes, TEXT("True"));
			});
			return MoveTemp(Result.Set(TEXT("has_key"), No).Set(TEXT("door_open"), No).Set(TEXT("at_goal"), No));
		}

		/** A compound "loop" whose only method is [step, loop] (C# TestDomains.Loop). */
		static FPlanDomain Loop()
		{
			return Make({}, [](FHtnNativeDomainBuilder& B)
			{
				B.Compound(TEXT("loop"), TEXT("loop")).Method(TEXT("loop.again"), TEXT("loop.again")).Action(TEXT("step"), TEXT("step")).End().Call(TEXT("loop"));
			});
		}

		/** Count while counter < 5, stop at 5 (C# TestDomains.CounterLoop), counter at 0. */
		static FPlanDomain CounterLoop()
		{
			FPlanDomain Result = Make({TEXT("counter")}, [](FHtnNativeDomainBuilder& B)
			{
				FHtnNativeCompoundBuilder Count = B.Compound(TEXT("count"), TEXT("count"));
				Count.Method(TEXT("count.stop"), TEXT("count.stop")).Condition(TEXT("Reached"), [](FHtnNativeConditionListBuilder& C)
				{
					C.GreaterOrEqual(TEXT("counter"), FHtnWorldValue::FromInt(5));
				});
				FHtnNativeMethodBuilder Again = Count.Method(TEXT("count.again"), TEXT("count.again"));
				Again.Condition(TEXT("Below"), [](FHtnNativeConditionListBuilder& C)
				{
					C.Less(TEXT("counter"), FHtnWorldValue::FromInt(5));
				});
				Again.Action(TEXT("step"), TEXT("step")).Effect(TEXT("Increment"), EHtnEffectType::PlanOnly, [](FHtnNativeEffectListBuilder& E)
				{
					E.Add(TEXT("counter"), FHtnWorldValue::FromInt(1));
				});
				Again.Call(TEXT("count"));
			});
			return MoveTemp(Result.Set(TEXT("counter"), FHtnWorldValue::FromInt(0)));
		}

		/** gather.water [water: fetch_water (wet), boil (has_pot)], gather.berries [pick_berries] (the backtracking domain). */
		static FPlanDomain Backtracking()
		{
			return Make({TEXT("wet"), TEXT("has_pot")}, [](FHtnNativeDomainBuilder& B)
			{
				FHtnNativeCompoundBuilder Gather = B.Compound(TEXT("gather"), TEXT("gather"));
				Gather.Method(TEXT("gather.water"), TEXT("gather.water")).Call(TEXT("water"));
				Gather.Method(TEXT("gather.berries"), TEXT("gather.berries")).Action(TEXT("pick_berries"), TEXT("pick_berries"));
				FHtnNativeMethodBuilder Fetch = B.Compound(TEXT("water"), TEXT("water")).Method(TEXT("water.fetch"), TEXT("water.fetch"));
				FHtnNativePrimitiveBuilder FetchWater = Fetch.Action(TEXT("fetch_water"), TEXT("fetch_water"));
				Sets(FetchWater, TEXT("wet"), FHtnWorldValue::FromBool(true), TEXT("True"));
				FHtnNativePrimitiveBuilder Boil = Fetch.Action(TEXT("boil"), TEXT("boil"));
				Is(Boil, TEXT("has_pot"), FHtnWorldValue::FromBool(true), TEXT("True"));
			});
		}

		/** The gather compound of conformance case 9: water needs a bucket; berries, wood and stone are free. */
		static FPlanDomain Gather()
		{
			return Make({TEXT("has_bucket")}, [](FHtnNativeDomainBuilder& B)
			{
				FHtnNativeCompoundBuilder Gather = B.Compound(TEXT("gather"), TEXT("gather"));
				FHtnNativePrimitiveBuilder Bucket = Gather.Method(TEXT("gather.water"), TEXT("gather.water")).Action(TEXT("use_bucket"), TEXT("use_bucket"));
				Is(Bucket, TEXT("has_bucket"), FHtnWorldValue::FromBool(true), TEXT("True"));
				Gather.Method(TEXT("gather.berries"), TEXT("gather.berries")).Action(TEXT("pick_berries"), TEXT("pick_berries"));
				Gather.Method(TEXT("gather.wood"), TEXT("gather.wood")).Action(TEXT("chop"), TEXT("chop"));
				Gather.Method(TEXT("gather.stone"), TEXT("gather.stone")).Action(TEXT("mine"), TEXT("mine"));
			});
		}

		/** door.push [push (open)]. */
		static FPlanDomain Blocked()
		{
			return Make({TEXT("open")}, [](FHtnNativeDomainBuilder& B)
			{
				FHtnNativePrimitiveBuilder Push = B.Compound(TEXT("door"), TEXT("door")).Method(TEXT("door.push"), TEXT("door.push")).Action(TEXT("push"), TEXT("push"));
				Is(Push, TEXT("open"), FHtnWorldValue::FromBool(true), TEXT("True"));
			});
		}

		/** r1.go [a], r2.go (open) [b] and, with three roots, r3.go [c]. */
		static FPlanDomain Roots(const int32 Count = 3)
		{
			return Make({TEXT("open")}, [Count](FHtnNativeDomainBuilder& B)
			{
				B.Compound(TEXT("r1"), TEXT("r1")).Method(TEXT("r1.go"), TEXT("r1.go")).Action(TEXT("a"), TEXT("a"));
				FHtnNativeMethodBuilder R2 = B.Compound(TEXT("r2"), TEXT("r2")).Method(TEXT("r2.go"), TEXT("r2.go"));
				Is(R2, TEXT("open"), FHtnWorldValue::FromBool(true), TEXT("True"));
				R2.Action(TEXT("b"), TEXT("b"));
				if (Count > 2)
				{
					B.Compound(TEXT("r3"), TEXT("r3")).Method(TEXT("r3.go"), TEXT("r3.go")).Action(TEXT("c"), TEXT("c"));
				}
			});
		}

		/** done.nothing [] (an empty method). */
		static FPlanDomain EmptyMethod()
		{
			return Make({}, [](FHtnNativeDomainBuilder& B)
			{
				B.Compound(TEXT("done"), TEXT("done")).Method(TEXT("done.nothing"), TEXT("done.nothing"));
			});
		}

		/** One compound "pick" with methods pick.m0 ... pick.m(Count-1), each calling one primitive. */
		static FPlanDomain Pick(const int32 Count)
		{
			return Make({}, [Count](FHtnNativeDomainBuilder& B)
			{
				FHtnNativeCompoundBuilder Pick = B.Compound(TEXT("Pick"), TEXT("pick"));
				for (int32 Index = 0; Index < Count; ++Index)
				{
					Pick.Method(FString::Printf(TEXT("M%d"), Index), FName(*FString::Printf(TEXT("pick.m%d"), Index)))
					    .Action(FString::Printf(TEXT("Step %d"), Index), FName(*FString::Printf(TEXT("step%d"), Index)));
				}
			});
		}
	};
} // namespace UE::HtnGraph::Private::PlanningTests
