#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "Containers/Map.h"
#include "Containers/UnrealString.h"
#include "HtnError.h"
#include "Native/HtnNativeConditionListBuilder.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeDomainBuilder.h"
#include "Native/HtnNativeEffectListBuilder.h"
#include "Native/HtnNativePlanner.h"
#include "Native/HtnNativeWorldState.h"
#include "Native/HtnNativeWorldStateView.h"
#include "Templates/SharedPointer.h"
#include "Templates/UniquePtr.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

namespace UE::HtnGraph::Private::NativeTests
{
	/** The plan of conformance fixture 01-key-door-single-plan (ticksLog[0].planned). */
	constexpr const TCHAR* KeyDoorTasks = TEXT("go_to_key, pickup_key, go_to_door, open_door, go_to_goal");
	/** The records of fixture 01 (plans[0]): method, compound, span and depth. */
	constexpr const TCHAR* KeyDoorRecords = TEXT("ensure_has_key.acquire_key ensure_has_key [0,2) 1; ensure_door_open.open_door ensure_door_open [2,4) 1; escape.prepare_and_exit escape [0,5) 0");

	/** One Bool fact of the fixture. */
	struct FFact
	{
		const TCHAR* Key;
		bool bValue;
	};

	/** Adds Key = Value for each fact. */
	inline void AddFacts(FHtnNativeConditionListBuilder& Conditions, const TConstArrayView<FFact> Facts)
	{
		for (const FFact& Fact : Facts)
		{
			Conditions.Is(FName(Fact.Key), FHtnWorldValue::FromBool(Fact.bValue));
		}
	}

	/** The primitive IDs of a plan, joined with ", ". */
	inline FString TaskIds(const FHtnNativeDomain& Domain, const FHtnNativePlanner& Planner)
	{
		TArray<FString> Ids;
		for (const int32 Task : Planner.GetTasks())
		{
			Ids.Add(Domain.GetPrimitives()[Task].Id.ToString());
		}
		return FString::Join(Ids, TEXT(", "));
	}

	/** The records of a plan as "method compound [start,end) depth", joined with "; ". */
	inline FString RecordTexts(const FHtnNativeDomain& Domain, const FHtnNativePlanner& Planner)
	{
		TArray<FString> Texts;
		for (const FHtnNativeDecomposition& Record : Planner.GetRecords())
		{
			Texts.Add(FString::Printf(TEXT("%s %s [%d,%d) %d"), *Domain.GetMethods()[Record.Method].Id.ToString(),
			                          *Domain.GetCompounds()[Record.Compound].Id.ToString(), Record.Start, Record.End, Record.Depth));
		}
		return FString::Join(Texts, TEXT("; "));
	}

	/** Plans one root. */
	inline THtnResult<bool> PlanRoot(FHtnNativePlanner& Planner, const FHtnNativeWorldState& State, const FHtnNativeTaskRef Root)
	{
		return Planner.Plan(State, MakeArrayView(&Root, 1));
	}

	/** The built domain, or null with the error text in OutError. */
	inline TSharedPtr<const FHtnNativeDomain> BuildOrNull(FHtnNativeDomainBuilder& Builder, FString& OutError)
	{
		THtnResult<TSharedRef<const FHtnNativeDomain>> Built = Builder.Build();
		if (Built.HasError())
		{
			OutError = Built.GetError().ToString();
			return nullptr;
		}
		return Built.StealValue();
	}

	/** The error text of a build, or "built" when it succeeds. */
	inline FString BuildErrorText(FHtnNativeDomainBuilder& Builder)
	{
		THtnResult<TSharedRef<const FHtnNativeDomain>> Built = Builder.Build();
		return Built.HasError() ? Built.GetError().ToString() : FString(TEXT("built"));
	}

	/**
	 * Conformance fixture 01-key-door-single-plan built through the adapter's builder, each precondition
	 * list an inline constraint and each effect list an inline effect set (the Unity KeyDoorNativeFixture).
	 */
	struct FKeyDoor
	{
		TSharedPtr<const FHtnNativeDomain> Domain;
		TUniquePtr<FHtnNativeWorldState> State;
		TUniquePtr<FHtnNativePlanner> Planner;
		/** Why the domain did not build; empty when it did. */
		FString Error;

		/**
		 * Builds the fixture; with AcquireKey, the precondition of ensure_has_key.acquire_key is that free
		 * logic instead of has_key = false.
		 */
		static FKeyDoor Create(FHtnNativeConstraintFunction AcquireKey = nullptr, const int32 MaxDepth = FHtnNativePlanner::DefaultMaxDepth)
		{
			struct FPrimitive
			{
				const TCHAR* Id;
				TArray<FFact> Pre;
				TArray<FFact> Eff;
			};
			const TArray<FPrimitive> Primitives = {
			    {TEXT("go_to_key"), {{TEXT("has_key"), false}}, {{TEXT("at_key"), true}, {TEXT("at_door"), false}}},
			    {TEXT("pickup_key"), {{TEXT("at_key"), true}, {TEXT("has_key"), false}}, {{TEXT("has_key"), true}}},
			    {TEXT("go_to_door"), {{TEXT("has_key"), true}, {TEXT("door_open"), false}}, {{TEXT("at_door"), true}, {TEXT("at_key"), false}}},
			    {TEXT("open_door"), {{TEXT("at_door"), true}, {TEXT("has_key"), true}, {TEXT("door_open"), false}}, {{TEXT("door_open"), true}}},
			    {TEXT("go_to_goal"), {{TEXT("door_open"), true}, {TEXT("done"), false}}, {{TEXT("done"), true}, {TEXT("at_door"), false}}},
			};
			const TArray<const TCHAR*> Compounds = {TEXT("escape"), TEXT("ensure_has_key"), TEXT("ensure_door_open")};
			const bool bCustom = static_cast<bool>(AcquireKey);

			FHtnNativeDomainBuilder Builder(TEXT("Key Door"), TEXT("key_door"));
			for (const TCHAR* Key : {TEXT("has_key"), TEXT("at_key"), TEXT("at_door"), TEXT("door_open"), TEXT("done")})
			{
				Builder.Key(FName(Key));
			}
			if (bCustom)
			{
				Builder.AddCustomConstraint(TEXT("ensure_has_key.acquire_key pre"), MoveTemp(AcquireKey));
			}
			TMap<FString, FHtnNativeCompoundBuilder> CompoundBuilders;
			for (const TCHAR* Compound : Compounds)
			{
				CompoundBuilders.Add(Compound, Builder.Compound(Compound, FName(Compound)));
			}

			TArray<FString> Declared;
			auto Method = [&](const TCHAR* Id, const TArray<FFact>& Pre, const TArray<const TCHAR*>& Subtasks)
			{
				const FString MethodId(Id);
				int32 Dot = INDEX_NONE;
				MethodId.FindChar(TEXT('.'), Dot);
				const FString CompoundId = MethodId.Left(Dot);
				FHtnNativeMethodBuilder MethodBuilder = CompoundBuilders.FindChecked(CompoundId).Method(MethodId, FName(*MethodId));
				if (bCustom && MethodId == TEXT("ensure_has_key.acquire_key"))
				{
					MethodBuilder.Condition(MethodId + TEXT(" pre"));
				}
				else
				{
					MethodBuilder.Condition(MethodId + TEXT(" pre"), [&Pre](FHtnNativeConditionListBuilder& Conditions)
					{
						AddFacts(Conditions, Pre);
					});
				}
				for (const TCHAR* Subtask : Subtasks)
				{
					if (Compounds.Contains(FString(Subtask)))
					{
						MethodBuilder.Call(Subtask);
						continue;
					}
					if (Declared.Contains(FString(Subtask)))
					{
						MethodBuilder.UsePrimitive(Subtask);
						continue;
					}
					Declared.Add(Subtask);
					const FPrimitive* Spec = Primitives.FindByPredicate([Subtask](const FPrimitive& Primitive)
					{
						return FCString::Strcmp(Primitive.Id, Subtask) == 0;
					});
					MethodBuilder.Action(Subtask, FName(Subtask))
					    .Do(FName(*(FString(TEXT("demo.")) + Subtask)))
					    .Condition(FString(Subtask) + TEXT(" pre"), [Spec](FHtnNativeConditionListBuilder& Conditions)
					{
						AddFacts(Conditions, Spec->Pre);
					}).Effect(FString(Subtask) + TEXT(" eff"), EHtnEffectType::PlanOnly, [Spec](FHtnNativeEffectListBuilder& Effects)
					{
						for (const FFact& Fact : Spec->Eff)
						{
							Effects.Set(FName(Fact.Key), FHtnWorldValue::FromBool(Fact.bValue));
						}
					});
				}
			};
			Method(TEXT("escape.exit_through_open_door"), {{TEXT("done"), false}, {TEXT("door_open"), true}}, {TEXT("go_to_goal")});
			Method(TEXT("escape.prepare_and_exit"), {{TEXT("done"), false}, {TEXT("door_open"), false}}, {TEXT("ensure_has_key"), TEXT("ensure_door_open"), TEXT("go_to_goal")});
			Method(TEXT("ensure_has_key.already_has_key"), {{TEXT("has_key"), true}}, {});
			Method(TEXT("ensure_has_key.acquire_key"), {{TEXT("has_key"), false}}, {TEXT("go_to_key"), TEXT("pickup_key")});
			Method(TEXT("ensure_door_open.already_open"), {{TEXT("door_open"), true}}, {});
			Method(TEXT("ensure_door_open.open_door"), {{TEXT("door_open"), false}, {TEXT("has_key"), true}}, {TEXT("go_to_door"), TEXT("open_door")});

			FKeyDoor Fixture;
			Fixture.Domain = BuildOrNull(Builder, Fixture.Error);
			if (!Fixture.Domain.IsValid())
			{
				return Fixture;
			}
			Fixture.State = MakeUnique<FHtnNativeWorldState>(Fixture.Domain.ToSharedRef());
			for (const TCHAR* Key : {TEXT("has_key"), TEXT("at_key"), TEXT("at_door"), TEXT("door_open"), TEXT("done")})
			{
				static_cast<void>(Fixture.State->Set(FName(Key), FHtnWorldValue::FromBool(false)));
			}
			Fixture.Planner = MakeUnique<FHtnNativePlanner>(Fixture.Domain.ToSharedRef(), MaxDepth);
			return Fixture;
		}

		/** Plans the root, escape, from the initial state. */
		THtnResult<bool> Plan()
		{
			return PlanRoot(*Planner, *State, FHtnNativeTaskRef::Compound(Domain->FindCompound(TEXT("escape"))));
		}

		/** Plans and returns "true", "false" or the error text. */
		FString PlanText()
		{
			const THtnResult<bool> Result = Plan();
			return Result.HasError() ? Result.GetError().ToString() : FString(Result.GetValue() ? TEXT("true") : TEXT("false"));
		}
	};
} // namespace UE::HtnGraph::Private::NativeTests
