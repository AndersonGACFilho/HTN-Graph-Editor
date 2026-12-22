#include "htn/world_state.hpp"

#include <algorithm>
#include <vector>

#include "htn/text.hpp"

namespace htn {

WorldState::WorldState(const Symbols& symbols)
    : symbols_(&symbols), slots_(static_cast<std::size_t>(symbols.keys.size())), overflow_(symbols.strings.end_id()) {}

bool WorldState::has(KeyId key) const { return is_key(key) && slots_[static_cast<std::size_t>(key)].present; }

const Value* WorldState::find(KeyId key) const {
    return has(key) ? &slots_[static_cast<std::size_t>(key)].value : nullptr;
}

bool WorldState::try_get(KeyId key, Value& out) const {
    const Value* value = find(key);
    if (value == nullptr) {
        return false;
    }
    out = *value;
    return true;
}

void WorldState::set(KeyId key, const Value& value) {
    Slot& slot = slots_[static_cast<std::size_t>(key)];
    if (!frames_.empty()) {
        log_.push_back(UndoEntry{key, slot});
    }
    count_ += slot.present ? 0 : 1;
    slot.present = true;
    slot.value = value;
    ++version_;
}

Status WorldState::set_entries(std::span<const Entry> entries) {
    std::vector<bool> seen(slots_.size(), false);
    for (const Entry& entry : entries) {
        if (!is_key(entry.key) || (entry.value.kind() == ValueKind::String && !is_string(entry.value.as_string()))) {
            return fail(Status::Argument, {});
        }
        const auto index = static_cast<std::size_t>(entry.key);
        if (seen[index] || slots_[index].present) {
            fail(Status::Argument, {});
            error_.key = entry.key;
            error_.message.append("Duplicate world state key '").append(symbols_->keys.text(entry.key)).append("'");
            return Status::Argument;
        }
        seen[index] = true;
    }
    for (const Entry& entry : entries) {
        set(entry.key, entry.value);
    }
    return Status::Ok;
}

Status WorldState::intern_string(std::string_view text, StringId& out) {
    const StringId literal = symbols_->strings.find(text);
    if (literal >= 0) {
        out = literal;
        return Status::Ok;
    }
    const Status status = overflow_.intern(text, out);
    return status == Status::Ok ? status : fail(status, {});
}

StringId WorldState::find_string(std::string_view text) const {
    const StringId literal = symbols_->strings.find(text);
    return literal >= 0 ? literal : overflow_.find(text);
}

bool WorldState::is_string(StringId id) const { return symbols_->strings.contains(id) || overflow_.contains(id); }

std::string_view WorldState::string_text(StringId id) const {
    return symbols_->strings.contains(id) ? symbols_->strings.text(id) : overflow_.text(id);
}

Status WorldState::set_string(KeyId key, std::string_view text) {
    StringId id = -1;
    const Status status = intern_string(text, id);
    if (status == Status::Ok) {
        set(key, Value::from_string(id));
    }
    return status;
}

TrialId WorldState::begin_trial() {
    const TrialId id = next_trial_++;
    frames_.push_back(Frame{id, log_.size(), false});
    return id;
}

Status WorldState::commit_trial(TrialId trial) {
    const int32_t index = find_frame(trial);
    if (index < 0) {
        return fail(Status::InvalidOperation, "The trial is not open");
    }
    frames_[static_cast<std::size_t>(index)].committed = true;
    return Status::Ok;
}

Status WorldState::close_trial(TrialId trial) {
    const int32_t index = find_frame(trial);
    if (index < 0) {
        return Status::Ok;
    }
    if (static_cast<std::size_t>(index) != frames_.size() - 1) {
        return fail(Status::InvalidOperation, "Trials must be disposed in reverse order of creation");
    }
    const Frame frame = frames_.back();
    frames_.pop_back();
    if (!frame.committed && log_.size() > frame.checkpoint) {
        while (log_.size() > frame.checkpoint) {
            const UndoEntry& entry = log_.back();
            Slot& slot = slots_[static_cast<std::size_t>(entry.key)];
            count_ += (entry.previous.present ? 1 : 0) - (slot.present ? 1 : 0);
            slot = entry.previous;
            log_.pop_back();
        }
        ++version_;
    }
    if (frames_.empty()) {
        log_.clear();
    }
    return Status::Ok;
}

bool WorldState::is_trial_open(TrialId trial) const { return find_frame(trial) >= 0; }

void WorldState::assign(const WorldState& other) {
    symbols_ = other.symbols_;
    slots_.assign(other.slots_.begin(), other.slots_.end());
    overflow_.assign(other.overflow_);
    log_.clear();
    frames_.clear();
    count_ = other.count_;
    version_ = 0;
}

void WorldState::entries(std::vector<Entry>& out) const {
    out.clear();
    for (std::size_t key = 0; key < slots_.size(); ++key) {
        if (slots_[key].present) {
            out.push_back(Entry{static_cast<KeyId>(key), slots_[key].value});
        }
    }
    // Key names are unique, so the order is total.
    std::stable_sort(out.begin(), out.end(), [this](const Entry& left, const Entry& right) {
        return ordinal_less(symbols_->keys.text(left.key), symbols_->keys.text(right.key));
    });
}

bool WorldState::content_equals(const WorldState& other) const {
    if (other.count_ != count_ || other.slots_.size() != slots_.size()) {
        return false;
    }
    for (std::size_t key = 0; key < slots_.size(); ++key) {
        const Slot& mine = slots_[key];
        const Slot& theirs = other.slots_[key];
        if (mine.present != theirs.present) {
            return false;
        }
        if (!mine.present) {
            continue;
        }
        if (mine.value.kind() == ValueKind::String && theirs.value.kind() == ValueKind::String) {
            if (string_text(mine.value.as_string()) != other.string_text(theirs.value.as_string())) {
                return false;
            }
        } else if (!mine.value.strict_equals(theirs.value)) {
            return false;
        }
    }
    return true;
}

void WorldState::append_value_text(std::string& out, const Value& value) const {
    switch (value.kind()) {
        case ValueKind::Bool: out.append(value.as_bool() ? "true" : "false"); break;
        case ValueKind::Int: append_int(out, value.as_int()); break;
        case ValueKind::Float: append_float(out, value.as_float()); break;
        default: out.append(string_text(value.as_string())); break;
    }
}

std::string WorldState::to_string() const {
    std::vector<Entry> sorted;
    entries(sorted);
    std::string text = "WorldState(";
    for (std::size_t i = 0; i < sorted.size(); ++i) {
        if (i > 0) {
            text.append(", ");
        }
        text.append(symbols_->keys.text(sorted[i].key)).append(": ");
        append_value_text(text, sorted[i].value);
    }
    text.append(")");
    return text;
}

int32_t WorldState::find_frame(TrialId trial) const {
    for (std::size_t i = frames_.size(); i > 0; --i) {
        if (frames_[i - 1].id == trial) {
            return static_cast<int32_t>(i - 1);
        }
    }
    return -1;
}

Status WorldState::fail(Status code, std::string_view message) {
    error_ = ErrorInfo{};
    error_.code = code;
    error_.message.assign(message);
    return code;
}

}  // namespace htn
