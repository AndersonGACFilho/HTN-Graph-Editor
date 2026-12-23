#include "Core/Planning/HtnPlanningSpecSupport.h"
#include "HAL/Runnable.h"
#include "HAL/RunnableThread.h"
#include "Misc/AutomationTest.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeWorldState.h"
#include "Planning/HtnPlanner.h"

namespace UE::HtnGraph::Private::PlannerSpec
{
	using namespace UE::HtnGraph::Private::PlanningTests;

	FHtnWorldValue Yes()
	{
		return FHtnWorldValue::FromBool(true);
	}

	/** Plans Root from the domain's state with Strategy. */
	THtnResult<FHtnPlanningResult> PlanRoot(FPlanDomain& Domain, const FName Root, TSharedRef<IHtnMethodSelectionStrategy> Strategy = MakeShared<FHtnDepthFirstStrategy>(),
	                                        const FHtnPlannerOptions Options = FHtnPlannerOptions())
	{
		FHtnPlanner Planner = MakePlanner(Domain, MoveTemp(Strategy), Options);
		return Planner.Plan(Roots(Domain, {Root}), *Domain.State);
	}

	FPlanDomain ArmAndFire()
	{
		return FPlanDomain::Make({TEXT("armed")}, [](FHtnNativeDomainBuilder& B)
		{
			FHtnNativeMethodBuilder Go = B.Compound(TEXT("attack"), TEXT("attack")).Method(TEXT("attack.go"), TEXT("attack.go"));
			FHtnNativePrimitiveBuilder Arm = Go.Action(TEXT("arm"), TEXT("arm"));
			FPlanDomain::Sets(Arm, TEXT("armed"), Yes(), TEXT("True"), EHtnEffectType::PlanAndExecute);
			FHtnNativePrimitiveBuilder Fire = Go.Action(TEXT("fire"), TEXT("fire"));
			FPlanDomain::Is(Fire, TEXT("armed"), Yes(), TEXT("True"));
		});
	}

	FPlanDomain OuterInner()
	{
		return FPlanDomain::Make({TEXT("marked"), TEXT("open")}, [](FHtnNativeDomainBuilder& B)
		{
			FHtnNativeCompoundBuilder Outer = B.Compound(TEXT("outer"), TEXT("outer"));
			FHtnNativeMethodBuilder Risky = Outer.Method(TEXT("outer.risky"), TEXT("outer.risky"));
			Risky.Call(TEXT("inner"));
			FHtnNativePrimitiveBuilder Blocked = Risky.Action(TEXT("blocked"), TEXT("blocked"));
			FPlanDomain::Is(Blocked, TEXT("open"), Yes(), TEXT("True"));
			Outer.Method(TEXT("outer.safe"), TEXT("outer.safe")).Action(TEXT("safe"), TEXT("safe"));
			FHtnNativePrimitiveBuilder Mark = B.Compound(TEXT("inner"), TEXT("inner")).Method(TEXT("inner.go"), TEXT("inner.go")).Action(TEXT("mark"), TEXT("mark"));
			FPlanDomain::Sets(Mark, TEXT("marked"), Yes(), TEXT("True"));
		});
	}

	FPlanDomain BlockedAndFree(const bool bInvariant)
	{
		return FPlanDomain::Make({bInvariant ? FName(TEXT("safe")) : FName(TEXT("open"))}, [bInvariant](FHtnNativeDomainBuilder& B)
		{
			FHtnNativeCompoundBuilder Pick = B.Compound(TEXT("pick"), TEXT("pick"));
			FHtnNativeMethodBuilder First = Pick.Method(bInvariant ? TEXT("Guarded") : TEXT("pick.blocked"), bInvariant ? TEXT("pick.guarded") : TEXT("pick.blocked"));
			if (bInvariant)
			{
				First.Invariant(TEXT("safe is True"), [](FHtnNativeConditionListBuilder& C)
				{
					C.Is(TEXT("safe"), Yes());
				});
			}
			else
			{
				FPlanDomain::Is(First, TEXT("open"), Yes(), TEXT("True"));
			}
			First.Action(TEXT("a"), TEXT("a"));
			Pick.Method(TEXT("pick.free"), TEXT("pick.free")).Action(TEXT("b"), TEXT("b"));
		});
	}

	FPlanDomain SingleBlocked(const FName Key)
	{
		return FPlanDomain::Make({Key}, [Key](FHtnNativeDomainBuilder& B)
		{
			FHtnNativeMethodBuilder Blocked = B.Compound(TEXT("pick"), TEXT("pick")).Method(TEXT("pick.blocked"), TEXT("pick.blocked"));
			FPlanDomain::Is(Blocked, Key, Yes(), TEXT("True"));
			Blocked.Action(TEXT("a"), TEXT("a"));
		});
	}

	FPlanDomain Nested()
	{
		return FPlanDomain::Make({}, [](FHtnNativeDomainBuilder& B)
		{
			B.Compound(TEXT("outer"), TEXT("outer")).Method(TEXT("outer.go"), TEXT("outer.go")).Call(TEXT("inner"));
			B.Compound(TEXT("inner"), TEXT("inner")).Method(TEXT("inner.go"), TEXT("inner.go")).Action(TEXT("a"), TEXT("a"));
		});
	}

	FPlanDomain FlipNumber()
	{
		FPlanDomain Domain = FPlanDomain::Make({TEXT("count")}, [](FHtnNativeDomainBuilder& B)
		{
			B.Compound(TEXT("flip_all"), TEXT("flip_all")).Method(TEXT("flip_all.go"), TEXT("flip_all.go")).Action(TEXT("flip"), TEXT("flip")).Effect(TEXT("Flip"), EHtnEffectType::PlanOnly, [](FHtnNativeEffectListBuilder& E)
			{
				E.Not(TEXT("count"));
			});
		});
		return MoveTemp(Domain.Set(TEXT("count"), FHtnWorldValue::FromInt(1)));
	}

	/** Plans the three-root domain with a recording strategy. */
	THtnResult<FHtnPlanningResult> PlanThreeRoots(FPlanDomain& Domain, const TSharedRef<FRecordingStrategy>& Strategy)
	{
		FHtnPlanner Planner = MakePlanner(Domain, Strategy);
		return Planner.Plan(Roots(Domain, {TEXT("r1"), TEXT("r2"), TEXT("r3")}), *Domain.State);
	}

	/** Plans the recursive loop at the largest depth limit on its own thread (the engine's default stack size). */
	class FDeepPlan final : public FRunnable
	{
	public:
		explicit FDeepPlan(FPlanDomain& InDomain) : Domain(InDomain) {}

		virtual uint32 Run() override
		{
			const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("loop"), MakeShared<FHtnDepthFirstStrategy>(), Depth(FHtnPlannerOptions::MaxSupportedDepth));
			bCompletedWithoutPlan = Result.HasValue() && !Result.GetValue().HasPlan();
			return 0;
		}

		FPlanDomain& Domain;
		bool bCompletedWithoutPlan = false;
	};
} // namespace UE::HtnGraph::Private::PlannerSpec

BEGIN_DEFINE_SPEC(FHtnPlannerSpec, "HtnGraph.Core.Planner", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnPlannerSpec)

void FHtnPlannerSpec::Define()
{
	using namespace UE::HtnGraph::Private::PlannerSpec;
	using namespace UE::HtnGraph::Private::PlanningTests;

	It(TEXT("Plan_KeyDoorDomain_ReturnsFivePrimitivesInOrder"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("escape"));
		TestEqual(TEXT("Tasks"), Result.HasValue() ? Domain.TaskIds(Result.GetValue().Tasks) : Domain.Error, FString(TEXT("go_to_key, pickup_key, go_to_door, open_door, go_to_goal")));
	});

	It(TEXT("Plan_KeyDoorDomain_RecordsChildrenBeforeParent"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("escape"));
		TestEqual(TEXT("Records"), Result.HasValue() ? RecordsText(Domain, Result.GetValue().Decompositions) : Domain.Error,
		          FString(TEXT("ensure_has_key.acquire_key [0,2) depth 1 | ensure_door_open.open_door [2,4) depth 1 | escape.prepare_and_exit [0,5) depth 0")));
	});

	It(TEXT("Plan_KeyDoorDomain_RootRecordSpansWholePlan"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("escape"));
		TestEqual(TEXT("Root record"), Result.HasValue() ? RecordText(Domain, Result.GetValue().Decompositions.Last()) : Domain.Error, FString(TEXT("escape.prepare_and_exit [0,5) depth 0")));
	});

	It(TEXT("Plan_AnyDomain_LeavesInputStateUnchanged"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		const FString Before = Domain.IsValid() ? Domain.State->ToString() : Domain.Error;
		static_cast<void>(PlanRoot(Domain, TEXT("escape")));
		TestEqual(TEXT("State"), Domain.IsValid() ? Domain.State->ToString() : Domain.Error, Before);
	});

	It(TEXT("Plan_PrimitiveEffects_AppearInFinalState"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("escape"));
		FHtnWorldValue AtGoal;
		TestTrue(TEXT("at_goal"), Result.HasValue() && Result.GetValue().FinalState.TryGet(TEXT("at_goal"), AtGoal) && AtGoal.StrictEquals(Yes()));
	});

	It(TEXT("Plan_PlanAndExecuteEffect_IsAppliedDuringPlanning"), [this]()
	{
		FPlanDomain Domain = ArmAndFire();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("attack"));
		TestEqual(TEXT("Tasks"), Result.HasValue() ? Domain.TaskIds(Result.GetValue().Tasks) : Domain.Error, FString(TEXT("arm, fire")));
	});

	It(TEXT("Plan_FirstMethodFails_ChoosesSecondMethod"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Backtracking();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("gather"));
		const FHtnMethodDecomposition* Record = Result.HasValue() ? RootRecord(Result.GetValue()) : nullptr;
		TestEqual(TEXT("Method"), Record != nullptr ? Domain.MethodIds({Record->GetMethod()}) : Domain.Error, FString(TEXT("gather.berries")));
	});

	It(TEXT("Plan_SecondMethodSucceedsAfterFirstFails_RecordsFirstAsFailed"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Backtracking();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("gather"));
		const FHtnMethodDecomposition* Record = Result.HasValue() ? RootRecord(Result.GetValue()) : nullptr;
		TestEqual(TEXT("Failed"), Record != nullptr ? Domain.MethodIds(Record->GetFailed()) : Domain.Error, FString(TEXT("gather.water")));
	});

	It(TEXT("Plan_FailedMethod_RollsBackItsEffects"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Backtracking();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("gather"));
		FHtnWorldValue Wet;
		TestTrue(TEXT("No wet"), Result.HasValue() && !Result.GetValue().FinalState.TryGet(TEXT("wet"), Wet));
	});

	It(TEXT("Plan_FailedOuterMethod_RollsBackCommittedInnerMethod"), [this]()
	{
		FPlanDomain Domain = OuterInner();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("outer"));
		FHtnWorldValue Marked;
		TestTrue(TEXT("No marked"), Result.HasValue() && Result.GetValue().HasPlan() && !Result.GetValue().FinalState.TryGet(TEXT("marked"), Marked));
	});

	It(TEXT("Plan_FailedMethod_RemovesItsTasks"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Backtracking();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("gather"));
		TestEqual(TEXT("Tasks"), Result.HasValue() ? Domain.TaskIds(Result.GetValue().Tasks) : Domain.Error, FString(TEXT("pick_berries")));
	});

	It(TEXT("Plan_FailedMethod_RemovesNestedRecords"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Backtracking();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("gather"));
		TestEqual(TEXT("Records"), Result.HasValue() ? RecordsText(Domain, Result.GetValue().Decompositions) : Domain.Error, FString(TEXT("gather.berries [0,1) depth 0")));
	});

	It(TEXT("Plan_CandidatesFollowStrategyOrder"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Pick(3);
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("pick"), MakeShared<FReverseStrategy>());
		TestEqual(TEXT("Candidates"), Result.HasValue() && Result.GetValue().Decompositions.Num() == 1 ? Domain.MethodIds(Result.GetValue().Decompositions[0].GetCandidates()) : Domain.Error,
		          FString(TEXT("pick.m2, pick.m1, pick.m0")));
	});

	It(TEXT("Plan_EmptyMethod_KeepsEmptySpanRecord"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::EmptyMethod();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("done"));
		TestTrue(TEXT("Empty span"), Result.HasValue() && Result.GetValue().Decompositions.Num() == 1 && Result.GetValue().Decompositions[0].IsEmpty());
	});

	It(TEXT("Plan_InfeasibleMethod_IsNotOffered"), [this]()
	{
		FPlanDomain Domain = BlockedAndFree(false);
		const TSharedRef<FRecordingStrategy> Strategy = MakeShared<FRecordingStrategy>();
		static_cast<void>(PlanRoot(Domain, TEXT("pick"), Strategy));
		TestEqual(TEXT("Calls"), CallsText(*Strategy), FString(TEXT("pick[pick.free]@0")));
	});

	It(TEXT("Plan_InvariantFails_MethodIsNotFeasible"), [this]()
	{
		FPlanDomain Domain = BlockedAndFree(true);
		Domain.Set(TEXT("safe"), FHtnWorldValue::FromBool(false));
		const TSharedRef<FRecordingStrategy> Strategy = MakeShared<FRecordingStrategy>();
		static_cast<void>(PlanRoot(Domain, TEXT("pick"), Strategy));
		TestEqual(TEXT("Calls"), CallsText(*Strategy), FString(TEXT("pick[pick.free]@0")));
	});

	It(TEXT("Plan_MissingKey_FailsCondition"), [this]()
	{
		FPlanDomain Domain = SingleBlocked(TEXT("absent"));
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("pick"));
		TestTrue(TEXT("No plan"), Result.HasValue() && !Result.GetValue().HasPlan());
	});

	It(TEXT("Plan_StrategyReceivesDepth"), [this]()
	{
		FPlanDomain Domain = Nested();
		const TSharedRef<FRecordingStrategy> Strategy = MakeShared<FRecordingStrategy>();
		static_cast<void>(PlanRoot(Domain, TEXT("outer"), Strategy));
		TestEqual(TEXT("Calls"), CallsText(*Strategy), FString(TEXT("outer[outer.go]@0 inner[inner.go]@1")));
	});

	It(TEXT("Plan_StrategyCalledWithNoFeasibleMethods_ReceivesEmptyList"), [this]()
	{
		FPlanDomain Domain = SingleBlocked(TEXT("open"));
		const TSharedRef<FRecordingStrategy> Strategy = MakeShared<FRecordingStrategy>();
		static_cast<void>(PlanRoot(Domain, TEXT("pick"), Strategy));
		TestEqual(TEXT("Calls"), CallsText(*Strategy), FString(TEXT("pick[]@0")));
	});

	It(TEXT("Plan_SecondRootFails_ReturnsFirstRootPrefix"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Roots();
		const THtnResult<FHtnPlanningResult> Result = PlanThreeRoots(Domain, MakeShared<FRecordingStrategy>());
		TestEqual(TEXT("Tasks"), Result.HasValue() ? Domain.TaskIds(Result.GetValue().Tasks) : Domain.Error, FString(TEXT("a")));
	});

	It(TEXT("Plan_SecondRootFails_ReportsItAndLaterRootsAsUnplanned"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Roots();
		const THtnResult<FHtnPlanningResult> Result = PlanThreeRoots(Domain, MakeShared<FRecordingStrategy>());
		TArray<FString> Unplanned;
		if (Result.HasValue())
		{
			for (const FHtnNativeTaskRef& Root : Result.GetValue().UnplannedRoots)
			{
				Unplanned.Add(Domain.TaskId(Root));
			}
		}
		TestEqual(TEXT("Unplanned"), FString::Join(Unplanned, TEXT(", ")), FString(TEXT("r2, r3")));
	});

	It(TEXT("Plan_SecondRootFails_DoesNotAttemptThirdRoot"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Roots();
		const TSharedRef<FRecordingStrategy> Strategy = MakeShared<FRecordingStrategy>();
		static_cast<void>(PlanThreeRoots(Domain, Strategy));
		TestEqual(TEXT("Calls"), CallsText(*Strategy), FString(TEXT("r1[r1.go]@0 r2[]@0")));
	});

	It(TEXT("Plan_AllRootsEmptyMethods_HasPlanIsFalse"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::EmptyMethod();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("done"));
		TestTrue(TEXT("No plan, root planned"), Result.HasValue() && !Result.GetValue().HasPlan() && Result.GetValue().UnplannedRoots.IsEmpty());
	});

	It(TEXT("Plan_EmptyRootList_HasPlanIsFalse"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		if (!Domain.IsValid())
		{
			AddError(Domain.Error);
			return;
		}
		FHtnPlanner Planner = MakePlanner(Domain);
		const THtnResult<FHtnPlanningResult> Result = Planner.Plan({}, *Domain.State);
		TestTrue(TEXT("Empty"), Result.HasValue() && !Result.GetValue().HasPlan() && Result.GetValue().PlannedRoots.IsEmpty() && Result.GetValue().UnplannedRoots.IsEmpty());
	});

	It(TEXT("Plan_PrimitiveRoot_IsPlanned"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Loop();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("step"));
		TestEqual(TEXT("Tasks"), Result.HasValue() ? Domain.TaskIds(Result.GetValue().Tasks) : Domain.Error, FString(TEXT("step")));
	});

	It(TEXT("Plan_RecursiveLoopWithMaxDepthEight_ReturnsNoPlan"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Loop();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("loop"), MakeShared<FHtnDepthFirstStrategy>(), Depth(8));
		TestTrue(TEXT("No plan"), Result.HasValue() && !Result.GetValue().HasPlan());
	});

	It(TEXT("Plan_RecursiveLoopAtMaxSupportedDepth_DoesNotOverflowStack"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Loop();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("loop"), MakeShared<FHtnDepthFirstStrategy>(), Depth(FHtnPlannerOptions::MaxSupportedDepth));
		TestTrue(TEXT("No plan"), Result.HasValue() && !Result.GetValue().HasPlan());
	});

	It(TEXT("Plan_RecursiveLoopAtMaxSupportedDepth_SucceedsOnWorkerThread"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Loop();
		FDeepPlan Work(Domain);
		FRunnableThread* Thread = Domain.IsValid() ? FRunnableThread::Create(&Work, TEXT("HtnDeepPlan")) : nullptr;
		if (Thread != nullptr)
		{
			Thread->WaitForCompletion();
			delete Thread;
		}
		TestTrue(TEXT("Completed without a plan"), Work.bCompletedWithoutPlan);
	});

	It(TEXT("Plan_RecursionWithStopCondition_PlansEveryLevel"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::CounterLoop();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("count"));
		TestEqual(TEXT("Tasks"), Result.HasValue() ? Result.GetValue().Tasks.Num() : -1, 5);
	});

	It(TEXT("Plan_StrategyDropsMethod_ReturnsMethodOrderingError"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Pick(2);
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("pick"), MakeShared<FDropFirstStrategy>());
		TestEqual(TEXT("Error"), Result.HasError() ? Result.GetError().ToString() : Domain.Error,
		          FString(TEXT("MethodOrdering: Strategy DropFirstStrategy returned an invalid order for task 'pick': expected a permutation of [pick.m0, pick.m1], got [pick.m1].")));
	});

	It(TEXT("Plan_StrategyDuplicatesMethod_ReturnsMethodOrderingError"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Pick(2);
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("pick"), MakeShared<FDuplicateFirstStrategy>());
		TestEqual(TEXT("Error"), Result.HasError() ? Result.GetError().ToString() : Domain.Error,
		          FString(TEXT("MethodOrdering: Strategy strategy returned an invalid order for task 'pick': expected a permutation of [pick.m0, pick.m1], got [pick.m0, pick.m0].")));
	});

	It(TEXT("Plan_NullRootTask_ReturnsUnknownTaskTypeError"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Loop();
		if (!Domain.IsValid())
		{
			AddError(Domain.Error);
			return;
		}
		FHtnPlanner Planner = MakePlanner(Domain);
		const THtnResult<FHtnPlanningResult> Result = Planner.Plan({FHtnNativeTaskRef()}, *Domain.State);
		TestEqual(TEXT("Error"), Result.HasError() ? Result.GetError().ToString() : FString(),
		          FString(TEXT("UnknownTaskType: Task '<none>' has unsupported type null; expected Primitive or Compound.")));
	});

	It(TEXT("Plan_EffectFails_ReturnsWorldValueError"), [this]()
	{
		FPlanDomain Domain = FlipNumber();
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("flip_all"));
		TestTrue(TEXT("WorldValue"), Result.HasError() && Result.GetError().Kind == EHtnErrorKind::WorldValue && Result.GetError().Message.EndsWith(TEXT("Operator 'not' requires a Bool value. Got Int.")));
	});

	It(TEXT("Plan_EffectFails_LeavesInputStateUnchanged"), [this]()
	{
		FPlanDomain Domain = FlipNumber();
		static_cast<void>(PlanRoot(Domain, TEXT("flip_all")));
		TestEqual(TEXT("State"), Domain.IsValid() ? Domain.State->ToString() : Domain.Error, FString(TEXT("WorldState(count: 1)")));
	});

	It(TEXT("Plan_SameInputsTwice_ReturnsEqualResults"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::KeyDoor();
		if (!Domain.IsValid())
		{
			AddError(Domain.Error);
			return;
		}
		FHtnPlanner Planner = MakePlanner(Domain);
		const THtnResult<FHtnPlanningResult> First = Planner.Plan(Roots(Domain, {TEXT("escape")}), *Domain.State);
		const THtnResult<FHtnPlanningResult> Second = Planner.Plan(Roots(Domain, {TEXT("escape")}), *Domain.State);
		TestTrue(TEXT("Equal records"), First.HasValue() && Second.HasValue() && First.GetValue().Decompositions == Second.GetValue().Decompositions);
	});

	It(TEXT("Plan_ResultKeepsDomainAlive_AfterCallerReleasesIt"), [this]()
	{
		TOptional<THtnResult<FHtnPlanningResult>> Result;
		{
			FPlanDomain Domain = FPlanDomain::KeyDoor();
			if (!Domain.IsValid())
			{
				AddError(Domain.Error);
				return;
			}
			FHtnPlanner Planner = MakePlanner(Domain);
			Result.Emplace(Planner.Plan(Roots(Domain, {TEXT("escape")}), *Domain.State));
		}
		FHtnWorldValue AtGoal;
		TestTrue(TEXT("Domain alive"), Result->HasValue() && Result->GetValue().Domain->GetPrimitives()[Result->GetValue().Tasks[0]].Id == FName(TEXT("go_to_key")) &&
		                                   Result->GetValue().FinalState.TryGet(TEXT("at_goal"), AtGoal));
	});

	It(TEXT("Plan_StrategyFails_ReturnsItsError"), [this]()
	{
		FPlanDomain Domain = FPlanDomain::Pick(2);
		const THtnResult<FHtnPlanningResult> Result = PlanRoot(Domain, TEXT("pick"), MakeShared<FFailingStrategy>());
		TestEqual(TEXT("Error"), Result.HasError() ? Result.GetError().ToString() : Domain.Error, FString(TEXT("InvalidOperation: strategy failed")));
	});
}
