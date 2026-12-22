#include "htn/world_state.hpp"

namespace htn {

WorldState::WorldState(std::size_t key_count) : slots_(key_count) {}

bool WorldState::has(KeyId key) const {
    return key >= 0 && static_cast<std::size_t>(key) < slots_.size() && slots_[static_cast<std::size_t>(key)].present;
}

const Value* WorldState::find(KeyId key) const {
    return has(key) ? &slots_[static_cast<std::size_t>(key)].value : nullptr;
}

void WorldState::set(KeyId key, const Value& value) {
    Slot& slot = slots_[static_cast<std::size_t>(key)];
    if (open_trials_ > 0) {
        log_.push_back(UndoEntry{key, slot});
    }
    slot.present = true;
    slot.value = value;
    ++version_;
}

void WorldState::assign(const WorldState& other) {
    slots_.assign(other.slots_.begin(), other.slots_.end());
    log_.clear();
    open_trials_ = 0;
    ++version_;
}

std::size_t WorldState::begin_trial() {
    ++open_trials_;
    return log_.size();
}

void WorldState::commit_trial(std::size_t checkpoint) {
    --open_trials_;
    if (open_trials_ == 0) {
        log_.resize(checkpoint);
    }
}

void WorldState::rollback_trial(std::size_t checkpoint) {
    const bool changed = log_.size() > checkpoint;
    while (log_.size() > checkpoint) {
        const UndoEntry& entry = log_.back();
        slots_[static_cast<std::size_t>(entry.key)] = entry.previous;
        log_.pop_back();
    }
    --open_trials_;
    if (changed) {
        ++version_;
    }
}

}  // namespace htn
