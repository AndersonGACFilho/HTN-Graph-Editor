// #21 and #68: the lifecycle tests of the C# ActionExecutionTests, driven through an agent (the core's
// ActionExecution is the record of one execution; the agent makes the calls). An action that throws reads as a
// negative callback return (Status::Callback); Abort reads as the agent's abort of its current execution (a
// requested replan, or dispose), and its C# return value as the aborted task the tick reports.
#include <string>
#include <vector>

#include "agent_support.hpp"
#include "htn/agent.hpp"
#include "test_framework.hpp"

namespace {

using htn_test::AgentKit;
using htn_test::kRunning;
using htn_test::prim;
using htn_test::sequence;

// [aim], then [look] when `two` (an action after aim).
htn::Agent& aim_agent(AgentKit& kit, bool two = false) {
    std::vector<htn_test::Sub> subtasks{prim("aim")};
    if (two) {
        subtasks.push_back(prim("look"));
    }
    return kit.agent({sequence("shoot", subtasks)});
}

}  // namespace

HTN_TEST(Tick_FirstCall_CallsOnStartBeforeTick) {
    AgentKit kit;
    kit.script("aim", {kRunning});
    aim_agent(kit);
    kit.tick();

    HTN_CHECK(kit.log == std::vector<std::string>({"OnStart:aim", "Tick:aim"}));
}

HTN_TEST(Tick_SecondCall_DoesNotCallOnStartAgain) {
    AgentKit kit;
    kit.script("aim", {kRunning, kRunning});
    aim_agent(kit);
    kit.tick_times(2);

    HTN_CHECK(kit.log == std::vector<std::string>({"OnStart:aim", "Tick:aim", "Tick:aim"}));
}

HTN_TEST(Tick_Running_StateIsRunning) {
    AgentKit kit;
    kit.script("aim", {kRunning});
    htn::Agent& agent = aim_agent(kit);
    kit.tick();

    HTN_CHECK(agent.current_execution() != nullptr
              && agent.current_execution()->state == htn::ActionExecutionState::Running);
}

HTN_TEST(Tick_Success_CallsOnEndWithSuccess) {
    AgentKit kit;
    aim_agent(kit);
    kit.tick();

    HTN_CHECK(kit.log == std::vector<std::string>({"OnStart:aim", "Tick:aim", "OnEnd:aim:Success"}));
}

HTN_TEST(Tick_Failure_CallsOnEndWithFailure) {
    AgentKit kit;
    kit.script("aim", {htn_test::kFailure});
    aim_agent(kit);
    kit.tick();

    HTN_CHECK(kit.log == std::vector<std::string>({"OnStart:aim", "Tick:aim", "OnEnd:aim:Failure"}));
}

// The agent never ticks an ended execution: it drops it at the end call and the next tick of the same task
// starts a new execution.
HTN_TEST(Tick_AfterEnded_ThrowsInvalidOperationException) {
    AgentKit kit;
    htn::Agent& agent = aim_agent(kit);
    kit.tick();
    const bool dropped = agent.current_execution() == nullptr;
    kit.tick();

    HTN_CHECK(dropped
              && kit.log
                     == std::vector<std::string>({"OnStart:aim", "Tick:aim", "OnEnd:aim:Success", "OnStart:aim",
                                                  "Tick:aim", "OnEnd:aim:Success"}));
}

HTN_TEST(Tick_UndefinedStatus_ThrowsInvalidOperationException) {
    AgentKit kit;
    kit.script("aim", {7});
    aim_agent(kit);
    kit.tick();

    HTN_CHECK(kit.status == htn::Status::InvalidOperation
              && kit.error.message == "Action 'test.aim' returned undefined status 7.");
}

HTN_TEST(Tick_OnStartThrows_StateStaysNotStarted) {
    AgentKit kit;
    kit.throw_on_start("aim");
    htn::Agent& agent = aim_agent(kit);
    kit.tick();

    HTN_CHECK(kit.status == htn::Status::Callback && agent.current_execution() != nullptr
              && agent.current_execution()->state == htn::ActionExecutionState::NotStarted);
}

HTN_TEST(Tick_TickThrows_StateIsRunning) {
    AgentKit kit;
    kit.script("aim", {htn_test::kThrow});
    htn::Agent& agent = aim_agent(kit);
    kit.tick();

    HTN_CHECK(kit.status == htn::Status::Callback && agent.current_execution() != nullptr
              && agent.current_execution()->state == htn::ActionExecutionState::Running);
}

HTN_TEST(Abort_Running_CallsOnAbort) {
    AgentKit kit;
    kit.script("aim", {kRunning});
    htn::Agent& agent = aim_agent(kit);
    kit.tick();
    htn::ErrorInfo error;
    agent.request_replan(error);
    kit.tick();

    HTN_CHECK(kit.logged("OnAbort:aim") && kit.id(agent.last_result().aborted_task) == "aim");
}

HTN_TEST(Abort_Running_DoesNotCallOnEnd) {
    AgentKit kit;
    kit.script("aim", {kRunning});
    htn::Agent& agent = aim_agent(kit);
    kit.tick();
    htn::ErrorInfo error;
    agent.dispose(error);

    HTN_CHECK(kit.log == std::vector<std::string>({"OnStart:aim", "Tick:aim", "OnAbort:aim"}));
}

HTN_TEST(Abort_NotStarted_ReturnsFalse) {
    AgentKit kit;
    kit.throw_on_start("aim");
    htn::Agent& agent = aim_agent(kit);
    kit.tick();
    htn::ErrorInfo error;
    agent.dispose(error);

    HTN_CHECK(!kit.logged("OnAbort:aim") && agent.is_disposed());
}

HTN_TEST(Abort_Ended_ReturnsFalse) {
    AgentKit kit;
    htn::Agent& agent = aim_agent(kit, true);
    kit.tick();
    htn::ErrorInfo error;
    agent.request_replan(error);
    const htn::AgentTickResult& result = kit.tick();

    HTN_CHECK(result.aborted_task == -1 && !kit.logged("OnAbort:aim"));
}

HTN_TEST(Abort_Twice_CallsOnAbortOnce) {
    AgentKit kit;
    kit.script("aim", {kRunning});
    htn::Agent& agent = aim_agent(kit);
    kit.tick();
    htn::ErrorInfo error;
    agent.dispose(error);
    agent.dispose(error);

    HTN_CHECK(kit.count("OnAbort:aim") == 1);
}

// The engine pool sees one Rent and one Return per execution that started, whether it ended or was aborted.
HTN_TEST(Tick_EndedAndAborted_ReturnEveryRentedInstance) {
    AgentKit kit;
    kit.script("aim", {htn_test::kSuccess, kRunning});
    htn::Agent& agent = aim_agent(kit);
    kit.tick();
    kit.tick();
    htn::ErrorInfo error;
    agent.dispose(error);

    HTN_CHECK(kit.rents == 2 && kit.returns == 2);
}
