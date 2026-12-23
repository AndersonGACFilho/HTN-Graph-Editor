#include "Core/Execution/HtnAgentTestKit.h"
#include "Execution/HtnAgent.h"
#include "Misc/AutomationTest.h"

namespace UE::HtnGraph::Private::AgentStopSpec
{
	using namespace UE::HtnGraph::Private::AgentTests;

	/** Options whose goal is at_goal = true. */
	FKitOptions Goal()
	{
		FKitOptions Options;
		Options.Goal = ExecutionTests::Requires(TEXT("at_goal"), Yes());
		return Options;
	}
} // namespace UE::HtnGraph::Private::AgentStopSpec

BEGIN_DEFINE_SPEC(FHtnAgentStopSpec, "HtnGraph.Core.AgentStop", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnAgentStopSpec)

void FHtnAgentStopSpec::Define()
{
	using namespace UE::HtnGraph::Private::AgentTests;
	using namespace UE::HtnGraph::Private::AgentStopSpec;

	It(TEXT("Tick_GoalHolds_StopsWithGoalReached"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Set(TEXT("at_goal"), Yes());
		Kit.Agent({Patrol()}, Goal());

		TestTrue(TEXT("GoalReached"), Kit.Tick().StopReason == TOptional<EHtnAgentStopReason>(EHtnAgentStopReason::GoalReached));
	});

	It(TEXT("Tick_GoalHoldsWhileRunning_AbortsAction"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Running});
		Kit.Agent({Patrol()}, Goal());
		Kit.Tick();
		Kit.Set(TEXT("at_goal"), Yes());
		Kit.Tick();

		TestTrue(TEXT("OnAbort:walk"), Kit.Logged(TEXT("OnAbort:walk")));
	});

	It(TEXT("Tick_PlannerReturnsNoTask_StopsWithNoPlan"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Agent({Impossible()});

		TestTrue(TEXT("NoPlan"), Kit.Tick().StopReason == TOptional<EHtnAgentStopReason>(EHtnAgentStopReason::NoPlan));
	});

	It(TEXT("Tick_AllRootsEmptyMethods_StopsWithNoPlan"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Agent({Sequence(TEXT("idle"))});

		TestTrue(TEXT("NoPlan"), Kit.Tick().StopReason == TOptional<EHtnAgentStopReason>(EHtnAgentStopReason::NoPlan));
	});

	It(TEXT("Tick_FiveConsecutiveFailures_StopsWithStalled"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Failure, EHtnTaskStatus::Failure, EHtnTaskStatus::Failure, EHtnTaskStatus::Failure, EHtnTaskStatus::Failure});
		Kit.Agent({Patrol()});
		const FHtnAgentTickResult Result = Kit.TickTimes(5);

		TestTrue(TEXT("Stalled with message"), Result.StopReason == TOptional<EHtnAgentStopReason>(EHtnAgentStopReason::Stalled) && Result.Message == TEXT("Stalled after 5 failing ticks."));
	});

	It(TEXT("Tick_FailureThenSuccess_ResetsStallCounter"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Failure, EHtnTaskStatus::Failure, EHtnTaskStatus::Success, EHtnTaskStatus::Failure, EHtnTaskStatus::Failure});
		Kit.Script(TEXT("look"), {EHtnTaskStatus::Failure});
		FKitOptions Options;
		Options.StallLimit = 3;
		FHtnAgent& Agent = Kit.Agent({Patrol()}, Options);
		Kit.TickTimes(5);

		TestFalse(TEXT("Stopped"), Agent.IsStopped());
	});

	It(TEXT("Tick_Stopped_RaisesStoppedOnce"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Agent({Impossible()});
		Kit.TickTimes(3);

		TestTrue(TEXT("One NoPlan stop"), Kit.Stops == TArray<EHtnAgentStopReason>{EHtnAgentStopReason::NoPlan});
	});

	It(TEXT("Tick_AfterStop_ReturnsStopReasonWithoutExecuting"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Set(TEXT("at_goal"), Yes());
		Kit.Agent({Patrol()}, Goal());
		Kit.Tick();
		const FHtnAgentTickResult Result = Kit.Tick();

		TestTrue(TEXT("GoalReached without task"), Result.StopReason == TOptional<EHtnAgentStopReason>(EHtnAgentStopReason::GoalReached) && Result.Task == INDEX_NONE &&
		                                               Result.Message == TEXT("Goal reached."));
	});

	It(TEXT("Tick_AfterStop_DoesNotIncrementTickCount"), [this]()
	{
		FAgentTestKit Kit;
		FHtnAgent& Agent = Kit.Agent({Impossible()});
		Kit.TickTimes(3);

		TestEqual(TEXT("Tick count"), Agent.GetTickCount(), int64(1));
	});

	It(TEXT("Resume_AfterNoPlan_ReplansNextTick"), [this]()
	{
		FAgentTestKit Kit;
		FHtnAgent& Agent = Kit.Agent({Impossible()});
		Kit.Tick();
		Kit.Set(TEXT("never"), Yes());
		Agent.Resume();

		TestTrue(TEXT("Requested trigger"), Kit.Tick().ReplanTrigger == TOptional<EHtnReplanTrigger>(EHtnReplanTrigger::Requested));
	});

	It(TEXT("RequestReplan_AfterGoalReached_ClearsStop"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Set(TEXT("at_goal"), Yes());
		FHtnAgent& Agent = Kit.Agent({Patrol()}, Goal());
		Kit.Tick();
		Agent.RequestReplan();

		TestFalse(TEXT("Stopped"), Agent.IsStopped());
	});
}
