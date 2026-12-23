// World state: one slot per interned key, an overflow pool for run-time strings, and an undo log
// of nested trials (C# WorldState and TrialScope, #8).
#pragma once

#include <cstddef>
#include <cstdint>
#include <span>
#include <string>
#include <string_view>
#include <vector>

#include "htn/api.hpp"
#include "htn/status.hpp"
#include "htn/string_pool.hpp"
#include "htn/value.hpp"

namespace htn {

/** Dense id of an interned world state key. */
using KeyId = int32_t;

/** Id of a trial, unique per state and never reused; 0 is the closed (default) handle. */
using TrialId = int64_t;

/** One key and its value. */
struct Entry {
    KeyId key = -1;
    Value value;
};

/**
 * Values by interned key. set() is the only write path; while a trial is open every write is
 * logged so the trial can roll it back. String values hold ids: the domain's literals, or texts
 * the state interned at run time into its own overflow pool (looked up in the domain first, so
 * equal text has equal id). The symbols (the domain's) must outlive the state. Single owner, not
 * thread-safe.
 */
class HTN_CORE_API WorldState {
public:
    /** Creates a state with one slot per key of `symbols`, every key missing. */
    explicit WorldState(const Symbols& symbols);

    WorldState(const WorldState&) = delete;
    WorldState& operator=(const WorldState&) = delete;

    /** The symbols (keys and domain strings) of this state. */
    const Symbols& symbols() const { return *symbols_; }

    /** Number of key slots (the domain's key count). */
    std::size_t key_count() const { return slots_.size(); }

    /** Number of keys present. */
    int32_t count() const { return count_; }

    /** True when `key` is a key id of this state's symbols. */
    bool is_key(KeyId key) const { return key >= 0 && static_cast<std::size_t>(key) < slots_.size(); }

    /** True when `key` is in range and has a value. */
    bool has(KeyId key) const;

    /** The value of `key`; nullptr when the key is out of range or missing. */
    const Value* find(KeyId key) const;

    /** Writes the value of a present key to `out`; false when the key is missing. */
    bool try_get(KeyId key, Value& out) const;

    /**
     * Writes `value` at `key` and bumps the version; logged while a trial is open, even when the
     * value is unchanged. Requires is_key(key) and, for a String, is_string(id).
     */
    void set(KeyId key, const Value& value);

    /**
     * Writes `entries` in order into this state, which must have no key present and no trial
     * open: Ok (Version then equals the entry count), or Argument with the message
     * `Duplicate world state key '<key>'` when a key repeats (nothing is written), or when a key or
     * a String id is invalid.
     */
    Status set_entries(std::span<const Entry> entries);

    /** The id of `text`: the domain's literal when it has one, otherwise from the overflow pool. */
    Status intern_string(std::string_view text, StringId& out);

    /** The id of `text`, or -1 when neither the domain nor this state interned it. */
    StringId find_string(std::string_view text) const;

    /** True when `id` names a domain literal or a text of this state's overflow pool. */
    bool is_string(StringId id) const;

    /** The text of a valid string id. Valid until the next intern_string or assign. */
    std::string_view string_text(StringId id) const;

    /** Writes the String `text` at `key` (interning it as intern_string does). */
    Status set_string(KeyId key, std::string_view text);

    /** Counter incremented by every set and by every rollback that undid at least one write. */
    int64_t version() const { return version_; }

    /** Opens a nested trial and returns its id. */
    TrialId begin_trial();

    /**
     * Marks an open trial committed: its writes stay when it closes (an enclosing trial may still
     * undo them). Any open trial may be committed, more than once. InvalidOperation
     * (`The trial is not open`) when the trial is closed or the id is 0.
     */
    Status commit_trial(TrialId trial);

    /**
     * Closes a trial: a no-op (Ok) when it is already closed or the id is 0; InvalidOperation
     * (`Trials must be disposed in reverse order of creation`, nothing changes) when a trial opened
     * after it is still open; otherwise it pops the trial and, unless committed, undoes its writes
     * newest first (restoring previous values, removing keys it created). The log is cleared,
     * keeping its capacity, when no trial remains.
     */
    Status close_trial(TrialId trial);

    /** True when `trial` is open. */
    bool is_trial_open(TrialId trial) const;

    /** Number of open trials. */
    int32_t trial_depth() const { return static_cast<int32_t>(frames_.size()); }

    /**
     * Becomes a copy of `other` (same symbols): its values and overflow strings, no open trial,
     * an empty log and version 0. Reuses this state's capacity, so copying states of a stable
     * size does not allocate after warm-up.
     */
    void assign(const WorldState& other);

    /** Replaces `out` with the present entries ordered by key name (C# ordinal order). */
    void entries(std::vector<Entry>& out) const;

    /** Same keys with strictly equal values (Strings compared by text). */
    bool content_equals(const WorldState& other) const;

    /** Appends the text of a value as C# WorldValue.ToString does (a String's raw text). */
    void append_value_text(std::string& out, const Value& value) const;

    /** "WorldState(a: 1, b: true)" with keys in ordinal order; "WorldState()" when empty. */
    std::string to_string() const;

    /** Details of the last failure of a call on this state (trials, entries, values). */
    const ErrorInfo& last_error() const { return error_; }

    /** The last-failure record, for callers that report failures of value operations here. */
    ErrorInfo& error() { return error_; }

private:
    struct Slot {
        bool present = false;
        Value value;
    };

    struct UndoEntry {
        KeyId key;
        Slot previous;
    };

    struct Frame {
        TrialId id;
        std::size_t checkpoint;
        bool committed;
    };

    int32_t find_frame(TrialId trial) const;
    Status fail(Status code, std::string_view message);

    const Symbols* symbols_;
    std::vector<Slot> slots_;
    StringPool overflow_;
    std::vector<UndoEntry> log_;
    std::vector<Frame> frames_;
    int32_t count_ = 0;
    int64_t version_ = 0;
    TrialId next_trial_ = 1;
    ErrorInfo error_;
};

/**
 * RAII handle of one trial: the destructor closes it, rolling back unless committed. A trial
 * closed out of order by the destructor stays open (close() reports it). Move-only.
 */
class Trial {
public:
    /** A closed handle. */
    Trial() = default;

    /** Opens a trial on `state`. */
    explicit Trial(WorldState& state) : state_(&state), id_(state.begin_trial()) {}

    /** Takes the trial of `other`, which becomes closed. */
    Trial(Trial&& other) noexcept : state_(other.state_), id_(other.id_) {
        other.state_ = nullptr;
        other.id_ = 0;
    }

    Trial(const Trial&) = delete;
    Trial& operator=(const Trial&) = delete;
    Trial& operator=(Trial&&) = delete;

    ~Trial() { close(); }

    /** True while the trial is open. */
    bool is_open() const { return state_ != nullptr && state_->is_trial_open(id_); }

    /** Id of the trial; 0 for a closed handle that never had one. */
    TrialId id() const { return id_; }

    /** Keeps the trial's writes when it closes (WorldState::commit_trial). */
    Status commit() { return state_ != nullptr ? state_->commit_trial(id_) : Status::InvalidOperation; }

    /** Closes the trial (WorldState::close_trial); Ok for a closed handle. */
    Status close() { return state_ != nullptr ? state_->close_trial(id_) : Status::Ok; }

private:
    WorldState* state_ = nullptr;
    TrialId id_ = 0;
};

}  // namespace htn
