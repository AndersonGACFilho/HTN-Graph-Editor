// World state: one slot per interned key, with an undo log of nested trials.
#pragma once

#include <cstddef>
#include <cstdint>
#include <vector>

#include "htn/value.hpp"

namespace htn {

/** Dense id of an interned world state key. */
using KeyId = int32_t;

/**
 * Values by interned key. set() is the only write path; while a trial is open every write
 * is logged so the trial can roll it back. Single owner, not thread-safe.
 */
class WorldState {
public:
    /** Creates a state with `key_count` keys, all missing. */
    explicit WorldState(std::size_t key_count = 0);

    /** Number of keys this state holds. */
    std::size_t key_count() const { return slots_.size(); }

    /** True when `key` is in range and has a value. */
    bool has(KeyId key) const;

    /** The value of `key`; nullptr when the key is out of range or missing. */
    const Value* find(KeyId key) const;

    /** Writes `value` at `key` (in range) and bumps the version. */
    void set(KeyId key, const Value& value);

    /** Dirty counter, incremented by every write and every rollback that changes a slot. */
    uint64_t version() const { return version_; }

    /** Copies the values of `other` (same key count), dropping this state's open trials. */
    void assign(const WorldState& other);

    /** Opens a trial and returns its checkpoint. */
    std::size_t begin_trial();

    /** Closes the innermost trial, keeping its writes (an outer trial may still undo them). */
    void commit_trial(std::size_t checkpoint);

    /** Closes the innermost trial and undoes every write since `checkpoint`. */
    void rollback_trial(std::size_t checkpoint);

    /** Number of open trials. */
    int32_t open_trials() const { return open_trials_; }

private:
    struct Slot {
        bool present = false;
        Value value;
    };

    struct UndoEntry {
        KeyId key;
        Slot previous;
    };

    std::vector<Slot> slots_;
    std::vector<UndoEntry> log_;
    int32_t open_trials_ = 0;
    uint64_t version_ = 0;
};

/** RAII trial: rolls back on destruction unless committed. */
class Trial {
public:
    /** Opens a trial on `state`. */
    explicit Trial(WorldState& state) : state_(state), checkpoint_(state.begin_trial()) {}

    Trial(const Trial&) = delete;
    Trial& operator=(const Trial&) = delete;

    ~Trial() {
        if (open_) {
            state_.rollback_trial(checkpoint_);
        }
    }

    /** Keeps the trial's writes. */
    void commit() {
        if (open_) {
            state_.commit_trial(checkpoint_);
            open_ = false;
        }
    }

private:
    WorldState& state_;
    std::size_t checkpoint_;
    bool open_ = true;
};

}  // namespace htn
