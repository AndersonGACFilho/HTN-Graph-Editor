#include "htn/strategies.hpp"

#include <algorithm>
#include <cmath>
#include <limits>
#include <utility>

#include "htn/text.hpp"

namespace htn {

namespace {

constexpr int32_t kIntMax = std::numeric_limits<int32_t>::max();

// Two's complement arithmetic of C#'s unchecked int, which System.Random relies on.
int32_t wrapping_sub(int32_t left, int32_t right) {
    return static_cast<int32_t>(static_cast<uint32_t>(left) - static_cast<uint32_t>(right));
}

int32_t wrapping_add(int32_t left, int32_t right) {
    return static_cast<int32_t>(static_cast<uint32_t>(left) + static_cast<uint32_t>(right));
}

// Clears a strategy's in-call flag however the call ends (an allocation failure included).
class CallFlag {
public:
    explicit CallFlag(bool& flag) : flag_(flag) { flag_ = true; }
    CallFlag(const CallFlag&) = delete;
    CallFlag& operator=(const CallFlag&) = delete;
    ~CallFlag() { flag_ = false; }

private:
    bool& flag_;
};

Status reentrant(std::string_view strategy, ErrorInfo& error) {
    error = ErrorInfo{};
    error.code = Status::Reentrant;
    error.message.append("Strategy '").append(strategy).append("' is not reentrant.");
    return Status::Reentrant;
}

// Sets `positions` to 0..n-1 sorted by `keys` ascending; equal keys keep their input order (a stable
// bottom-up merge sort, as C#'s OrderBy is stable). `scratch` is reused, so sorting does not allocate
// after warm-up.
void sort_positions(std::size_t count, const std::vector<double>& keys, std::vector<int32_t>& positions,
                    std::vector<int32_t>& scratch) {
    positions.resize(count);
    scratch.resize(count);
    for (std::size_t i = 0; i < count; ++i) {
        positions[i] = static_cast<int32_t>(i);
    }
    int32_t* from = positions.data();
    int32_t* to = scratch.data();
    for (std::size_t width = 1; width < count; width *= 2) {
        for (std::size_t low = 0; low < count; low += 2 * width) {
            const std::size_t middle = std::min(low + width, count);
            const std::size_t high = std::min(low + 2 * width, count);
            std::size_t left = low;
            std::size_t right = middle;
            std::size_t next = low;
            while (left < middle && right < high) {
                // The right run wins only when strictly lower, which keeps ties in input order.
                const bool take_right =
                    keys[static_cast<std::size_t>(from[right])] < keys[static_cast<std::size_t>(from[left])];
                to[next++] = take_right ? from[right++] : from[left++];
            }
            while (left < middle) {
                to[next++] = from[left++];
            }
            while (right < high) {
                to[next++] = from[right++];
            }
        }
        std::swap(from, to);
    }
    if (from != positions.data()) {
        std::copy(from, from + count, positions.data());
    }
}

void append_method_list(std::string& out, const Domain& domain, std::span<const int32_t> methods) {
    for (std::size_t i = 0; i < methods.size(); ++i) {
        if (i > 0) {
            out.append(", ");
        }
        out.append(domain.is_method(methods[i]) ? std::string_view(domain.method(methods[i]).id)
                                                : std::string_view("null"));
    }
}

}  // namespace

// System.Random(int Seed), with the 56-slot table of Knuth's subtractive generator.
SystemRandom::SystemRandom(int32_t seed) {
    constexpr int32_t kMagic = 161803398;
    const int32_t subtraction = seed == std::numeric_limits<int32_t>::min() ? kIntMax : (seed < 0 ? -seed : seed);
    int32_t mj = wrapping_sub(kMagic, subtraction);
    seeds_[55] = mj;
    int32_t mk = 1;
    int32_t ii = 0;
    for (int32_t i = 1; i < 55; ++i) {
        ii += 21;
        if (ii >= 55) {
            ii -= 55;
        }
        seeds_[ii] = mk;
        mk = wrapping_sub(mj, mk);
        if (mk < 0) {
            mk = wrapping_add(mk, kIntMax);
        }
        mj = seeds_[ii];
    }
    for (int32_t k = 1; k < 5; ++k) {
        for (int32_t i = 1; i < kSlots; ++i) {
            int32_t n = i + 30;
            if (n >= 55) {
                n -= 55;
            }
            seeds_[i] = wrapping_sub(seeds_[i], seeds_[1 + n]);
            if (seeds_[i] < 0) {
                seeds_[i] = wrapping_add(seeds_[i], kIntMax);
            }
        }
    }
}

SystemRandom::~SystemRandom() = default;

int32_t SystemRandom::next_sample() {
    int32_t next = next_ + 1;
    if (next >= kSlots) {
        next = 1;
    }
    int32_t next_plus = next_plus_ + 1;
    if (next_plus >= kSlots) {
        next_plus = 1;
    }
    int32_t result = wrapping_sub(seeds_[next], seeds_[next_plus]);
    if (result == kIntMax) {
        --result;
    }
    if (result < 0) {
        result = wrapping_add(result, kIntMax);
    }
    seeds_[next] = result;
    next_ = next;
    next_plus_ = next_plus;
    return result;
}

double SystemRandom::next_double() {
    // InternalSample() * (1.0 / int.MaxValue), multiplied as C# does (not divided).
    return static_cast<double>(next_sample()) * (1.0 / static_cast<double>(kIntMax));
}

MethodSelectionStrategy::~MethodSelectionStrategy() = default;

Status MethodSelectionStrategy::order_methods(const Domain& domain, int32_t compound, std::span<const int32_t> feasible,
                                              int32_t depth, const WorldState& state, void* context,
                                              std::span<int32_t> out, ErrorInfo& error) {
    bool valid = compound >= 0 && static_cast<std::size_t>(compound) < domain.compounds().size()
                 && &state.symbols() == &domain.symbols() && out.size() == feasible.size();
    for (std::size_t i = 0; valid && i < feasible.size(); ++i) {
        valid = domain.is_method(feasible[i]);
    }
    if (!valid) {
        error = ErrorInfo{};
        error.code = Status::Argument;
        return Status::Argument;
    }
    return order(domain, compound, feasible, depth, state, context, out, error);
}

Status DepthFirstStrategy::order(const Domain&, int32_t, std::span<const int32_t> feasible, int32_t, const WorldState&,
                                 void*, std::span<int32_t> out, ErrorInfo&) {
    std::copy(feasible.begin(), feasible.end(), out.begin());
    return Status::Ok;
}

RandomStrategy::RandomStrategy(int32_t seed) : own_(seed), random_(&own_) {}

RandomStrategy::RandomStrategy(SystemRandom& random) : own_(0), random_(&random) {}

Status RandomStrategy::order(const Domain&, int32_t, std::span<const int32_t> feasible, int32_t, const WorldState&,
                             void*, std::span<int32_t> out, ErrorInfo& error) {
    if (ordering_) {
        return reentrant(name(), error);
    }
    const CallFlag flag(ordering_);
    const std::size_t count = feasible.size();
    draws_.resize(count);
    for (std::size_t i = 0; i < count; ++i) {
        draws_[i] = random_->next_double();
    }
    sort_positions(count, draws_, positions_, scratch_);
    for (std::size_t k = 0; k < count; ++k) {
        out[k] = feasible[static_cast<std::size_t>(positions_[k])];
    }
    return Status::Ok;
}

MethodScore MethodScore::constant(double value) {
    MethodScore score;
    score.kind_ = ScoreKind::Constant;
    score.value_ = value;
    return score;
}

Status MethodScore::from_key(std::string_view key, MethodScore& out, ErrorInfo& error) {
    if (trim_whitespace(key).empty()) {
        error = ErrorInfo{};
        error.code = Status::Argument;
        error.argument = ArgumentKind::ScoreKey;
        error.message = "The score key must not be blank";
        return Status::Argument;
    }
    MethodScore score;
    score.kind_ = ScoreKind::Key;
    score.key_ = std::string(key);
    out = std::move(score);
    return Status::Ok;
}

MethodScore MethodScore::from_logic(std::shared_ptr<const ScoreLogic> logic) {
    MethodScore score;
    score.kind_ = ScoreKind::Logic;
    score.logic_ = std::move(logic);
    return score;
}

Status MethodScore::evaluate(const WorldState& state, void* context, double& out, ErrorInfo& error) const {
    switch (kind_) {
        case ScoreKind::Constant: out = value_; return Status::Ok;
        case ScoreKind::Key: {
            const KeyId key = state.symbols().keys.find(key_);
            const Value* value = key >= 0 ? state.find(key) : nullptr;
            if (value == nullptr) {
                // C# KeyNotFoundException.
                error = ErrorInfo{};
                error.code = Status::MissingKey;
                error.key = key;
                error.message.append("Score key '").append(key_).append("' is missing from the world state.");
                return Status::MissingKey;
            }
            if (!value->is_number()) {
                // C# WorldValueException.
                error = ErrorInfo{};
                error.code = Status::Type;
                error.key = key;
                error.left_kind = static_cast<int32_t>(value->kind());
                error.message.append("Score key '")
                    .append(key_)
                    .append("' holds ")
                    .append(kind_name(value->kind()))
                    .append("; expected Int or Float.");
                return Status::Type;
            }
            out = value->to_double();
            return Status::Ok;
        }
        case ScoreKind::Logic: {
            double value = 0.0;
            const int32_t code = logic_->score(state, context, value);
            if (code < 0) {
                error = ErrorInfo{};
                error.code = Status::Callback;
                error.a = code;
                return Status::Callback;
            }
            out = value;
            return Status::Ok;
        }
    }
    error = ErrorInfo{};
    error.code = Status::Argument;
    return Status::Argument;
}

Status DeclaredHeuristicStrategy::add(std::string_view method_id, MethodScore score, ErrorInfo& error) {
    const bool unbound = score.kind() == ScoreKind::Logic && score.logic() == nullptr;
    if (unbound || scores_.find(std::string(method_id)) != scores_.end()) {
        error = ErrorInfo{};
        error.code = Status::Argument;
        error.argument = ArgumentKind::Scores;
        if (unbound) {
            error.message.append("Score of method '").append(method_id).append("' is null.");
        } else {
            error.message.append("Method '").append(method_id).append("' already has a score");
        }
        return Status::Argument;
    }
    ids_.emplace_back(method_id);
    scores_.emplace(std::string(method_id), std::move(score));
    return Status::Ok;
}

void DeclaredHeuristicStrategy::find_unknown_method_ids(const Domain& domain, std::vector<std::string>& out) const {
    out.clear();
    for (const std::string& id : ids_) {
        if (domain.find_method(id) < 0) {
            out.push_back(id);
        }
    }
    std::sort(out.begin(), out.end(),
              [](const std::string& left, const std::string& right) { return ordinal_less(left, right); });
}

Status DeclaredHeuristicStrategy::order(const Domain& domain, int32_t, std::span<const int32_t> feasible, int32_t,
                                        const WorldState& state, void* context, std::span<int32_t> out,
                                        ErrorInfo& error) {
    if (ordering_) {
        return reentrant(name(), error);
    }
    const CallFlag flag(ordering_);
    const std::size_t count = feasible.size();
    sorted_scores_.clear();
    scores_by_position_.resize(count);
    for (std::size_t i = 0; i < count; ++i) {
        const int32_t method = feasible[i];
        const std::string& id = domain.method(method).id;
        double score = kUnscoredValue;
        const auto declared = scores_.find(id);
        if (declared != scores_.end()) {
            const Status status = declared->second.evaluate(state, context, score, error);
            if (status != Status::Ok) {
                error.element = method;
                error.element_kind = ElementKind::Method;
                return status;
            }
        }
        if (std::isnan(score)) {
            // C# InvalidOperationException.
            error = ErrorInfo{};
            error.code = Status::InvalidOperation;
            error.element = method;
            error.element_kind = ElementKind::Method;
            error.message.append("Score of method '").append(id).append("' is NaN.");
            return Status::InvalidOperation;
        }
        scores_by_position_[i] = score;
    }
    sort_positions(count, scores_by_position_, positions_, scratch_);
    sorted_scores_.resize(count);
    for (std::size_t k = 0; k < count; ++k) {
        const auto position = static_cast<std::size_t>(positions_[k]);
        out[k] = feasible[position];
        sorted_scores_[k] = scores_by_position_[position];
    }
    return Status::Ok;
}

CallbackStrategy::CallbackStrategy(std::string_view name) : name_(name) {}

Status CallbackStrategy::order(const Domain& domain, int32_t compound, std::span<const int32_t> feasible, int32_t depth,
                               const WorldState& state, void* context, std::span<int32_t> out, ErrorInfo& error) {
    if (ordering_) {
        return reentrant(name_, error);
    }
    const CallFlag flag(ordering_);
    // Entries the strategy leaves unwritten read as `null` in the method-ordering message.
    std::fill(out.begin(), out.end(), -1);
    const int32_t length = order_external(domain, compound, feasible, depth, state, context, out);
    if (length < 0) {
        error = ErrorInfo{};
        error.code = Status::Callback;
        error.element = compound;
        error.element_kind = ElementKind::Compound;
        error.a = length;
        return Status::Callback;
    }
    const std::span<const int32_t> written = out.first(std::min(static_cast<std::size_t>(length), out.size()));
    if (static_cast<std::size_t>(length) != feasible.size() || !is_permutation_of(feasible, written, used_)) {
        method_ordering_error(name_, domain, compound, feasible, written, error,
                              static_cast<std::size_t>(length) > out.size());
        return Status::MethodOrdering;
    }
    return Status::Ok;
}

bool is_permutation_of(std::span<const int32_t> feasible, std::span<const int32_t> ordered,
                       std::vector<uint8_t>& used) {
    if (ordered.size() != feasible.size()) {
        return false;
    }
    used.assign(feasible.size(), 0);
    for (const int32_t method : ordered) {
        bool found = false;
        for (std::size_t j = 0; j < feasible.size() && !found; ++j) {
            if (used[j] == 0 && feasible[j] == method) {
                used[j] = 1;
                found = true;
            }
        }
        if (!found) {
            return false;
        }
    }
    return true;
}

void method_ordering_error(std::string_view strategy, const Domain& domain, int32_t compound,
                           std::span<const int32_t> feasible, std::span<const int32_t> ordered, ErrorInfo& error,
                           bool truncated) {
    error = ErrorInfo{};
    error.code = Status::MethodOrdering;
    error.element = compound;
    error.element_kind = ElementKind::Compound;
    error.message.append("Strategy ")
        .append(strategy)
        .append(" returned an invalid order for task '")
        .append(domain.compound(compound).id)
        .append("': expected a permutation of [");
    append_method_list(error.message, domain, feasible);
    error.message.append("], got [");
    append_method_list(error.message, domain, ordered);
    if (truncated) {
        error.message.append(ordered.empty() ? "..." : ", ...");
    }
    error.message.append("].");
}

}  // namespace htn
