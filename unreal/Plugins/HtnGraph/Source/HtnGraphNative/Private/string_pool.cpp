#include "htn/string_pool.hpp"

#include <cstddef>
#include <limits>

namespace htn {
namespace {

// 64-bit FNV-1a.
constexpr uint64_t kFnvOffset = 14695981039346656037ULL;
constexpr uint64_t kFnvPrime = 1099511628211ULL;
constexpr std::size_t kMinSlots = 16;
constexpr int32_t kEmpty = -1;

uint64_t hash_text(std::string_view text) {
    uint64_t hash = kFnvOffset;
    for (const char c : text) {
        hash ^= static_cast<unsigned char>(c);
        hash *= kFnvPrime;
    }
    return hash;
}

}  // namespace

int32_t StringPool::find(std::string_view text) const {
    if (index_.empty()) {
        return -1;
    }
    const uint64_t hash = hash_text(text);
    const std::size_t mask = index_.size() - 1;
    for (std::size_t slot = static_cast<std::size_t>(hash) & mask;; slot = (slot + 1) & mask) {
        const int32_t local = index_[slot];
        if (local == kEmpty) {
            return -1;
        }
        const Entry& entry = entries_[static_cast<std::size_t>(local)];
        if (entry.hash == hash && std::string_view(bytes_.data() + entry.offset, entry.length) == text) {
            return first_id_ + local;
        }
    }
}

Status StringPool::intern(std::string_view text, int32_t& out) {
    const int32_t found = find(text);
    if (found >= 0) {
        out = found;
        return Status::Ok;
    }
    constexpr std::size_t kMaxBytes = std::numeric_limits<uint32_t>::max();
    if (end_id() == std::numeric_limits<int32_t>::max() || text.size() > kMaxBytes - bytes_.size()) {
        return Status::Capacity;
    }
    if ((entries_.size() + 1) * 2 > index_.size()) {
        rebuild_index(index_.empty() ? kMinSlots : index_.size() * 2);
    }
    const auto local = static_cast<int32_t>(entries_.size());
    const uint64_t hash = hash_text(text);
    entries_.push_back(Entry{static_cast<uint32_t>(bytes_.size()), static_cast<uint32_t>(text.size()), hash});
    bytes_.insert(bytes_.end(), text.begin(), text.end());
    const std::size_t mask = index_.size() - 1;
    std::size_t slot = static_cast<std::size_t>(hash) & mask;
    while (index_[slot] != kEmpty) {
        slot = (slot + 1) & mask;
    }
    index_[slot] = local;
    out = first_id_ + local;
    return Status::Ok;
}

std::string_view StringPool::text(int32_t id) const {
    const Entry& entry = entries_[static_cast<std::size_t>(id - first_id_)];
    return std::string_view(bytes_.data() + entry.offset, entry.length);
}

void StringPool::assign(const StringPool& other) {
    first_id_ = other.first_id_;
    bytes_.assign(other.bytes_.begin(), other.bytes_.end());
    entries_.assign(other.entries_.begin(), other.entries_.end());
    index_.assign(other.index_.begin(), other.index_.end());
}

void StringPool::reset(int32_t first_id) {
    first_id_ = first_id;
    bytes_.clear();
    entries_.clear();
    index_.clear();
}

void StringPool::rebuild_index(std::size_t slot_count) {
    index_.assign(slot_count, kEmpty);
    const std::size_t mask = slot_count - 1;
    for (std::size_t local = 0; local < entries_.size(); ++local) {
        std::size_t slot = static_cast<std::size_t>(entries_[local].hash) & mask;
        while (index_[slot] != kEmpty) {
            slot = (slot + 1) & mask;
        }
        index_[slot] = static_cast<int32_t>(local);
    }
}

}  // namespace htn
