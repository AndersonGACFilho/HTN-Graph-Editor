// #24 rule 8 and #68: the C# TwoWorldsTests on the core: two worlds (agents, channel, queue) in one process
// sharing a read-only domain give the same results interleaved as alone, and never leak facts or plans.
#include <cstdint>
#include <memory>
#include <string>
#include <vector>

#include "agent_support.hpp"
#include "htn/agent.hpp"
#include "htn/strategies.hpp"
#include "test_framework.hpp"

namespace {

using htn_test::AgentKit;
using htn_test::KitOptions;
using htn_test::kRunning;

const char* trigger_name(const htn::AgentTickResult& result) {
    if (!result.replanned) {
        return "";
    }
    switch (result.trigger) {
        case htn::ReplanTrigger::NoPlan: return "NoPlan";
        case htn::ReplanTrigger::PlanCompleted: return "PlanCompleted";
        case htn::ReplanTrigger::ActionFailed: return "ActionFailed";
        case htn::ReplanTrigger::InfeasibleTask: return "InfeasibleTask";
        case htn::ReplanTrigger::UnjustifiedMethod: return "UnjustifiedMethod";
        case htn::ReplanTrigger::Requested: return "Requested";
        case htn::ReplanTrigger::RootTasksChanged: return "RootTasksChanged";
        case htn::ReplanTrigger::AuthorityGained: return "AuthorityGained";
    }
    return "?";
}

/** Three watchers, one channel and one queue of two plans per frame (members destroyed agents first). */
class World {
public:
    World(const htn::Domain& domain, int32_t alarm_frame) : alarm_frame_(alarm_frame), queue(htn_test::make_queue(2)) {
        for (int32_t i = 0; i < 3; ++i) {
            auto kit = std::make_unique<AgentKit>();
            kit->set("alarm_raised", htn_test::no());
            kit->script("idle", std::vector<int32_t>(20, kRunning));
            KitOptions options;
            options.planning_queue = queue.get();
            htn::Agent& agent = kit->agent_over(domain, {"watch"}, options);
            int64_t listener = 0;
            htn::ErrorInfo error;
            agent.listen_to(channel, nullptr, listener, error);
            kits.push_back(std::move(kit));
        }
    }

    void frame(int32_t frame) {
        if (frame == alarm_frame_) {
            htn_test::raise(channel, "alarm_raised", htn_test::yes());
        }
        htn_test::process_frame(*queue);
        tick_agents();
    }

    void tick_agents() {
        for (auto& kit : kits) {
            const htn::AgentTickResult& result = kit->tick();
            results.push_back(std::to_string(result.tick_index) + ":" + kit->id(result.task) + ":"
                              + trigger_name(result) + ":" + (result.waiting_for_planning ? "True" : "False"));
        }
    }

private:
    int32_t alarm_frame_;

public:
    htn::SharedFactChannel channel;
    std::unique_ptr<htn::PlanningQueue> queue;
    std::vector<std::unique_ptr<AgentKit>> kits;
    std::vector<std::string> results;
};

std::vector<std::string> concat(const std::vector<std::string>& first, const std::vector<std::string>& second) {
    std::vector<std::string> out(first);
    out.insert(out.end(), second.begin(), second.end());
    return out;
}

}  // namespace

HTN_TEST(TwoWorlds_InterleavedTicks_MatchIsolatedRuns) {
    const auto domain = htn_test::build_domain({htn_test::watch()});
    World alone_first(*domain, 3);
    World alone_second(*domain, 5);
    for (int32_t frame = 0; frame < 10; ++frame) {
        alone_first.frame(frame);
    }
    for (int32_t frame = 0; frame < 10; ++frame) {
        alone_second.frame(frame);
    }
    World first(*domain, 3);
    World second(*domain, 5);
    for (int32_t frame = 0; frame < 10; ++frame) {
        first.frame(frame);
        second.frame(frame);
    }

    HTN_CHECK(concat(first.results, second.results) == concat(alone_first.results, alone_second.results));
}

HTN_TEST(TwoWorlds_FactRaisedInFirst_AbsentFromSecond) {
    const auto domain = htn_test::build_domain({htn_test::watch()});
    World first(*domain, -1);
    World second(*domain, -1);
    htn_test::raise(first.channel, "alarm_raised", htn_test::yes());
    bool all_false = true;
    for (const auto& kit : second.kits) {
        all_false = all_false && kit->get("alarm_raised").strict_equals(htn_test::no());
    }

    HTN_CHECK(all_false);
}

HTN_TEST(TwoWorlds_QueueOfFirst_DoesNotServeSecond) {
    const auto domain = htn_test::build_domain({htn_test::watch()});
    World first(*domain, -1);
    World second(*domain, -1);
    first.tick_agents();
    second.tick_agents();
    htn_test::process_frame(*first.queue);

    HTN_CHECK(second.queue->pending_count() == 3);
}

HTN_TEST(TwoWorlds_SameSeedRandomStrategy_SameOrders) {
    const auto domain = htn_test::build_domain({htn_test::wander()});
    htn::RandomStrategy first_strategy(7);
    htn::RandomStrategy second_strategy(7);
    AgentKit first;
    first.agent_over(*domain, {"wander"}, {}, &first_strategy);
    AgentKit second;
    second.agent_over(*domain, {"wander"}, {}, &second_strategy);
    std::vector<std::string> first_tasks;
    std::vector<std::string> second_tasks;
    for (int32_t i = 0; i < 12; ++i) {
        first_tasks.push_back(first.id(first.tick().task));
        second_tasks.push_back(second.id(second.tick().task));
    }

    HTN_CHECK(second_tasks == first_tasks);
}
