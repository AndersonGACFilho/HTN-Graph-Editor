// #23 and #68: every test of the C# PlanningQueueTests on the core's planning queue (deferral, budgets, order,
// adoption and isolation), with the rule 16 worked example (thirty alarmed agents, four plans per frame).
// `Throws<X>Exception` reads as the status the core returns; the C# Func<TimeSpan> clock is a QueueClock in
// 100 ns ticks.
#include <cstdint>
#include <memory>
#include <vector>

#include "agent_support.hpp"
#include "htn/agent.hpp"
#include "test_framework.hpp"

namespace {

using htn_test::AgentKit;
using htn_test::KitOptions;
using htn_test::kRunning;
using htn_test::make_queue;
using htn_test::patrol;
using htn_test::process_frame;
using htn_test::SteppingClock;
using htn_test::yes;

using Kits = std::vector<std::unique_ptr<AgentKit>>;

KitOptions queued(htn::PlanningQueue& queue) {
    KitOptions options;
    options.planning_queue = &queue;
    return options;
}

htn::Agent& patrol_agent(AgentKit& kit, htn::PlanningQueue& queue) { return kit.agent({patrol()}, queued(queue)); }

Kits patrol_agents(int32_t count, htn::PlanningQueue& queue) {
    Kits kits;
    for (int32_t i = 0; i < count; ++i) {
        kits.push_back(std::make_unique<AgentKit>());
        patrol_agent(*kits.back(), queue);
    }
    return kits;
}

void tick_all(Kits& kits) {
    for (auto& kit : kits) {
        kit->tick();
    }
}

// C# Watcher; `keep_running` also keeps the alert's run action running (so it never asks for a new plan).
std::unique_ptr<AgentKit> watcher(htn::PlanningQueue& queue, htn::SharedFactChannel& channel,
                                  bool keep_running = false) {
    auto kit = std::make_unique<AgentKit>();
    kit->set("alarm_raised", htn_test::no());
    kit->script("idle", std::vector<int32_t>(10, kRunning));
    if (keep_running) {
        kit->script("run", std::vector<int32_t>(10, kRunning));
    }
    htn::Agent& agent = kit->agent({htn_test::watch()}, queued(queue));
    int64_t listener = 0;
    htn::ErrorInfo error;
    agent.listen_to(channel, nullptr, listener, error);
    return kit;
}

}  // namespace

HTN_TEST(Tick_ReplanNeeded_ReturnsWaitingForPlanning) {
    const auto queue = make_queue();
    AgentKit kit;
    patrol_agent(kit, *queue);

    HTN_CHECK(kit.tick().waiting_for_planning);
}

HTN_TEST(Tick_ReplanNeeded_AbortsRunningAction) {
    const auto queue = make_queue();
    AgentKit kit;
    kit.script("walk", {kRunning});
    htn::Agent& agent = patrol_agent(kit, *queue);
    kit.tick();
    process_frame(*queue);
    kit.tick();
    htn::ErrorInfo error;
    agent.request_replan(error);
    kit.tick();

    HTN_CHECK(kit.logged("OnAbort:walk"));
}

HTN_TEST(Tick_ReplanNeeded_EnqueuesOnce) {
    const auto queue = make_queue();
    AgentKit kit;
    patrol_agent(kit, *queue);
    kit.tick();
    kit.tick();

    HTN_CHECK(queue->pending_count() == 1);
}

HTN_TEST(ProcessFrame_OneAgent_BuildsOnePlan) {
    const auto queue = make_queue();
    AgentKit kit;
    patrol_agent(kit, *queue);
    kit.tick();

    HTN_CHECK(process_frame(*queue) == 1);
}

HTN_TEST(ProcessFrame_SixAgentsBudgetFour_DefersTwo) {
    const auto queue = make_queue(4);
    Kits kits = patrol_agents(6, *queue);
    tick_all(kits);
    process_frame(*queue);

    HTN_CHECK(queue->pending_count() == 2);
}

HTN_TEST(ProcessFrame_TimeBudgetExceeded_DefersRest) {
    SteppingClock clock{10.0};
    const auto queue = make_queue(10, 15.0, clock.clock());
    Kits kits = patrol_agents(4, *queue);
    tick_all(kits);
    process_frame(*queue);

    HTN_CHECK(queue->pending_count() == 2);
}

HTN_TEST(ProcessFrame_SlowFirstPlan_StillBuildsOne) {
    SteppingClock clock{100.0};
    const auto queue = make_queue(10, 1.0, clock.clock());
    Kits kits = patrol_agents(3, *queue);
    tick_all(kits);

    HTN_CHECK(process_frame(*queue) == 1);
}

HTN_TEST(ProcessFrame_ServesFirstInFirstOut) {
    const auto queue = make_queue(1);
    Kits kits = patrol_agents(3, *queue);
    kits[1]->tick();
    kits[0]->tick();
    kits[2]->tick();
    process_frame(*queue);

    HTN_CHECK(queue->is_queued(kits[0]->agent()) && !queue->is_queued(kits[1]->agent())
              && queue->is_queued(kits[2]->agent()));
}

HTN_TEST(ProcessFrame_StoppedAgent_IsSkippedWithoutCounting) {
    const auto queue = make_queue(1);
    AgentKit stopping;
    KitOptions options = queued(*queue);
    options.goal = htn_test::needs("at_goal", yes());
    stopping.agent({patrol()}, options);
    AgentKit waiting;
    patrol_agent(waiting, *queue);
    stopping.tick();
    waiting.tick();
    stopping.set("at_goal", yes());
    stopping.tick();
    process_frame(*queue);

    HTN_CHECK(!queue->is_queued(waiting.agent()));
}

HTN_TEST(Tick_AfterProcessFrame_AdoptsPlanAndExecutes) {
    const auto queue = make_queue();
    AgentKit kit;
    patrol_agent(kit, *queue);
    kit.tick();
    process_frame(*queue);

    HTN_CHECK(kit.id(kit.tick().task) == "walk");
}

HTN_TEST(Tick_AfterProcessFrame_RaisesPlanChangedWithStoredTrigger) {
    const auto queue = make_queue();
    AgentKit kit;
    patrol_agent(kit, *queue);
    kit.tick();
    process_frame(*queue);
    kit.tick();

    HTN_CHECK(kit.changes.size() == 1 && kit.changes[0].trigger == htn::ReplanTrigger::NoPlan);
}

HTN_TEST(Tick_BlackboardChangedSincePlanning_ValidatesStoredPlan) {
    const auto queue = make_queue();
    AgentKit kit;
    patrol_agent(kit, *queue);
    kit.tick();
    process_frame(*queue);
    kit.set("noise", htn_test::num(1));
    kit.tick();

    HTN_CHECK(kit.validations == 1);
}

HTN_TEST(Tick_StoredPlanInvalid_ReenqueuesAtBack) {
    const auto queue = make_queue(1);
    AgentKit kit;
    kit.set("door_locked", htn_test::no());
    htn::Agent& entering = kit.agent({htn_test::enter()}, queued(*queue));
    AgentKit other;
    patrol_agent(other, *queue);
    kit.tick();
    other.tick();
    process_frame(*queue);
    kit.set("door_locked", yes());
    kit.tick();
    process_frame(*queue);

    HTN_CHECK(queue->is_queued(entering) && !queue->is_queued(other.agent()));
}

HTN_TEST(SetRootTasks_WithStoredPlan_DiscardsIt) {
    const auto queue = make_queue();
    AgentKit kit;
    htn::Agent& agent = patrol_agent(kit, *queue);
    kit.tick();
    process_frame(*queue);
    const std::vector<htn::TaskRef> roots(agent.root_tasks().begin(), agent.root_tasks().end());
    htn::ErrorInfo error;
    agent.set_root_tasks(roots, error);

    HTN_CHECK(kit.tick().waiting_for_planning);
}

HTN_TEST(Tick_GoalReachedWhileQueued_LeavesQueue) {
    const auto queue = make_queue();
    AgentKit kit;
    KitOptions options = queued(*queue);
    options.goal = htn_test::needs("at_goal", yes());
    htn::Agent& agent = kit.agent({patrol()}, options);
    kit.tick();
    kit.set("at_goal", yes());
    kit.tick();

    HTN_CHECK(!queue->is_queued(agent));
}

HTN_TEST(Dispose_QueuedAgent_LeavesQueue) {
    const auto queue = make_queue();
    AgentKit kit;
    htn::Agent& agent = patrol_agent(kit, *queue);
    kit.tick();
    htn::ErrorInfo error;
    agent.dispose(error);

    HTN_CHECK(queue->pending_count() == 0);
}

HTN_TEST(ProcessFrame_ThirtyAgentsBudgetFour_TakesEightFrames) {
    const auto queue = make_queue(4);
    htn::SharedFactChannel channel;
    Kits kits;
    for (int32_t i = 0; i < 30; ++i) {
        kits.push_back(watcher(*queue, channel));
    }
    tick_all(kits);
    while (queue->pending_count() > 0) {
        process_frame(*queue);
    }
    tick_all(kits);
    htn_test::raise(channel, "alarm_raised", yes());
    tick_all(kits);
    std::vector<int32_t> deferred;
    std::vector<int32_t> built;
    const htn::EventSubscription subscription =
        queue->frame_processed().subscribe([&deferred, &built](const htn::PlanningQueueFrame& frame) {
            deferred.push_back(frame.deferred);
            built.push_back(frame.plans_built);
        });
    while (queue->pending_count() > 0) {
        process_frame(*queue);
    }

    HTN_CHECK(deferred == std::vector<int32_t>({26, 22, 18, 14, 10, 6, 2, 0})
              && built == std::vector<int32_t>({4, 4, 4, 4, 4, 4, 4, 2}));
}

HTN_TEST(ProcessFrame_RaisesFrameProcessedWithDeferredCount) {
    const auto queue = make_queue(4);
    int32_t deferred = -1;
    const htn::EventSubscription subscription = queue->frame_processed().subscribe(
        [&deferred](const htn::PlanningQueueFrame& frame) { deferred = frame.deferred; });
    Kits kits = patrol_agents(6, *queue);
    tick_all(kits);
    process_frame(*queue);

    HTN_CHECK(deferred == 2);
}

HTN_TEST(Constructor_ZeroPlansPerFrame_ThrowsArgumentOutOfRangeException) {
    std::unique_ptr<htn::PlanningQueue> queue;
    htn::ErrorInfo error;
    const htn::Status status = htn::PlanningQueue::make(0, 0.0, {}, queue, error);

    HTN_CHECK(status == htn::Status::Argument && error.argument == htn::ArgumentKind::MaxPlansPerFrame
              && error.message == "Max plans per frame must be at least 1, got 0." && queue == nullptr);
}

HTN_TEST(ProcessFrame_TwoQueues_AreIndependent) {
    const auto first = make_queue();
    const auto second = make_queue();
    AgentKit first_kit;
    patrol_agent(first_kit, *first);
    AgentKit second_kit;
    patrol_agent(second_kit, *second);
    first_kit.tick();
    second_kit.tick();
    process_frame(*first);

    HTN_CHECK(second->pending_count() == 1);
}

// #23 rule 16: after the alarm the thirty agents adopt their plans in the order they enqueued.
HTN_TEST(ProcessFrame_ThirtyAgentsBudgetFour_AdoptInEnqueueOrder) {
    const auto queue = make_queue(4);
    htn::SharedFactChannel channel;
    Kits kits;
    for (int32_t i = 0; i < 30; ++i) {
        kits.push_back(watcher(*queue, channel, true));
    }
    tick_all(kits);
    while (queue->pending_count() > 0) {
        process_frame(*queue);
    }
    tick_all(kits);
    htn_test::raise(channel, "alarm_raised", yes());
    for (auto it = kits.rbegin(); it != kits.rend(); ++it) {
        (*it)->tick();
    }
    std::vector<int32_t> adopted;
    while (queue->pending_count() > 0) {
        process_frame(*queue);
        for (int32_t i = 29; i >= 0; --i) {
            AgentKit& kit = *kits[static_cast<std::size_t>(i)];
            const htn::AgentTickResult& result = kit.tick();
            if (result.replanned && kit.id(result.task) == "run") {
                adopted.push_back(i);
            }
        }
    }
    std::vector<int32_t> expected;
    for (int32_t i = 29; i >= 0; --i) {
        expected.push_back(i);
    }

    HTN_CHECK(adopted == expected);
}
