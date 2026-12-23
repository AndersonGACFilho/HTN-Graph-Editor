#include "Core/Execution/HtnTestPlans.h"
#include "Core/Planning/HtnTestDomains.h"
#include "Execution/HtnExecutablePlan.h"
#include "Execution/HtnPlanValidator.h"
#include "Misc/AutomationTest.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeTaskRef.h"
#include "Native/HtnNativeWorldState.h"
#include "Planning/HtnDepthFirstStrategy.h"
#include "Planning/HtnPlanner.h"
#include "Planning/HtnPlanningResult.h"

namespace UE::HtnGraph::Private::PlanValidatorSpec
{
	using namespace UE::HtnGraph::Private::ExecutionTests;

	FHtnWorldValue Yes()
	{
		return FHtnWorldValue::FromBool(true);
	}

	FHtnWorldValue No()
	{
		return FHtnWorldValue::FromBool(false);
	}

	/** A validation of a case's tasks and records from the state of Entries. */
	THtnResult<FHtnPlanValidation> Validate(const FExecutionCase& Case, const TArray<TPair<FName, FHtnWorldValue>>& Entries = {})
	{
		if (!Case.IsValid())
		{
			return MakeError(FHtnError::Make(EHtnErrorKind::InvalidOperation, Case.Error));
		}
		return FHtnPlanValidator().Validate(Case.Tasks, Case.Records, *Case.State(Entries));
	}

	/** "valid", the error, or "<kind> <index> <target> <method> [<keys>]". */
	FString Outcome(const FExecutionCase& Case, const THtnResult<FHtnPlanValidation>& Result)
	{
		if (Result.HasError())
		{
			return Result.GetError().ToString();
		}
		const TSharedPtr<const FHtnPlanViolation>& Violation = Result.GetValue().Violation;
		if (!Violation.IsValid())
		{
			return TEXT("valid");
		}
		return FString::Printf(TEXT("%s %d %s %s [%s]"), Violation->Kind == EHtnPlanViolationKind::InfeasibleTask ? TEXT("INFEASIBLE_TASK") : TEXT("UNJUSTIFIED_METHOD"),
		                       Violation->PlanIndex, *Case.CompoundId(Violation->ReplanTarget), *Case.MethodId(Violation->Method),
		                       *FExecutionCase::KeysText(Violation->FailedConditionKeys));
	}

	/** The violation of a result, or null; shared, so it outlives a temporary result. */
	TSharedPtr<const FHtnPlanViolation> ViolationOf(const THtnResult<FHtnPlanValidation>& Result)
	{
		return Result.HasValue() ? Result.GetValue().Violation : nullptr;
	}

	/** [walk (walked = true), open (has_key)] (C# Infeasible()), validated from has_key false. */
	FExecutionCase InfeasibleCase()
	{
		return FExecutionCase::Make({{TEXT("walk"), {}, {SetTo(TEXT("walked"), Yes())}}, {TEXT("open"), {Requires(TEXT("has_key"), Yes())}}});
	}

	/** Case 10: [walk_south], check_area.sweep [0,1) depth 1 and patrol.night_shift [0,1) depth 0, both opened, invariants is_night. */
	FExecutionCase CaseTen()
	{
		return FExecutionCase::Make({{TEXT("walk_south")}}, {{TEXT("check_area"), TEXT("sweep"), 0, 1, 1, true, {}, {Requires(TEXT("is_night"), Yes())}},
		                                                     {TEXT("patrol"), TEXT("night_shift"), 0, 1, 0, true, {}, {Requires(TEXT("is_night"), Yes())}}});
	}

	/** Validates a planned case at a cursor, after Entries are written into the state it was planned from. */
	FString PlannedOutcome(const FExecutionCase& Case, const int32 Executed, const bool bStarted, const TArray<TPair<FName, FHtnWorldValue>>& Entries)
	{
		if (!Case.IsValid())
		{
			return Case.Error;
		}
		const FHtnExecutablePlan Plan = At(Case.Plan(), Executed, bStarted);
		return Outcome(Case, FHtnPlanValidator().Validate(Plan, *Case.State(Entries)));
	}
} // namespace UE::HtnGraph::Private::PlanValidatorSpec

BEGIN_DEFINE_SPEC(FHtnPlanValidatorSpec, "HtnGraph.Core.PlanValidator", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnPlanValidatorSpec)

void FHtnPlanValidatorSpec::Define()
{
	using namespace UE::HtnGraph::Private::PlanValidatorSpec;
	using namespace UE::HtnGraph::Private::ExecutionTests;
	using namespace UE::HtnGraph::Private::PlanningTests;

	It(TEXT("Validate_EmptyPlan_IsValid"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({});
		TestEqual(TEXT("Outcome"), Outcome(Case, Validate(Case)), FString(TEXT("valid")));
	});

	It(TEXT("Validate_AllConditionsHold_IsValid"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		FHtnPlanner Planner(Domain.Domain.ToSharedRef(), MakeShared<FHtnDepthFirstStrategy>());
		const FHtnNativeTaskRef Roots[] = {Domain.Task(TEXT("escape"))};
		THtnResult<FHtnPlanningResult> Result = Planner.Plan(Roots, *Domain.State);
		const FHtnExecutablePlan Plan = Result.HasValue() ? FHtnExecutablePlan::FromResult(Result.StealValue()) : FHtnExecutablePlan();
		const THtnResult<FHtnPlanValidation> Validation = FHtnPlanValidator().Validate(Plan, *Domain.State);
		TestTrue(TEXT("Valid"), Plan.GetTasks().Num() == 5 && Validation.HasValue() && Validation.GetValue().IsValid());
	});

	It(TEXT("Validate_PrimitivePreconditionFails_ReturnsInfeasibleTask"), [this]()
	{
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Validate(InfeasibleCase(), {{TEXT("has_key"), No()}}));
		TestTrue(TEXT("Kind"), Violation != nullptr && Violation->Kind == EHtnPlanViolationKind::InfeasibleTask);
	});

	It(TEXT("Validate_PrimitivePreconditionFails_ReportsPlanIndex"), [this]()
	{
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Validate(InfeasibleCase(), {{TEXT("has_key"), No()}}));
		TestEqual(TEXT("Index"), Violation != nullptr ? Violation->PlanIndex : INDEX_NONE, 1);
	});

	It(TEXT("Validate_PrimitivePreconditionFails_ReportsFailedKeys"), [this]()
	{
		FRequirement Ready{TEXT("Ready"), {{TEXT("has_key"), Yes()}, {TEXT("unlocked"), Yes()}}};
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("open"), {Ready}}});
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Validate(Case, {{TEXT("has_key"), No()}, {TEXT("unlocked"), No()}}));
		TestEqual(TEXT("Keys"), Violation != nullptr ? FExecutionCase::KeysText(Violation->FailedConditionKeys) : Case.Error, FString(TEXT("has_key, unlocked")));
	});

	It(TEXT("Validate_PrimitiveMissingKey_ReturnsInfeasibleTask"), [this]()
	{
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Validate(FExecutionCase::Make({{TEXT("open"), {Requires(TEXT("has_key"), Yes())}}})));
		TestTrue(TEXT("Kind"), Violation != nullptr && Violation->Kind == EHtnPlanViolationKind::InfeasibleTask);
	});

	It(TEXT("Validate_LaterTaskNeedsEarlierEffect_IsValid"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("pickup"), {}, {SetTo(TEXT("has_key"), Yes())}}, {TEXT("open"), {Requires(TEXT("has_key"), Yes())}}});
		TestEqual(TEXT("Outcome"), Outcome(Case, Validate(Case, {{TEXT("has_key"), No()}})), FString(TEXT("valid")));
	});

	It(TEXT("Validate_PlanAndExecuteAndPlanOnlyEffects_BothSimulated"), [this]()
	{
		FRequirement Both{TEXT("Both"), {{TEXT("x"), Yes()}, {TEXT("y"), Yes()}}};
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("a"), {}, {SetTo(TEXT("x"), Yes(), EHtnEffectType::PlanOnly)}},
		                                                  {TEXT("b"), {}, {SetTo(TEXT("y"), Yes(), EHtnEffectType::PlanAndExecute)}},
		                                                  {TEXT("c"), {Both}}});
		TestEqual(TEXT("Outcome"), Outcome(Case, Validate(Case)), FString(TEXT("valid")));
	});

	It(TEXT("Validate_ReusedPrimitiveInSecondMethod_TargetsSecondCompound"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("open_crate"), {Requires(TEXT("has_crowbar"), Yes())}}}, {{TEXT("loot_room_b"), TEXT("pry"), 0, 1, 0, true}});
		TestEqual(TEXT("Outcome"), Outcome(Case, Validate(Case, {{TEXT("has_crowbar"), No()}})), FString(TEXT("INFEASIBLE_TASK 0 loot_room_b - [has_crowbar]")));
	});

	It(TEXT("Validate_PrimitiveOutsideAnyRecord_TargetIsNull"), [this]()
	{
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Validate(InfeasibleCase(), {{TEXT("has_key"), No()}}));
		TestTrue(TEXT("Target"), Violation != nullptr && Violation->ReplanTarget == INDEX_NONE);
	});

	It(TEXT("Validate_UnopenedMethodPreconditionFails_ReturnsUnjustifiedMethod"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("run")}}, {{TEXT("take_cover"), TEXT("run_and_hide"), 0, 1, 0, false, {Requires(TEXT("enemy_visible"), Yes())}}});
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Validate(Case, {{TEXT("enemy_visible"), No()}}));
		TestTrue(TEXT("Kind"), Violation != nullptr && Violation->Kind == EHtnPlanViolationKind::UnjustifiedMethod);
	});

	It(TEXT("Validate_OpenedMethodPreconditionFails_IsValid"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("run_to_cover")}, {TEXT("crouch")}},
		                                                 {{TEXT("take_cover"), TEXT("run_and_hide"), 0, 2, 0, true, {Requires(TEXT("enemy_visible"), Yes())}}});
		TestEqual(TEXT("Outcome"), Outcome(Case, Validate(Case, {{TEXT("enemy_visible"), No()}})), FString(TEXT("valid")));
	});

	It(TEXT("Validate_OpenedMethodInvariantFails_ReturnsUnjustifiedMethod"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("take_detour")}, {TEXT("cross_detour")}},
		                                                 {{TEXT("reach_exit"), TEXT("safe_route"), 0, 2, 0, true, {}, {Requires(TEXT("route_is_dangerous"), Yes())}}});
		TestEqual(TEXT("Outcome"), Outcome(Case, Validate(Case, {{TEXT("route_is_dangerous"), No()}})),
		          FString(TEXT("UNJUSTIFIED_METHOD 0 reach_exit reach_exit.safe_route [route_is_dangerous]")));
	});

	It(TEXT("Validate_UnopenedMethodInvariantFails_ReturnsUnjustifiedMethod"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("go")}}, {{TEXT("reach_exit"), TEXT("safe_route"), 0, 1, 0, false, {}, {Requires(TEXT("route_is_dangerous"), Yes())}}});
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Validate(Case, {{TEXT("route_is_dangerous"), No()}}));
		TestTrue(TEXT("Kind"), Violation != nullptr && Violation->Kind == EHtnPlanViolationKind::UnjustifiedMethod);
	});

	It(TEXT("Validate_UnjustifiedMethod_ReportsMethod"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("go")}}, {{TEXT("reach_exit"), TEXT("safe_route"), 0, 1, 0, true, {}, {Requires(TEXT("route_is_dangerous"), Yes())}}});
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Validate(Case, {{TEXT("route_is_dangerous"), No()}}));
		TestEqual(TEXT("Method"), Violation != nullptr ? Case.MethodId(Violation->Method) : Case.Error, FString(TEXT("reach_exit.safe_route")));
	});

	It(TEXT("Validate_UnjustifiedMethod_FailedConditionsListPreconditionsBeforeInvariants"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("go")}},
		                                                 {{TEXT("reach_exit"), TEXT("safe_route"), 0, 1, 0, false, {Requires(TEXT("a"), Yes())}, {Requires(TEXT("b"), Yes())}}});
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Validate(Case, {{TEXT("a"), No()}, {TEXT("b"), No()}}));
		TArray<FName> Keys;
		if (Violation != nullptr)
		{
			for (const FHtnNativeUnsatisfiedCondition& Condition : Violation->FailedConditions)
			{
				Keys.Add(Condition.Key);
			}
		}
		TestEqual(TEXT("Keys"), FExecutionCase::KeysText(Keys), FString(TEXT("a, b")));
	});

	It(TEXT("Validate_OuterAndInnerOpenAtSameIndex_ReportsOuterFirst"), [this]()
	{
		const FExecutionCase Case = CaseTen();
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Validate(Case, {{TEXT("is_night"), No()}}));
		TestEqual(TEXT("Method"), Violation != nullptr ? Case.MethodId(Violation->Method) : Case.Error, FString(TEXT("patrol.night_shift")));
	});

	It(TEXT("Validate_InnerMethodContainsIndex_UnjustifiedTargetsOwnCompound"), [this]()
	{
		const FExecutionCase Case = CaseTen();
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Validate(Case, {{TEXT("is_night"), No()}}));
		TestEqual(TEXT("Target"), Violation != nullptr ? Case.CompoundId(Violation->ReplanTarget) : Case.Error, FString(TEXT("patrol")));
	});

	It(TEXT("Validate_EmptySpanAtCursor_CheckedByPreconditions"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("strike")}}, {{TEXT("ensure_armed"), TEXT("already_armed"), 0, 0, 1, false, {Requires(TEXT("armed"), Yes())}},
		                                                                      {TEXT("strike_target"), TEXT("strike"), 0, 1, 1, false}});
		TestEqual(TEXT("Outcome"), Outcome(Case, Validate(Case, {{TEXT("armed"), No()}})), FString(TEXT("UNJUSTIFIED_METHOD 0 ensure_armed ensure_armed.already_armed [armed]")));
	});

	It(TEXT("Validate_TrailingEmptySpanFails_ReportsIndexEqualToCount"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("work")}}, {{TEXT("finish"), TEXT("check"), 1, 1, 0, false, {Requires(TEXT("done"), Yes())}}});
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Validate(Case, {{TEXT("done"), No()}}));
		TestEqual(TEXT("Index"), Violation != nullptr ? Violation->PlanIndex : INDEX_NONE, 1);
	});

	It(TEXT("Validate_MethodCheckedBeforeTaskAtSameIndex"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("act"), {Requires(TEXT("able"), Yes())}}}, {{TEXT("go"), TEXT("now"), 0, 1, 0, false, {Requires(TEXT("ready"), Yes())}}});
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Validate(Case));
		TestTrue(TEXT("Kind"), Violation != nullptr && Violation->Kind == EHtnPlanViolationKind::UnjustifiedMethod);
	});

	It(TEXT("Validate_Violation_StateBeforeViolationHoldsEarlierEffects"), [this]()
	{
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Validate(InfeasibleCase(), {{TEXT("has_key"), No()}}));
		FHtnWorldValue Walked;
		TestTrue(TEXT("walked"), Violation != nullptr && Violation->StateBeforeViolation->TryGet(TEXT("walked"), Walked) && Walked.StrictEquals(Yes()));
	});

	It(TEXT("Validate_Violation_StateBeforeViolationIsSnapshot"), [this]()
	{
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Validate(InfeasibleCase(), {{TEXT("has_key"), No()}}));
		FHtnWorldValue Walked;
		if (Violation != nullptr)
		{
			FHtnNativeWorldState Copy = Violation->StateBeforeViolation->Copy();
			static_cast<void>(Copy.Set(TEXT("walked"), No()));
		}
		TestTrue(TEXT("walked"), Violation != nullptr && Violation->StateBeforeViolation->TryGet(TEXT("walked"), Walked) && Walked.StrictEquals(Yes()));
	});

	It(TEXT("Validate_AnyPlan_LeavesInputStateUnchanged"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("pickup"), {}, {SetTo(TEXT("has_key"), Yes())}}});
		const TUniquePtr<FHtnNativeWorldState> State = Case.IsValid() ? Case.State({{TEXT("has_key"), No()}}) : nullptr;
		const FString Before = State.IsValid() ? State->ToString() : Case.Error;
		if (State.IsValid())
		{
			static_cast<void>(FHtnPlanValidator().Validate(Case.Tasks, Case.Records, *State));
		}
		TestTrue(TEXT("State"), State.IsValid() && State->ToString() == Before && State->GetVersion() == 1);
	});

	It(TEXT("Validate_ExecutablePlanOverload_UsesRemainingParts"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("done")}, {TEXT("open"), {Requires(TEXT("has_key"), Yes())}}});
		const THtnResult<FHtnPlanValidation> Result = Case.IsValid() ? FHtnPlanValidator().Validate(Case.Plan().Advance(), *Case.State())
		                                                             : THtnResult<FHtnPlanValidation>(MakeError(FHtnError::Make(EHtnErrorKind::InvalidOperation, Case.Error)));
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Result);
		TestEqual(TEXT("Index"), Violation != nullptr ? Violation->PlanIndex : INDEX_NONE, 0);
	});

	It(TEXT("Validate_RecordBeyondPlan_ReturnsInvalidArgumentError"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("a")}}, {{TEXT("go"), TEXT("now"), 0, 2, 0, false}});
		TestEqual(TEXT("Error"), Outcome(Case, Validate(Case)), FString(TEXT("InvalidArgument: Decomposition of method 'go.now' spans [0,2) outside a remaining plan of 1 tasks.")));
	});

	It(TEXT("Validate_EffectFails_ReturnsWorldValueError"), [this]()
	{
		FChange Flip;
		Flip.Name = TEXT("Flip");
		Flip.Key = TEXT("count");
		Flip.bNot = true;
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("flip"), {}, {Flip}}});
		const THtnResult<FHtnPlanValidation> Result = Validate(Case, {{TEXT("count"), FHtnWorldValue::FromInt(1)}});
		TestTrue(TEXT("Error"), Result.HasError() && Result.GetError().Kind == EHtnErrorKind::WorldValue);
	});

	It(TEXT("Validate_Violation_IsSharedBetweenCopies"), [this]()
	{
		const THtnResult<FHtnPlanValidation> Result = Validate(InfeasibleCase(), {{TEXT("has_key"), No()}});
		const FHtnPlanValidation Copy = Result.HasValue() ? Result.GetValue() : FHtnPlanValidation();
		TestTrue(TEXT("Shared"), Copy.Violation.IsValid() && Copy.Violation == Result.GetValue().Violation);
	});

	It(TEXT("Validate_WorkedExamples_ProduceTheStatedOutcomes"), [this]()
	{
		const TArray<FString> Outcomes = {
		    PlannedOutcome(PlannedCaseThree(), 0, true, {{TEXT("route_is_dangerous"), No()}}),
		    PlannedOutcome(PlannedCaseFour(), 1, true, {{TEXT("has_crowbar"), No()}}),
		    PlannedOutcome(PlannedCaseSix(), 0, true, {{TEXT("enemy_visible"), No()}}),
		    PlannedOutcome(PlannedCaseSeven(), 1, false, {{TEXT("armed"), No()}}),
		    PlannedOutcome(PlannedCaseTen(), 1, false, {{TEXT("is_night"), No()}}),
		};
		TestEqual(TEXT("Outcomes"), FString::Join(Outcomes, TEXT(" | ")),
		          FString(TEXT("UNJUSTIFIED_METHOD 0 reach_exit reach_exit.safe_route [route_is_dangerous] | INFEASIBLE_TASK 0 loot_room_b - [has_crowbar] | valid | ")
		                      TEXT("UNJUSTIFIED_METHOD 0 ensure_armed ensure_armed.already_armed [armed] | UNJUSTIFIED_METHOD 0 patrol patrol.night_shift [is_night]")));
	});

	It(TEXT("Validate_ViolationAtFirstPosition_InputEqualsSnapshot"), [this]()
	{
		const FExecutionCase Case = FExecutionCase::Make({{TEXT("open"), {Requires(TEXT("has_key"), Yes())}}});
		const TUniquePtr<FHtnNativeWorldState> State = Case.IsValid() ? Case.State({{TEXT("has_key"), No()}}) : nullptr;
		const THtnResult<FHtnPlanValidation> Result = State.IsValid() ? FHtnPlanValidator().Validate(Case.Tasks, Case.Records, *State)
		                                                              : THtnResult<FHtnPlanValidation>(MakeError(FHtnError::Make(EHtnErrorKind::InvalidOperation, Case.Error)));
		const TSharedPtr<const FHtnPlanViolation> Violation = ViolationOf(Result);
		TestEqual(TEXT("Snapshot"), Violation != nullptr ? Violation->StateBeforeViolation->ToString() : FString(TEXT("no violation")), State.IsValid() ? State->ToString() : Case.Error);
	});
}
