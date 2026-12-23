#include "Core/Execution/HtnAgentTestKit.h"
#include "Execution/HtnAgent.h"
#include "Execution/HtnSharedFactChannel.h"
#include "Misc/AutomationTest.h"

BEGIN_DEFINE_SPEC(FHtnSharedFactChannelSpec, "HtnGraph.Core.SharedFactChannel", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnSharedFactChannelSpec)

void FHtnSharedFactChannelSpec::Define()
{
	using namespace UE::HtnGraph::Private::AgentTests;

	It(TEXT("Raise_ListeningAgent_WritesBlackboard"), [this]()
	{
		FAgentTestKit Kit;
		FHtnSharedFactChannel Channel;
		Kit.Agent({Patrol()}).ListenTo(Channel);
		Channel.Raise(TEXT("alarm_raised"), Yes());

		TestTrue(TEXT("alarm_raised = true"), Kit.Has(TEXT("alarm_raised")) && Kit.Get(TEXT("alarm_raised")).StrictEquals(Yes()));
	});

	It(TEXT("Raise_KeyNotAccepted_DoesNotWrite"), [this]()
	{
		FAgentTestKit Kit;
		FHtnSharedFactChannel Channel;
		Kit.Agent({Patrol()}).ListenTo(Channel, TSet<FName>{TEXT("alarm_raised")});
		Channel.Raise(TEXT("door_open"), Yes());

		TestFalse(TEXT("door_open written"), Kit.Has(TEXT("door_open")));
	});

	It(TEXT("Raise_SameValueAlreadyPresent_DoesNotChangeVersion"), [this]()
	{
		FAgentTestKit Kit;
		FHtnSharedFactChannel Channel;
		Kit.Set(TEXT("alarm_raised"), Yes());
		Kit.Agent({Patrol()}).ListenTo(Channel);
		const int64 Version = Kit.GetBlackboard().GetVersion();
		Channel.Raise(TEXT("alarm_raised"), Yes());

		TestEqual(TEXT("Version"), Kit.GetBlackboard().GetVersion(), Version);
	});

	It(TEXT("Raise_NextTick_TriggersValidation"), [this]()
	{
		FAgentTestKit Kit;
		FHtnSharedFactChannel Channel;
		Kit.Script(TEXT("walk"), {EHtnTaskStatus::Running, EHtnTaskStatus::Running});
		Kit.Agent({Patrol()}).ListenTo(Channel);
		Kit.Tick();
		Channel.Raise(TEXT("alarm_raised"), Yes());
		Kit.Tick();

		TestEqual(TEXT("Validations"), Kit.Validations, 1);
	});

	It(TEXT("Raise_NoTick_DoesNotPlan"), [this]()
	{
		FAgentTestKit Kit;
		FHtnSharedFactChannel Channel;
		Kit.Agent({Patrol()}).ListenTo(Channel);
		Channel.Raise(TEXT("alarm_raised"), Yes());

		TestEqual(TEXT("Plan changes"), Kit.Changes.Num(), 0);
	});

	It(TEXT("StopListening_Channel_StopsWriting"), [this]()
	{
		FAgentTestKit Kit;
		FHtnSharedFactChannel Channel;
		FHtnAgent& Agent = Kit.Agent({Patrol()});
		Agent.ListenTo(Channel);
		Agent.StopListening(Channel);
		Channel.Raise(TEXT("alarm_raised"), Yes());

		TestFalse(TEXT("alarm_raised written"), Kit.Has(TEXT("alarm_raised")));
	});

	It(TEXT("Destructor_Agent_StopsWriting"), [this]()
	{
		FAgentTestKit Kit;
		FHtnSharedFactChannel Channel;
		Kit.Agent({Patrol()}).ListenTo(Channel);
		Kit.DestroyAgent();
		Channel.Raise(TEXT("alarm_raised"), Yes());

		TestFalse(TEXT("alarm_raised written"), Kit.Has(TEXT("alarm_raised")));
	});

	It(TEXT("Raise_OtherChannel_DoesNotReachAgent"), [this]()
	{
		FAgentTestKit Kit;
		FHtnSharedFactChannel Other;
		FHtnSharedFactChannel Listened;
		Kit.Agent({Patrol()}).ListenTo(Listened);
		Other.Raise(TEXT("alarm_raised"), Yes());

		TestFalse(TEXT("alarm_raised written"), Kit.Has(TEXT("alarm_raised")));
	});

	It(TEXT("ListenTo_TwoChannels_ReceivesBoth"), [this]()
	{
		FAgentTestKit Kit;
		FHtnSharedFactChannel First;
		FHtnSharedFactChannel Second;
		FHtnAgent& Agent = Kit.Agent({Patrol()});
		Agent.ListenTo(First);
		Agent.ListenTo(Second);
		First.Raise(TEXT("alarm_raised"), Yes());
		Second.Raise(TEXT("door_open"), Yes());

		TestTrue(TEXT("Both written"), Kit.Has(TEXT("alarm_raised")) && Kit.Has(TEXT("door_open")));
	});

	It(TEXT("Raise_Subscriber_ReceivesFactAfterAgents"), [this]()
	{
		FAgentTestKit Kit;
		FHtnSharedFactChannel Channel;
		Kit.Agent({Patrol()}).ListenTo(Channel);
		bool bWrittenFirst = false;
		const FHtnEventSubscription Subscription = Channel.OnFactRaised().Subscribe([&Kit, &bWrittenFirst](const FHtnSharedFact& Fact)
		{
			bWrittenFirst = Fact == FHtnSharedFact{TEXT("alarm_raised"), Yes()} && Kit.Has(TEXT("alarm_raised"));
		});
		Channel.Raise(TEXT("alarm_raised"), Yes());

		TestTrue(TEXT("Handler saw the written fact"), bWrittenFirst);
	});
}
