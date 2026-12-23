#include "Core/Execution/HtnAgentTestKit.h"
#include "Effects/HtnEffectType.h"
#include "Execution/HtnAgent.h"
#include "Misc/AutomationTest.h"
#include "Planning/HtnRandomStrategy.h"

namespace UE::HtnGraph::Private::AgentTickSpec
{
	using namespace UE::HtnGraph::Private::AgentTests;

	/** Twelve tasks chosen by an agent planning Wander with the seeded random strategy. */
	TArray<FString> RunWander()
	{
		FAgentTestKit Kit;
		Kit.Agent({Wander()}, FKitOptions(), MakeShared<FHtnRandomStrategy>(7));
		TArray<FString> Tasks;
		for (int32 Index = 0; Index < 12; ++Index)
		{
			Tasks.Add(Kit.Id(Kit.Tick().Task));
		}
		return Tasks;
	}
} // namespace UE::HtnGraph::Private::AgentTickSpec

BEGIN_DEFINE_SPEC(FHtnAgentTickSpec, "HtnGraph.Core.AgentTick", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnAgentTickSpec)

void FHtnAgentTickSpec::Define()
{
	using namespace UE::HtnGraph::Private::AgentTests;
	using namespace UE::HtnGraph::Private::AgentTickSpec;

	It(TEXT("Tick_FirstTick_Replans"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Agent({Patrol()});

		TestTrue(TEXT("Replanned"), Kit.Tick().bReplanned);
	});

	It(TEXT("Tick_FirstTick_TriggerIsNoPlan"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Agent({Patrol()});
		const FHtnAgentTickResult Result = Kit.Tick();

		TestTrue(TEXT("NoPlan trigger"), Result.ReplanTrigger == TOptional<EHtnReplanTrigger>(EHtnReplanTrigger::NoPlan));
	});

	It(TEXT("Tick_FirstTick_ExecutesFirstPrimitive"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Agent({Patrol()});

		TestEqual(TEXT("Task"), Kit.Id(Kit.Tick().Task), FString(TEXT("walk")));
	});

	It(TEXT("Tick_Running_KeepsSameTaskNextTick"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Running});
		Kit.Agent({Patrol()});
		Kit.Tick();

		TestEqual(TEXT("Task"), Kit.Id(Kit.Tick().Task), FString(TEXT("walk")));
	});

	It(TEXT("Tick_Running_CallsOnStartOnce"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Running, EHtnTaskStatus::Running});
		Kit.Agent({Patrol()});
		Kit.TickTimes(2);

		TestEqual(TEXT("OnStart calls"), Kit.Count(TEXT("OnStart:walk")), 1);
	});

	It(TEXT("Tick_Success_AdvancesCursor"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Agent({Patrol()});

		TestTrue(TEXT("Remaining [look]"), Kit.Ids(Kit.Tick().GetRemainingPlan()) == TArray<FString>{TEXT("look")});
	});

	It(TEXT("Tick_SuccessWithPlanAndExecuteEffect_WritesBlackboard"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Agent({Sequence(TEXT("fetch"), {Prim(TEXT("pick"), {}, {ExecutionTests::SetTo(TEXT("has_key"), Yes(), EHtnEffectType::PlanAndExecute)})})});
		Kit.Tick();

		TestTrue(TEXT("has_key written"), Kit.Has(TEXT("has_key")));
	});

	It(TEXT("Tick_SuccessWithPlanOnlyEffect_LeavesBlackboard"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Agent({Sequence(TEXT("fetch"), {Prim(TEXT("pick"), {}, {ExecutionTests::SetTo(TEXT("has_key"), Yes(), EHtnEffectType::PlanOnly)})})});
		Kit.Tick();

		TestFalse(TEXT("has_key written"), Kit.Has(TEXT("has_key")));
	});

	It(TEXT("Tick_Failure_EmptiesRemainingPlan"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Failure});
		Kit.Agent({Patrol()});

		TestEqual(TEXT("Remaining"), Kit.Tick().GetRemainingPlan().Num(), 0);
	});

	It(TEXT("Tick_AfterFailure_ReplansWithActionFailedTrigger"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Failure});
		Kit.Agent({Patrol()});
		Kit.Tick();

		TestTrue(TEXT("ActionFailed trigger"), Kit.Tick().ReplanTrigger == TOptional<EHtnReplanTrigger>(EHtnReplanTrigger::ActionFailed));
	});

	It(TEXT("Tick_PlanCompleted_ReplansFromRoots"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Agent({Patrol()});

		TestTrue(TEXT("PlanCompleted trigger"), Kit.TickTimes(3).ReplanTrigger == TOptional<EHtnReplanTrigger>(EHtnReplanTrigger::PlanCompleted));
	});

	It(TEXT("Tick_NoBlackboardChange_DoesNotValidate"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Running, EHtnTaskStatus::Running});
		Kit.Agent({Patrol()});
		Kit.TickTimes(3);

		TestEqual(TEXT("Validations"), Kit.Validations, 0);
	});

	It(TEXT("Tick_BlackboardChanged_Validates"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Running, EHtnTaskStatus::Running});
		Kit.Agent({Patrol()});
		Kit.Tick();
		Kit.Set(TEXT("noise"), Num(1));
		Kit.Tick();

		TestEqual(TEXT("Validations"), Kit.Validations, 1);
	});

	It(TEXT("Tick_ActionEndedPreviousTick_Validates"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Agent({Patrol()});
		Kit.TickTimes(2);

		TestEqual(TEXT("Validations"), Kit.Validations, 1);
	});

	It(TEXT("Tick_ValidateEveryTickOption_ValidatesWithoutChange"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Running, EHtnTaskStatus::Running, EHtnTaskStatus::Running});
		FKitOptions Options;
		Options.bValidateOnlyWhenChanged = false;
		Kit.Agent({Patrol()}, Options);
		Kit.TickTimes(3);

		TestEqual(TEXT("Validations"), Kit.Validations, 2);
	});

	It(TEXT("Tick_InfeasibleTask_ReplansSameTick"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Set(TEXT("door_locked"), No());
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Running});
		Kit.Agent({Enter()});
		Kit.Tick();
		Kit.Set(TEXT("door_locked"), Yes());
		const FHtnAgentTickResult Result = Kit.Tick();

		TestTrue(TEXT("InfeasibleTask trigger and violation"), Result.ReplanTrigger == TOptional<EHtnReplanTrigger>(EHtnReplanTrigger::InfeasibleTask) && Result.Violation.IsValid() &&
		                                                           Result.Violation->Kind == EHtnPlanViolationKind::InfeasibleTask);
	});

	It(TEXT("Tick_UnjustifiedMethod_ReplansSameTick"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Set(TEXT("route_is_dangerous"), Yes());
		Kit.Script(TEXT("take_detour"), {EHtnTaskStatus::Running});
		Kit.Agent({ReachExit()});
		Kit.Tick();
		Kit.Set(TEXT("route_is_dangerous"), No());
		const FHtnAgentTickResult Result = Kit.Tick();

		TestTrue(TEXT("UnjustifiedMethod trigger, walk_direct"), Result.ReplanTrigger == TOptional<EHtnReplanTrigger>(EHtnReplanTrigger::UnjustifiedMethod) &&
		                                                             Kit.Id(Result.Task) == TEXT("walk_direct"));
	});

	It(TEXT("Tick_ViolationWhileRunning_CallsOnAbort"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Set(TEXT("route_is_dangerous"), Yes());
		Kit.Script(TEXT("take_detour"), {EHtnTaskStatus::Running});
		Kit.Agent({ReachExit()});
		Kit.Tick();
		Kit.Set(TEXT("route_is_dangerous"), No());
		Kit.Tick();

		TestEqual(TEXT("Log"), FString::Join(Kit.Log, TEXT(" ")),
		          FString(TEXT("OnStart:take_detour Tick:take_detour OnAbort:take_detour OnStart:walk_direct Tick:walk_direct OnEnd:walk_direct:Success")));
	});

	It(TEXT("Tick_ViolationWhileRunning_ReportsAbortedTask"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Set(TEXT("route_is_dangerous"), Yes());
		Kit.Script(TEXT("take_detour"), {EHtnTaskStatus::Running});
		Kit.Agent({ReachExit()});
		Kit.Tick();
		Kit.Set(TEXT("route_is_dangerous"), No());

		TestEqual(TEXT("Aborted task"), Kit.Id(Kit.Tick().AbortedTask), FString(TEXT("take_detour")));
	});

	It(TEXT("Tick_ViolationBeforeStart_DoesNotCallOnAbort"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Set(TEXT("door_locked"), No());
		Kit.Agent({Enter()});
		Kit.Tick();
		Kit.Set(TEXT("door_locked"), Yes());
		Kit.Tick();

		TestFalse(TEXT("OnAbort called"), Kit.Logged(TEXT("OnAbort:walk")) || Kit.Logged(TEXT("OnAbort:open_door")));
	});

	It(TEXT("Tick_BlackboardChanged_RaisesBlackboardChanged"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Running, EHtnTaskStatus::Running});
		Kit.Agent({Patrol()});
		Kit.Tick();
		Kit.Set(TEXT("noise"), Num(1));
		Kit.Tick();

		TestTrue(TEXT("Snapshot holds noise"), !Kit.Snapshots.IsEmpty() && Kit.Snapshots.Last()->Contains(TEXT("noise")));
	});

	It(TEXT("Tick_TwoAgentsSameSeed_ProduceSameResults"), [this]()
	{
		TestTrue(TEXT("Same tasks"), RunWander() == RunWander());
	});

	// The #22 worked example (conformance case 3): tick 1 plans [take_detour, cross_detour] with NoPlan and take_detour
	// runs; route_is_dangerous turns false; tick 2 reports UnjustifiedMethod on reach_exit.safe_route, aborts
	// take_detour, replans [walk_direct], raises the plan change and executes walk_direct.
	It(TEXT("Tick_CaseThreeWorkedExample_FollowsSpec"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Set(TEXT("route_is_dangerous"), Yes());
		Kit.Script(TEXT("take_detour"), {EHtnTaskStatus::Running});
		Kit.Agent({ReachExit()});
		const FHtnAgentTickResult First = Kit.Tick();
		const bool bTickOne = First.ReplanTrigger == TOptional<EHtnReplanTrigger>(EHtnReplanTrigger::NoPlan) &&
		                      Kit.Ids(First.GetPlannedTasks()) == TArray<FString>{TEXT("take_detour"), TEXT("cross_detour")} && Kit.Id(First.Task) == TEXT("take_detour") &&
		                      First.Status == TOptional<EHtnTaskStatus>(EHtnTaskStatus::Running);
		Kit.Set(TEXT("route_is_dangerous"), No());
		const FHtnAgentTickResult Second = Kit.Tick();
		const bool bTickTwo = Second.ReplanTrigger == TOptional<EHtnReplanTrigger>(EHtnReplanTrigger::UnjustifiedMethod) && Second.Violation.IsValid() &&
		                      Second.Violation->Kind == EHtnPlanViolationKind::UnjustifiedMethod &&
		                      Second.Violation->Method == Kit.GetDomain().FindMethod(TEXT("reach_exit.safe_route")) && Kit.Id(Second.AbortedTask) == TEXT("take_detour") &&
		                      Kit.Ids(Second.GetPlannedTasks()) == TArray<FString>{TEXT("walk_direct")} && Kit.Id(Second.Task) == TEXT("walk_direct") &&
		                      Second.Status == TOptional<EHtnTaskStatus>(EHtnTaskStatus::Success);
		const bool bChanged = Kit.Changes.Num() == 2 && Kit.Changes[1].Trigger == EHtnReplanTrigger::UnjustifiedMethod &&
		                      Kit.Ids(Kit.Changes[1].NewPlan.GetTasks()) == TArray<FString>{TEXT("walk_direct")};

		TestTrue(TEXT("Case 3 follows the spec"), bTickOne && bTickTwo && bChanged);
	});

	It(TEXT("Tick_NoChange_ResultSharesPlanArrays"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Running, EHtnTaskStatus::Running, EHtnTaskStatus::Running});
		FHtnAgent& Agent = Kit.Agent({Patrol()});
		const FHtnAgentTickResult First = Kit.Tick();
		const FHtnAgentTickResult Second = Kit.Tick();

		TestTrue(TEXT("Shared tasks"), Second.PlanAfterTick.GetTasks().GetData() == First.PlanAfterTick.GetTasks().GetData() &&
		                                   Agent.GetPlan().GetTasks().GetData() == First.PlanAfterTick.GetTasks().GetData());
	});
}
