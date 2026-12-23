#pragma once

#include "Containers/Array.h"
#include "Containers/StringView.h"
#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Execution/HtnExecutablePlan.h"
#include "Execution/HtnPlanViolation.h"
#include "HtnError.h"
#include "Misc/Optional.h"
#include "Native/HtnKeyTable.h"
#include "Native/HtnNativeConditionListBuilder.h"
#include "Native/HtnNativeDecomposition.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeDomainBuilder.h"
#include "Native/HtnNativeEffectListBuilder.h"
#include "Native/HtnNativeTrialScope.h"
#include "Native/HtnNativeUnsatisfiedCondition.h"
#include "Native/HtnNativeWorldState.h"
#include "Native/HtnNativeWorldStateView.h"
#include "Native/HtnNativeWorldStateWriter.h"
#include "Planning/HtnMethodScore.h"
#include "Templates/SharedPointer.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

#include "Native/HtnNativeCore.h"

#include <cstdint>
#include <memory>
#include <optional>
#include <string>
#include <string_view>
#include <vector>

class FHtnPlanner;

/** The native core's domain, owned by the adapter's domain. */
struct FHtnNativeDomain::FImpl
{
	std::unique_ptr<htn::Domain> Native;
};

/** The core's fluent builder and the FName table of the keys interned through it. */
struct FHtnNativeDomainBuilder::FImpl
{
	FImpl(std::string_view Name, std::optional<std::string_view> Id) : Builder(Name, Id) {}

	htn::DomainBuilder Builder;
	FHtnKeyTable Keys;
};

/** The core's world state (heap-allocated so trial scopes survive a move of the wrapper) and its domain. */
struct FHtnNativeWorldState::FImpl
{
	FImpl(TSharedRef<const FHtnNativeDomain> InDomain, std::unique_ptr<htn::WorldState> InState)
	    : Domain(MoveTemp(InDomain)), State(std::move(InState)) {}

	TSharedRef<const FHtnNativeDomain> Domain;
	std::unique_ptr<htn::WorldState> State;
};

/** The core's plan value at the plan's cursor and the engine records every copy of the plan shares. */
struct FHtnExecutablePlan::FState
{
	htn::ExecutablePlan Native;
	TSharedPtr<const TArray<FHtnMethodDecomposition>> Decompositions;
};

namespace UE::HtnGraph::Private
{
	/**
	 * Passed as the core's call context to free logic: the keys of the domain being planned or evaluated, and
	 * where a score function's error goes (null when the call has no scores).
	 */
	struct FCallContext
	{
		const FHtnKeyTable* Keys = nullptr;
		TOptional<FHtnError>* Error = nullptr;
	};

	/** Access to the adapter's private parts and conversions between adapter and core types. */
	struct FNativeAccess
	{
		static const htn::Domain& Native(const FHtnNativeDomain& Domain) { return *Domain.Impl->Native; }
		static htn::WorldState& Native(FHtnNativeWorldState& State) { return *State.Impl->State; }
		static const htn::WorldState& Native(const FHtnNativeWorldState& State) { return *State.Impl->State; }
		/** The domain a state belongs to, as the shared reference the state holds. */
		static const TSharedRef<const FHtnNativeDomain>& DomainOf(const FHtnNativeWorldState& State) { return State.Impl->Domain; }
		/** The core plan of an executable plan; null for the empty plan. */
		static const htn::ExecutablePlan* Native(const FHtnExecutablePlan& Plan) { return Plan.State.IsValid() ? &Plan.State->Native : nullptr; }
		/** The engine records every copy of a plan shares; null for the empty plan. */
		static TSharedPtr<const TArray<FHtnMethodDecomposition>> Decompositions(const FHtnExecutablePlan& Plan) { return Plan.State.IsValid() ? Plan.State->Decompositions : nullptr; }
		/** The engine plan of a non-empty core plan of Domain, sharing its arrays and Records (the engine form of its records). */
		static FHtnExecutablePlan MakePlan(const TSharedRef<const FHtnNativeDomain>& Domain, const htn::ExecutablePlan& Plan,
		                                   TSharedPtr<const TArray<FHtnMethodDecomposition>> Records);
		/** The violation of an invalid core validation of Domain, with an independent copy of the state reaching it. */
		static TSharedRef<const FHtnPlanViolation> MakeViolation(const htn::PlanValidation& Validation, const TSharedRef<const FHtnNativeDomain>& Domain);
		/** The core planner of an engine planner (for the agent, which plans through the core directly). */
		static htn::Planner& Native(FHtnPlanner& Planner);
		/** Subscribes the core planner events whose engine events have subscribers, before an agent's plan calls. */
		static void SyncForAgent(FHtnPlanner& Planner);
		static FHtnNativeDomainBuilder::FImpl& Impl(FHtnNativeDomainBuilder& Builder);

		static FHtnNativeWorldStateView MakeView(const htn::WorldState& State, const FHtnKeyTable& Keys) { return FHtnNativeWorldStateView(State, Keys); }
		static const htn::WorldState& Native(const FHtnNativeWorldStateView& View) { return *View.State; }
		static const FHtnKeyTable& Keys(const FHtnNativeWorldStateView& View) { return *View.Keys; }
		static FHtnNativeWorldStateWriter MakeWriter(htn::WorldState& State, const FHtnKeyTable& Keys) { return FHtnNativeWorldStateWriter(State, Keys); }
		static FHtnNativeTrialScope MakeTrial(htn::WorldState& State) { return FHtnNativeTrialScope(State, State.begin_trial()); }
		static FHtnNativeConditionListBuilder MakeConditions(htn::ConditionListBuilder& Conditions, FHtnNativeDomainBuilder& Owner) { return FHtnNativeConditionListBuilder(Conditions, Owner); }
		static FHtnNativeEffectListBuilder MakeEffects(htn::EffectListBuilder& Effects, FHtnNativeDomainBuilder& Owner) { return FHtnNativeEffectListBuilder(Effects, Owner); }
		static TSharedRef<const FHtnNativeDomain> MakeDomain(std::unique_ptr<htn::Domain> Native, FHtnKeyTable Keys);
		/** A new adapter state of Domain holding a copy of Source (a state of that domain). */
		static FHtnNativeWorldState CopyState(const TSharedRef<const FHtnNativeDomain>& Domain, const htn::WorldState& Source);
		/** The adapter form of a report entry made on State, with its key and text. */
		static FHtnNativeUnsatisfiedCondition Unsatisfied(const htn::Unsatisfied& Entry, const htn::Domain& Domain, const htn::WorldState& State, const FHtnKeyTable& Keys);
		/** The core score of an adapter score; a function score reports its errors through the call context's Error. */
		static htn::MethodScore Score(const FHtnMethodScore& Score);
		/** The key of a key score; NAME_None for the other kinds. */
		static FName ScoreKey(const FHtnMethodScore& Score) { return Score.Kind == FHtnMethodScore::EKind::Key ? Score.Key : NAME_None; }
		/** Whether a function score has no function. */
		static bool IsUnbound(const FHtnMethodScore& Score) { return Score.Kind == FHtnMethodScore::EKind::Function && !Score.Function; }
	};

	/** Text as UTF-8. */
	std::string ToUtf8(FStringView Text);
	/** The text of a name as UTF-8. */
	std::string ToUtf8(FName Name);
	/** UTF-8 text as an FString. */
	FString FromUtf8(std::string_view Text);
	/** UTF-8 text as an FName. */
	FName NameFromUtf8(std::string_view Text);

	/** The core value of a Bool, Int or Float, or of a String whose text has the interned id StringId. */
	htn::Value ToNative(const FHtnWorldValue& Value, int32 StringId = 0);
	/** The adapter value of a core value; a String's text is read from State. */
	FHtnWorldValue FromNative(const htn::Value& Value, const htn::WorldState& State);
	/** The adapter value of a core value; a String's text is a literal of Symbols. */
	FHtnWorldValue FromNativeLiteral(const htn::Value& Value, const htn::Symbols& Symbols);

	/**
	 * The adapter error of a failed core call: the kind mapped from the status, the core's message, or
	 * the C# core's message for the failures the core leaves unworded. Domain (optional) names the
	 * constraint or effect set of a callback failure; Keys (optional) the key of a missing-key failure.
	 */
	FHtnError ToHtnError(const htn::ErrorInfo& Error, const htn::Domain* Domain, const FHtnKeyTable* Keys);
	/** As ToHtnError, for a build: a DomainDefinition error lists every problem. */
	FHtnError ToBuildError(const htn::ErrorInfo& Error, const std::vector<std::string>& Problems);

	/** Free logic of a constraint written as a TFunction; the core calls it directly. */
	std::shared_ptr<const htn::ConstraintLogic> MakeConstraintLogic(FHtnNativeConstraintFunction Check);
	/** Free logic of an effect set written as a TFunction; the core calls it directly. */
	std::shared_ptr<const htn::EffectLogic> MakeEffectLogic(FHtnNativeEffectFunction Apply);
} // namespace UE::HtnGraph::Private
