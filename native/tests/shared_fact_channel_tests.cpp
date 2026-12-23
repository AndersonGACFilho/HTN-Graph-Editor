// #23 and #68: every test of the C# SharedFactChannelTests on the core's channel and agent listeners
// (delivery, key filter, unchanged values, isolation and unsubscription). Disposing the C# listening handle
// reads as Agent::stop_listening with the listener's id.
#include <cstdint>
#include <string>
#include <vector>

#include "agent_support.hpp"
#include "htn/agent.hpp"
#include "test_framework.hpp"

namespace {

using htn_test::AgentKit;
using htn_test::kRunning;
using htn_test::patrol;
using htn_test::raise;
using htn_test::yes;

int64_t listen(htn::Agent& agent, htn::SharedFactChannel& channel, const std::vector<std::string>* keys = nullptr) {
    int64_t listener = 0;
    htn::ErrorInfo error;
    HTN_CHECK(agent.listen_to(channel, keys, listener, error) == htn::Status::Ok);
    return listener;
}

}  // namespace

HTN_TEST(Raise_ListeningAgent_WritesBlackboard) {
    AgentKit kit;
    htn::SharedFactChannel channel;
    listen(kit.agent({patrol()}), channel);
    raise(channel, "alarm_raised", yes());

    HTN_CHECK(kit.has("alarm_raised") && kit.get("alarm_raised").strict_equals(yes()));
}

HTN_TEST(Raise_KeyNotAccepted_DoesNotWrite) {
    AgentKit kit;
    htn::SharedFactChannel channel;
    const std::vector<std::string> keys{"alarm_raised"};
    listen(kit.agent({patrol()}), channel, &keys);
    raise(channel, "door_open", yes());

    HTN_CHECK(!kit.has("door_open"));
}

HTN_TEST(Raise_SameValueAlreadyPresent_DoesNotChangeVersion) {
    AgentKit kit;
    htn::SharedFactChannel channel;
    kit.set("alarm_raised", yes());
    listen(kit.agent({patrol()}), channel);
    const int64_t version = kit.blackboard().version();
    raise(channel, "alarm_raised", yes());

    HTN_CHECK(kit.blackboard().version() == version);
}

HTN_TEST(Raise_NextTick_TriggersValidation) {
    AgentKit kit;
    htn::SharedFactChannel channel;
    kit.script("walk", {kRunning, kRunning});
    htn::Agent& agent = kit.agent({patrol()});
    listen(agent, channel);
    kit.tick();
    raise(channel, "alarm_raised", yes());
    kit.tick();

    HTN_CHECK(kit.validations == 1);
}

HTN_TEST(Raise_NoTick_DoesNotPlan) {
    AgentKit kit;
    htn::SharedFactChannel channel;
    listen(kit.agent({patrol()}), channel);
    raise(channel, "alarm_raised", yes());

    HTN_CHECK(kit.changes.empty());
}

HTN_TEST(ListenTo_DisposeHandle_StopsWriting) {
    AgentKit kit;
    htn::SharedFactChannel channel;
    htn::Agent& agent = kit.agent({patrol()});
    agent.stop_listening(listen(agent, channel));
    raise(channel, "alarm_raised", yes());

    HTN_CHECK(!kit.has("alarm_raised"));
}

HTN_TEST(Dispose_Agent_StopsWriting) {
    AgentKit kit;
    htn::SharedFactChannel channel;
    htn::Agent& agent = kit.agent({patrol()});
    listen(agent, channel);
    htn::ErrorInfo error;
    agent.dispose(error);

    HTN_CHECK(!channel.fact_raised().has_subscribers());
}

HTN_TEST(Raise_OtherChannel_DoesNotReachAgent) {
    AgentKit kit;
    htn::SharedFactChannel other;
    htn::SharedFactChannel listened;
    listen(kit.agent({patrol()}), listened);
    raise(other, "alarm_raised", yes());

    HTN_CHECK(!kit.has("alarm_raised"));
}

HTN_TEST(ListenTo_TwoChannels_ReceivesBoth) {
    AgentKit kit;
    htn::SharedFactChannel first;
    htn::SharedFactChannel second;
    htn::Agent& agent = kit.agent({patrol()});
    listen(agent, first);
    listen(agent, second);
    raise(first, "alarm_raised", yes());
    raise(second, "door_open", yes());

    HTN_CHECK(kit.has("alarm_raised") && kit.has("door_open"));
}
