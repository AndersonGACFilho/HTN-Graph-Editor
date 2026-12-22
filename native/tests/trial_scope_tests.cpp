// Port of HtnGraph.Tests.World.TrialScopeTests (#8). A TrialScope is htn::Trial (RAII: the
// destructor is Dispose) or a trial id used with WorldState::close_trial; an exception type reads
// as the status the core returns (InvalidOperationException is InvalidOperation).
// TrialCycle_AfterWarmUp_DoesNotAllocate counts operator new.
#include <stdexcept>
#include <utility>

#include "allocation_counter.hpp"
#include "htn/world_state.hpp"
#include "test_framework.hpp"
#include "world_support.hpp"

using htn::Status;
using htn::Trial;
using htn::TrialId;
using htn::WorldState;
using htn_test::b;
using htn_test::i;
using htn_test::symbols_with;

namespace {

// Keys a = 0, b = 1.
const htn::Symbols& ab() {
    static const htn::Symbols symbols = symbols_with({"a", "b"});
    return symbols;
}

bool holds_only(const WorldState& state, htn::KeyId key, const htn::Value& value) {
    WorldState expected(ab());
    expected.set(key, value);
    return state.content_equals(expected);
}

void cycle(WorldState& state) {
    const TrialId outer = state.begin_trial();
    state.set(0, i(2));
    const TrialId inner = state.begin_trial();
    state.set(0, i(3));
    state.commit_trial(inner);
    state.close_trial(inner);
    state.close_trial(outer);
}

}  // namespace

HTN_TEST(Dispose_Uncommitted_RestoresOverwrittenValue) {
    WorldState state(ab());
    state.set(0, i(1));
    {
        Trial trial(state);
        state.set(0, i(2));
    }
    HTN_CHECK(state.find(0)->strict_equals(i(1)));
}

HTN_TEST(Dispose_Uncommitted_RemovesCreatedKey) {
    WorldState state(ab());
    {
        Trial trial(state);
        state.set(1, b(true));
    }
    HTN_CHECK(!state.has(1));
}

HTN_TEST(Dispose_Committed_KeepsWrites) {
    WorldState state(ab());
    state.set(0, i(1));
    {
        Trial trial(state);
        state.set(0, i(2));
        trial.commit();
    }
    HTN_CHECK(state.find(0)->strict_equals(i(2)));
}

HTN_TEST(Dispose_SameKeyWrittenTwice_RestoresValueBeforeTrial) {
    WorldState state(ab());
    state.set(0, i(1));
    {
        Trial trial(state);
        state.set(0, i(2));
        state.set(0, i(3));
    }
    HTN_CHECK(state.find(0)->strict_equals(i(1)));
}

HTN_TEST(Dispose_OuterUncommittedAfterInnerCommitted_UndoesInnerWrites) {
    WorldState state(ab());
    state.set(0, i(1));
    const TrialId outer = state.begin_trial();
    state.set(0, i(2));
    const TrialId inner = state.begin_trial();
    state.set(1, b(true));
    state.commit_trial(inner);
    state.close_trial(inner);
    state.close_trial(outer);
    HTN_CHECK(holds_only(state, 0, i(1)));
}

HTN_TEST(Dispose_InnerUncommittedOuterCommitted_KeepsOnlyOuterWrites) {
    WorldState state(ab());
    const TrialId outer = state.begin_trial();
    state.set(0, i(2));
    const TrialId inner = state.begin_trial();
    state.set(1, b(true));
    state.close_trial(inner);
    state.commit_trial(outer);
    state.close_trial(outer);
    HTN_CHECK(holds_only(state, 0, i(2)));
}

HTN_TEST(Dispose_ExceptionInsideUsing_RollsBack) {
    WorldState state(ab());
    state.set(0, i(1));
#if defined(__cpp_exceptions)
    try {
        Trial trial(state);
        state.set(0, i(2));
        throw std::runtime_error("boom");
    } catch (const std::runtime_error&) {
    }
#else
    {
        Trial trial(state);
        state.set(0, i(2));
    }
#endif
    HTN_CHECK(state.find(0)->strict_equals(i(1)));
}

HTN_TEST(Dispose_Twice_IsNoOp) {
    WorldState state(ab());
    const TrialId trial = state.begin_trial();
    state.close_trial(trial);
    state.set(0, i(1));
    HTN_CHECK(state.close_trial(trial) == Status::Ok && state.has(0));
}

HTN_TEST(Dispose_OuterWhileInnerOpen_ThrowsInvalidOperationException) {
    WorldState state(ab());
    const TrialId outer = state.begin_trial();
    state.begin_trial();
    HTN_CHECK(state.close_trial(outer) == Status::InvalidOperation
              && state.last_error().message == "Trials must be disposed in reverse order of creation");
}

HTN_TEST(Dispose_OuterWhileInnerOpen_LeavesStateUnchanged) {
    WorldState state(ab());
    const TrialId outer = state.begin_trial();
    state.set(0, i(1));
    state.begin_trial();
    state.close_trial(outer);
    HTN_CHECK(state.trial_depth() == 2 && state.has(0));
}

HTN_TEST(Dispose_DefaultHandle_IsNoOp) {
    Trial trial;
    HTN_CHECK(trial.close() == Status::Ok);
}

HTN_TEST(Commit_AfterDispose_ThrowsInvalidOperationException) {
    WorldState state(ab());
    const TrialId trial = state.begin_trial();
    state.close_trial(trial);
    HTN_CHECK(state.commit_trial(trial) == Status::InvalidOperation
              && state.last_error().message == "The trial is not open");
}

HTN_TEST(Commit_DefaultHandle_ThrowsInvalidOperationException) {
    Trial trial;
    WorldState state(ab());
    HTN_CHECK(trial.commit() == Status::InvalidOperation && state.commit_trial(0) == Status::InvalidOperation);
}

HTN_TEST(Commit_Twice_KeepsWrites) {
    WorldState state(ab());
    const TrialId trial = state.begin_trial();
    state.set(0, i(1));
    state.commit_trial(trial);
    state.commit_trial(trial);
    state.close_trial(trial);
    HTN_CHECK(state.has(0));
}

HTN_TEST(Set_OutsideTrial_IsNotRolledBackByLaterTrial) {
    WorldState state(ab());
    state.set(0, i(1));
    {
        Trial trial(state);
        state.set(1, i(2));
    }
    HTN_CHECK(holds_only(state, 0, i(1)));
}

HTN_TEST(TrialDepth_TwoNestedTrials_IsTwo) {
    WorldState state(ab());
    state.begin_trial();
    state.begin_trial();
    HTN_CHECK(state.trial_depth() == 2);
}

HTN_TEST(IsOpen_AfterDispose_IsFalse) {
    WorldState state(ab());
    Trial trial(state);
    trial.close();
    HTN_CHECK(!trial.is_open());
}

HTN_TEST(TrialCycle_AfterWarmUp_DoesNotAllocate) {
    WorldState state(ab());
    state.set(0, i(1));
    cycle(state);
    const int64_t before = htn_test::allocation_count();
    cycle(state);
    HTN_CHECK(htn_test::allocation_count() == before);
}

// Native additions: the #8 worked example, and the RAII handle.
HTN_TEST(WorkedExample_OuterRollback_RestoresAAndRemovesB) {
    WorldState state(ab());
    state.set(0, i(1));
    {
        Trial outer(state);
        state.set(0, i(2));
        {
            Trial inner(state);
            state.set(1, b(true));
            inner.commit();
        }
        HTN_CHECK(state.to_string() == "WorldState(a: 2, b: true)");
    }
    HTN_CHECK(state.to_string() == "WorldState(a: 1)");
}

HTN_TEST(MoveConstruct_OpenScope_MovedFromIsClosed) {
    WorldState state(ab());
    Trial first(state);
    Trial second(std::move(first));
    HTN_CHECK(!first.is_open() && second.is_open());
}

HTN_TEST(Close_LastTrial_ClearsTheLogSoLaterTrialsStartEmpty) {
    WorldState state(ab());
    {
        Trial committed(state);
        state.set(0, i(1));
        committed.commit();
    }
    {
        Trial rolled_back(state);
        state.set(1, i(2));
    }
    HTN_CHECK(holds_only(state, 0, i(1)));
}
