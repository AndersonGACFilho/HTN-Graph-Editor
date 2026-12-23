#include "Core/Execution/HtnAgentTestKit.h"
#include "Execution/HtnAction.h"
#include "Execution/HtnActionRegistry.h"
#include "Execution/HtnAgent.h"
#include "Execution/HtnAgentContext.h"
#include "Execution/HtnSharedFactChannel.h"
#include "Misc/AutomationTest.h"
#include "Native/HtnNativeDomainBuilder.h"
#include "Native/HtnNativeEffectListBuilder.h"
#include "Native/HtnNativeWorldStateWriter.h"
#include "Native/HtnNativeCompoundBuilder.h"
#include "Native/HtnNativeMethodBuilder.h"
#include "Native/HtnNativePrimitiveBuilder.h"
#include "Planning/HtnDepthFirstStrategy.h"
#include "Planning/HtnPlanner.h"

namespace UE::HtnGraph::Private::AgentControlSpec
{
	using namespace UE::HtnGraph::Private::AgentTests;

	/** An action that always succeeds. */
	class FSucceed final : public FHtnAction
	{
	public:
		virtual EHtnTaskStatus Tick(FHtnAgentContext&) override { return EHtnTaskStatus::Success; }
	};

	/** A domain whose only primitive applies a free-logic effect set that fails while planning. */
	TSharedRef<const FHtnNativeDomain> FailingDomain()
	{
		FHtnNativeDomainBuilder Builder(TEXT("Test"), TEXT("test"));
		Builder.Key(TEXT("noise"));
		Builder.AddCustomEffectSet(TEXT("Broken"), EHtnEffectType::PlanOnly, [](FHtnNativeWorldStateWriter&)
		{
			return false;
		});
		Builder.Compound(TEXT("fail"), TEXT("fail")).Method(TEXT("fail.only"), TEXT("fail.only")).Action(TEXT("break"), TEXT("break")).Do(TEXT("test.break")).Effect(TEXT("Broken"));
		THtnResult<TSharedRef<const FHtnNativeDomain>> Built = Builder.Build();
		checkf(Built.HasValue(), TEXT("The failing domain does not build: %s"), Built.HasError() ? *Built.GetError().ToString() : TEXT(""));
		return Built.StealValue();
	}
} // namespace UE::HtnGraph::Private::AgentControlSpec

BEGIN_DEFINE_SPEC(FHtnAgentControlSpec, "HtnGraph.Core.AgentControl", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnAgentControlSpec)

void FHtnAgentControlSpec::Define()
{
	using namespace UE::HtnGraph::Private::AgentTests;
	using namespace UE::HtnGraph::Private::AgentControlSpec;

	It(TEXT("SetRootTasks_NextTick_PlansNewRoots"), [this]()
	{
		FAgentTestKit Kit;
		FHtnAgent& Agent = Kit.Agent({Patrol(), Sequence(TEXT("guard"), {Prim(TEXT("stand"))})});
		Kit.Tick();
		static_cast<void>(Agent.SetRootTasks({Kit.Root(TEXT("guard"))}));

		TestEqual(TEXT("Task"), Kit.Id(Kit.Tick().Task), FString(TEXT("stand")));
	});

	It(TEXT("SetRootTasks_WhileRunning_AbortsOnNextTick"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Running});
		FHtnAgent& Agent = Kit.Agent({Patrol(), Sequence(TEXT("guard"), {Prim(TEXT("stand"))})});
		Kit.Tick();
		static_cast<void>(Agent.SetRootTasks({Kit.Root(TEXT("guard"))}));
		const bool bAbortedBeforeTick = Kit.Logged(TEXT("OnAbort:walk"));
		Kit.Tick();

		TestTrue(TEXT("Aborted on the next tick only"), !bAbortedBeforeTick && Kit.Logged(TEXT("OnAbort:walk")));
	});

	It(TEXT("SetRootTasks_TriggerIsRootTasksChanged"), [this]()
	{
		FAgentTestKit Kit;
		FHtnAgent& Agent = Kit.Agent({Patrol()});
		Kit.Tick();
		static_cast<void>(Agent.SetRootTasks({Agent.GetRootTasks()[0]}));

		TestTrue(TEXT("RootTasksChanged trigger"), Kit.Tick().ReplanTrigger == TOptional<EHtnReplanTrigger>(EHtnReplanTrigger::RootTasksChanged));
	});

	It(TEXT("SetRootTasks_CallerMutatesList_RootsUnchanged"), [this]()
	{
		FAgentTestKit Kit;
		FHtnAgent& Agent = Kit.Agent({Patrol()});
		TArray<FHtnNativeTaskRef> Roots{Kit.Root(TEXT("patrol"))};
		static_cast<void>(Agent.SetRootTasks(Roots));
		Roots.Reset();

		TestTrue(TEXT("Roots kept"), Agent.GetRootTasks().Num() == 1 && Agent.GetRootTasks()[0] == Kit.Root(TEXT("patrol")));
	});

	It(TEXT("RequestReplan_TriggerIsRequested"), [this]()
	{
		FAgentTestKit Kit;
		FHtnAgent& Agent = Kit.Agent({Patrol()});
		Kit.Tick();
		Agent.RequestReplan();

		TestTrue(TEXT("Requested trigger"), Kit.Tick().ReplanTrigger == TOptional<EHtnReplanTrigger>(EHtnReplanTrigger::Requested));
	});

	It(TEXT("PlanChanged_Violation_CarriesCutPlanCursor"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Set(TEXT("route_is_dangerous"), Yes());
		Kit.Script(TEXT("take_detour"), {EHtnTaskStatus::Running});
		Kit.Agent({ReachExit()});
		Kit.Tick();
		Kit.Set(TEXT("route_is_dangerous"), No());
		Kit.Tick();
		const FHtnExecutablePlan& Previous = Kit.Changes.Last().PreviousPlan;

		TestTrue(TEXT("Cut at take_detour, started"), Kit.Id(Previous.GetCurrent()) == TEXT("take_detour") && Previous.IsCurrentStarted());
	});

	It(TEXT("PlanChanged_ActionFailed_PreviousPlanCursorAtFailedTask"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Script(TEXT("look"), {EHtnTaskStatus::Failure});
		Kit.Agent({Patrol()});
		Kit.TickTimes(3);

		TestEqual(TEXT("Cursor"), Kit.Id(Kit.Changes.Last().PreviousPlan.GetCurrent()), FString(TEXT("look")));
	});

	It(TEXT("PlanChanged_NoPlan_NewPlanIsEmpty"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Agent({Impossible()});
		Kit.Tick();

		TestTrue(TEXT("One change with an empty plan"), Kit.Changes.Num() == 1 && Kit.Changes[0].NewPlan.GetTasks().IsEmpty());
	});

	It(TEXT("Create_UnregisteredAction_ReturnsInvalidOperationError"), [this]()
	{
		const TSharedRef<const FHtnNativeDomain> Domain = BuildDomain({Patrol()});
		const TSharedRef<FHtnActionRegistry> Registry = MakeShared<FHtnActionRegistry>();
		static_cast<void>(Registry->Register(TEXT("test.walk"), []()
		{
			return TUniquePtr<FHtnAction>(MakeUnique<FSucceed>());
		}));
		THtnResult<TUniquePtr<FHtnAgent>> Created =
		    FHtnAgent::Create(MakeUnique<FHtnPlanner>(Domain, MakeShared<FHtnDepthFirstStrategy>()), Registry, MakeShared<FHtnAgentContext>(TEXT("other"), FHtnNativeWorldState(Domain)),
			                  {FHtnNativeTaskRef::Compound(Domain->FindCompound(TEXT("patrol")))});

		TestTrue(TEXT("InvalidOperation with the C# message"),
		         Created.HasError() && Created.GetError().Kind == EHtnErrorKind::InvalidOperation &&
		             Created.GetError().Message == TEXT("Primitive tasks [look] have no action or use action ids that are not registered: [test.look]."));
	});

	It(TEXT("Destructor_WhileRunning_CallsOnAbort"), [this]()
	{
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Running});
		Kit.Agent({Patrol()});
		Kit.Tick();
		Kit.DestroyAgent();

		TestTrue(TEXT("OnAbort:walk"), Kit.Logged(TEXT("OnAbort:walk")));
	});

	It(TEXT("Tick_PlannerFails_ReturnsErrorAndKeepsState"), [this]()
	{
		const TSharedRef<const FHtnNativeDomain> Domain = FailingDomain();
		const TSharedRef<FHtnActionRegistry> Registry = MakeShared<FHtnActionRegistry>();
		static_cast<void>(Registry->Register(TEXT("test.break"), []()
		{
			return TUniquePtr<FHtnAction>(MakeUnique<FSucceed>());
		}));
		THtnResult<TUniquePtr<FHtnAgent>> Created =
		    FHtnAgent::Create(MakeUnique<FHtnPlanner>(Domain, MakeShared<FHtnDepthFirstStrategy>()), Registry, MakeShared<FHtnAgentContext>(TEXT("guard"), FHtnNativeWorldState(Domain)),
			                  {FHtnNativeTaskRef::Compound(Domain->FindCompound(TEXT("fail")))});
		if (!TestTrue(TEXT("Created"), Created.HasValue()))
		{
			return;
		}
		FHtnAgent& Agent = *Created.GetValue();
		const THtnResult<FHtnAgentTickResult> First = Agent.Tick();
		const THtnResult<FHtnAgentTickResult> Second = Agent.Tick();

		TestTrue(TEXT("Callback error, agent unchanged and retrying"), First.HasError() && First.GetError().Kind == EHtnErrorKind::Callback &&
		                                                                   First.GetError().Message == TEXT("Free-logic effect set 'Broken' failed with code -1.") &&
		                                                                   !Agent.IsStopped() && Agent.GetPlan().IsComplete() && Agent.GetTickCount() == 2 && Second.HasError());
	});

	It(TEXT("Destructor_QueuedAgent_LeavesQueue"), [this]()
	{
		const TSharedRef<FHtnPlanningQueue> Queue = MakeQueue();
		FHtnSharedFactChannel Channel;
		FAgentTestKit Kit;
		FAgentTestKit Other;
		FKitOptions Options;
		Options.PlanningQueue = Queue;
		FHtnAgent& Agent = Kit.Agent({Patrol()}, Options);
		Other.Agent({Patrol()}, Options);
		Agent.ListenTo(Channel);
		Kit.Tick();
		Other.Tick();
		const int32 Before = Queue->GetPendingCount();
		Kit.DestroyAgent();
		Channel.Raise(TEXT("alarm_raised"), Yes());

		TestTrue(TEXT("Pending reduced by one, fact not written"), Before == 2 && Queue->GetPendingCount() == 1 && !Kit.Has(TEXT("alarm_raised")));
	});

	It(TEXT("Destructor_ChannelDestroyedFirst_DoesNotCrash"), [this]()
	{
		FAgentTestKit Kit;
		FHtnAgent& Agent = Kit.Agent({Patrol()});
		{
			FHtnSharedFactChannel Channel;
			Agent.ListenTo(Channel);
			Channel.Raise(TEXT("alarm_raised"), Yes());
		}
		FHtnSharedFactChannel Later;
		Agent.StopListening(Later);
		Kit.DestroyAgent();

		TestTrue(TEXT("Fact written before the channel went away"), Kit.Has(TEXT("alarm_raised")));
	});

	It(TEXT("ListenTo_SameChannelTwice_ReplacesFilter"), [this]()
	{
		FAgentTestKit Kit;
		FHtnSharedFactChannel Channel;
		FHtnAgent& Agent = Kit.Agent({Patrol()});
		Agent.ListenTo(Channel, TSet<FName>{TEXT("alarm_raised")});
		Agent.ListenTo(Channel, TSet<FName>{TEXT("door_open")});
		Channel.Raise(TEXT("alarm_raised"), Yes());
		Channel.Raise(TEXT("door_open"), Yes());

		TestTrue(TEXT("Only the second filter applies"), !Kit.Has(TEXT("alarm_raised")) && Kit.Has(TEXT("door_open")));
	});
}
