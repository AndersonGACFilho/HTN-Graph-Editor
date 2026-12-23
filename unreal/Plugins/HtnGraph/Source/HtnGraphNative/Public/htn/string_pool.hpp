// Interned UTF-8 text: the domain's keys and string literals, and each world state's overflow
// strings. Flat storage, so a copy into a pool of the same peak size reuses its capacity.
#pragma once

#include <cstdint>
#include <string_view>
#include <vector>

#include "htn/api.hpp"
#include "htn/status.hpp"

namespace htn {

/**
 * Append-only set of texts with dense ids `first_id() .. end_id() - 1`. Equal text (byte for byte)
 * always gets the same id. Views returned by text() stay valid until the next intern() or assign().
 * Single owner; read-only use is thread-safe.
 */
class HTN_CORE_API StringPool {
public:
    /** An empty pool whose first id is `first_id`. */
    explicit StringPool(int32_t first_id = 0) : first_id_(first_id) {}

    /** First id of the pool. */
    int32_t first_id() const { return first_id_; }

    /** Number of texts. */
    int32_t size() const { return static_cast<int32_t>(entries_.size()); }

    /** One past the last id. */
    int32_t end_id() const { return first_id_ + size(); }

    /** True when `id` names a text of this pool. */
    bool contains(int32_t id) const { return id >= first_id_ && id < end_id(); }

    /** The id of `text`, or -1 when it is not in the pool. */
    int32_t find(std::string_view text) const;

    /**
     * The id of `text`, adding it when absent (may allocate): Ok, or Capacity when the pool
     * would exceed 2^31 - 1 ids or 2^32 - 1 bytes.
     */
    Status intern(std::string_view text, int32_t& out);

    /** The text of an id this pool contains. */
    std::string_view text(int32_t id) const;

    /** Becomes a copy of `other` (first id included), reusing this pool's capacity. */
    void assign(const StringPool& other);

    /** Removes every text and sets the first id; keeps the capacity. */
    void reset(int32_t first_id);

private:
    struct Entry {
        uint32_t offset;
        uint32_t length;
        uint64_t hash;
    };

    void rebuild_index(std::size_t slot_count);

    int32_t first_id_;
    std::vector<char> bytes_;
    std::vector<Entry> entries_;
    /** Open addressing over entries_ (local index, -1 empty); size a power of two, at most half full. */
    std::vector<int32_t> index_;
};

/** The texts a domain interns: world state key names and string literals. */
struct Symbols {
    /** Key names; ids are KeyIds. */
    StringPool keys;
    /** String literals of conditions and effects; ids are StringIds below the overflow pools. */
    StringPool strings;
};

}  // namespace htn
