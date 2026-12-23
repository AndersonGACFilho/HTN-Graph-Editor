#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Effects/HtnEffectType.h"
#include "Execution/HtnExecutablePlan.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeWorldState.h"
#include "Planning/HtnMethodDecomposition.h"
#include "Templates/SharedPointer.h"
#include "Templates/Tuple.h"
#include "Templates/UniquePtr.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

namespace UE::HtnGraph::Private::ExecutionTests
{
	/** A named constraint of conditions `key = value` (C# Constraint.Named). */
	struct FRequirement
	{
		FString Name;
		TArray<TPair<FName, FHtnWorldValue>> Conditions;
	};

	/** C# Requires(key, value): the constraint "<key> is <True|False|n>" with the one condition `key = value`. */
	FRequirement Requires(FName Key, const FHtnWorldValue& Value);

	/** An effect set of one effect: `key = value` (C# Set), or `not key` when bNot (the C# Flip set). */
	struct FChange
	{
		FString Name;
		FName Key;
		FHtnWorldValue Value;
		EHtnEffectType Type = EHtnEffectType::PlanOnly;
		bool bNot = false;
	};

	/** C# Set(key, value, type): the effect set "Set <key>". */
	FChange SetTo(FName Key, const FHtnWorldValue& Value, EHtnEffectType Type = EHtnEffectType::PlanOnly);

	/** A primitive of a test: its ID, preconditions and effect sets. */
	struct FTaskSpec
	{
		FName Id;
		TArray<FRequirement> Preconditions;
		TArray<FChange> Effects;
	};

	/** A record of a test: compound and method name, span, depth, opened flag and the method's conditions. */
	struct FRecordSpec
	{
		FString Compound;
		FString Method;
		int32 Start = 0;
		int32 End = 0;
		int32 Depth = 0;
		bool bOpened = false;
		TArray<FRequirement> Preconditions;
		TArray<FRequirement> Invariants;
	};

	/**
	 * The C# tests' free-standing tasks and records placed in a native domain: every task under a holder compound,
	 * each record's compound with its one method ("<compound>.<method>", no subtasks); or a planned scenario.
	 */
	struct FExecutionCase
	{
		TSharedPtr<const FHtnNativeDomain> Domain;
		/** Primitive indices, in the order of the specs (or of the plan). */
		TArray<int32> Tasks;
		/** The records with their opened flags (or the planner's records). */
		TArray<FHtnMethodDecomposition> Records;
		/** Why the domain did not build (or plan); empty when it did. */
		FString Error;

		/** Declares Tasks and Records (keys Keys interned too) and builds the domain. */
		static FExecutionCase Make(const TArray<FTaskSpec>& TaskSpecs, const TArray<FRecordSpec>& RecordSpecs = {}, const TArray<FName>& Keys = {});

		bool IsValid() const { return Domain.IsValid(); }
		/** A state of the domain with Entries written in order. */
		TUniquePtr<FHtnNativeWorldState> State(const TArray<TPair<FName, FHtnWorldValue>>& Entries = {}) const;
		/** A plan of the tasks and records at cursor 0 (opened flags dropped); the empty plan when the case did not build. */
		FHtnExecutablePlan Plan() const;
		/** The ID of a compound, method or primitive index, or "-" for INDEX_NONE. */
		FString CompoundId(int32 Compound) const;
		FString MethodId(int32 Method) const;
		/** "<method> [<start>,<end>) depth <depth> opened|closed": C# MethodDecomposition.ToString and its flag. */
		FString RecordText(const FHtnMethodDecomposition& Record) const;
		/** Every record's text joined with "; ". */
		FString RecordsText(TConstArrayView<FHtnMethodDecomposition> Records) const;
		/** Key names joined with ", ". */
		static FString KeysText(TConstArrayView<FName> Keys);
	};

	/** The plan of a case at a cursor: Executed tasks executed, the current one started or not. */
	FHtnExecutablePlan At(const FHtnExecutablePlan& Plan, int32 Executed, bool bStarted);

	/**
	 * The conformance scenarios of #20 rule 10, planned with FHtnPlanner from a state where every condition holds
	 * (the plan the worked example starts from): case 3 (reach_exit.safe_route with the precondition and invariant
	 * route_is_dangerous), case 4 (loot_room_a and loot_room_b both reusing open_crate, which needs has_crowbar),
	 * case 6 (take_cover.run_and_hide, precondition enemy_visible), case 7 (approach, ensure_armed.already_armed with
	 * the precondition armed, strike_target) and case 10 (patrol.night_shift over check_area.sweep, invariants
	 * is_night).
	 */
	FExecutionCase PlannedCaseThree();
	FExecutionCase PlannedCaseFour();
	FExecutionCase PlannedCaseSix();
	FExecutionCase PlannedCaseSeven();
	FExecutionCase PlannedCaseTen();
} // namespace UE::HtnGraph::Private::ExecutionTests
