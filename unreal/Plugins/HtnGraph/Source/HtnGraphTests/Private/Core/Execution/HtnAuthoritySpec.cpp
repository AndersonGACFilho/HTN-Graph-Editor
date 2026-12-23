#include "Core/Execution/HtnAgentTestKit.h"
#include "Execution/HtnAgent.h"
#include "Execution/HtnAuthority.h"
#include "Execution/HtnSharedFactChannel.h"
#include "Misc/AutomationTest.h"
#include "Planning/HtnPlanner.h"

namespace UE::HtnGraph::Private::AuthoritySpec
{
	using namespace UE::HtnGraph::Private::AgentTests;

	FKitOptions WithAuthority(const TSharedRef<FSwitchableAuthority>& Authority)
	{
		FKitOptions Options;
		Options.Authority = Authority;
		return Options;
	}
} // namespace UE::HtnGraph::Private::AuthoritySpec

BEGIN_DEFINE_SPEC(FHtnAuthoritySpec, "HtnGraph.Core.Authority", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnAuthoritySpec)

void FHtnAuthoritySpec::Define()
{
	using namespace UE::HtnGraph::Private::AgentTests;
	using namespace UE::HtnGraph::Private::AuthoritySpec;

	It(TEXT("Tick_WithoutAuthority_DoesNotPlan"), [this]()
	{
		const TSharedRef<FSwitchableAuthority> Authority = MakeShared<FSwitchableAuthority>();
		Authority->bHasAuthority = false;
		FAgentTestKit Kit;
		FHtnAgent& Agent = Kit.Agent({Patrol()}, WithAuthority(Authority));
		int32 Plans = 0;
		const FHtnEventSubscription Subscription = Agent.GetPlanner().OnPlanBuilt().Subscribe([&Plans](const FHtnPlanningStats&)
		{
			++Plans;
		});
		Kit.Tick();

		TestEqual(TEXT("Plans"), Plans, 0);
	});

	It(TEXT("Tick_WithoutAuthority_DoesNotExecute"), [this]()
	{
		const TSharedRef<FSwitchableAuthority> Authority = MakeShared<FSwitchableAuthority>();
		Authority->bHasAuthority = false;
		FAgentTestKit Kit;
		Kit.Agent({Patrol()}, WithAuthority(Authority));
		Kit.Tick();

		TestTrue(TEXT("No call, no instance"), Kit.Log.IsEmpty() && Kit.Created == 0);
	});

	It(TEXT("Tick_WithoutAuthority_ReportsSkipped"), [this]()
	{
		const TSharedRef<FSwitchableAuthority> Authority = MakeShared<FSwitchableAuthority>();
		Authority->bHasAuthority = false;
		FAgentTestKit Kit;
		Kit.Agent({Patrol()}, WithAuthority(Authority));

		TestTrue(TEXT("Skipped"), Kit.Tick().bSkippedWithoutAuthority);
	});

	It(TEXT("Tick_LosesAuthorityWhileRunning_CallsOnAbortOnce"), [this]()
	{
		const TSharedRef<FSwitchableAuthority> Authority = MakeShared<FSwitchableAuthority>();
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Running});
		Kit.Agent({Patrol()}, WithAuthority(Authority));
		Kit.Tick();
		Authority->bHasAuthority = false;
		Kit.TickTimes(3);

		TestEqual(TEXT("OnAbort calls"), Kit.Count(TEXT("OnAbort:walk")), 1);
	});

	It(TEXT("Tick_LosesAuthority_ClearsPlan"), [this]()
	{
		const TSharedRef<FSwitchableAuthority> Authority = MakeShared<FSwitchableAuthority>();
		FAgentTestKit Kit;
		FHtnAgent& Agent = Kit.Agent({Patrol()}, WithAuthority(Authority));
		Kit.Tick();
		Authority->bHasAuthority = false;
		Kit.Tick();

		TestEqual(TEXT("Plan tasks"), Agent.GetPlan().GetTasks().Num(), 0);
	});

	It(TEXT("Tick_RegainsAuthority_ReplansWithAuthorityGained"), [this]()
	{
		const TSharedRef<FSwitchableAuthority> Authority = MakeShared<FSwitchableAuthority>();
		FAgentTestKit Kit;
		Kit.Agent({Patrol()}, WithAuthority(Authority));
		Kit.Tick();
		Authority->bHasAuthority = false;
		Kit.Tick();
		Authority->bHasAuthority = true;

		TestTrue(TEXT("AuthorityGained trigger"), Kit.Tick().ReplanTrigger == TOptional<EHtnReplanTrigger>(EHtnReplanTrigger::AuthorityGained));
	});

	It(TEXT("Tick_WithoutAuthority_DoesNotCountStall"), [this]()
	{
		const TSharedRef<FSwitchableAuthority> Authority = MakeShared<FSwitchableAuthority>();
		FAgentTestKit Kit;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Failure});
		FKitOptions Options = WithAuthority(Authority);
		Options.StallLimit = 2;
		FHtnAgent& Agent = Kit.Agent({Patrol()}, Options);
		Kit.Tick();
		Authority->bHasAuthority = false;
		Kit.TickTimes(3);

		TestFalse(TEXT("Stopped"), Agent.IsStopped());
	});

	It(TEXT("Tick_WithoutAuthority_SharedFactStillWritten"), [this]()
	{
		const TSharedRef<FSwitchableAuthority> Authority = MakeShared<FSwitchableAuthority>();
		Authority->bHasAuthority = false;
		FAgentTestKit Kit;
		FHtnSharedFactChannel Channel;
		Kit.Agent({Patrol()}, WithAuthority(Authority)).ListenTo(Channel);
		Kit.Tick();
		Channel.Raise(TEXT("alarm_raised"), Yes());

		TestTrue(TEXT("alarm_raised written"), Kit.Has(TEXT("alarm_raised")));
	});

	It(TEXT("ProcessFrame_QueuedAgentWithoutAuthority_IsDropped"), [this]()
	{
		const TSharedRef<FHtnPlanningQueue> Queue = MakeQueue();
		const TSharedRef<FSwitchableAuthority> Authority = MakeShared<FSwitchableAuthority>();
		FAgentTestKit Kit;
		FKitOptions Options = WithAuthority(Authority);
		Options.PlanningQueue = Queue;
		Kit.Agent({Patrol()}, Options);
		Kit.Tick();
		Authority->bHasAuthority = false;
		const int32 Built = ProcessFrame(*Queue);

		TestTrue(TEXT("Dropped without a plan"), Built == 0 && Queue->GetPendingCount() == 0);
	});

	It(TEXT("Options_NoAuthorityGiven_UsesLocalAuthority"), [this]()
	{
		FAgentTestKit Kit;
		FHtnAgent& Agent = Kit.Agent({Patrol()});
		const FHtnAgentTickResult Result = Kit.Tick();

		TestTrue(TEXT("No authority object, ticks with authority"), !Agent.GetOptions().Authority.IsValid() && !Result.bSkippedWithoutAuthority && Agent.HadAuthority());
	});

	It(TEXT("LocalAuthority_HasAuthority_ReturnsTrue"), [this]()
	{
		TestTrue(TEXT("Has authority"), FHtnLocalAuthority().HasAuthority());
	});
}
