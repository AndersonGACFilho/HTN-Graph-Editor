// Helpers shared by the strategy tests: the small domains of the C# TestDomains (one compound "pick"
// with methods pick.m0 ... pick.m(n-1), each calling one primitive), a state of them, ordering
// calls that return method IDs, and a scripted generator.
#pragma once

#include <cstdint>
#include <initializer_list>
#include <memory>
#include <string>
#include <string_view>
#include <utility>
#include <vector>

#include "domain_support.hpp"
#include "htn/builder.hpp"
#include "htn/domain.hpp"
#include "htn/strategies.hpp"
#include "htn/world_state.hpp"

namespace htn_test {

/** A built domain with one compound and a state of it; `keys` are interned so the state can hold them. */
struct StrategyDomain {
    std::unique_ptr<htn::Domain> domain;
    std::unique_ptr<htn::WorldState> state;
    int32_t compound = -1;

    /** One compound "pick" with methods pick.m0 ... pick.m(count-1), each calling primitive step<i>. */
    static StrategyDomain pick(int32_t count, std::initializer_list<std::string_view> keys = {}) {
        htn::DomainBuilder builder("Test", "test");
        for (const std::string_view key : keys) {
            builder.key(key);
        }
        auto pick = builder.compound("Pick", "pick");
        for (int32_t i = 0; i < count; ++i) {
            const std::string index = std::to_string(i);
            pick.method("M" + index, "pick.m" + index).action("Step " + index, "step" + index);
        }
        return StrategyDomain(build(builder), "pick");
    }

    /** One compound `compound` whose methods `<compound>.<name>` have no subtasks (C# case nine). */
    static StrategyDomain named(std::string_view compound, std::initializer_list<std::string_view> names,
                                std::initializer_list<std::string_view> keys = {}) {
        htn::DomainBuilder builder("Test", "test");
        for (const std::string_view key : keys) {
            builder.key(key);
        }
        auto declared = builder.compound(compound, compound);
        for (const std::string_view name : names) {
            declared.method(name, std::string(compound) + "." + std::string(name));
        }
        return StrategyDomain(build(builder), compound);
    }

    /** The compound's methods in port order. */
    std::vector<int32_t> methods() const { return domain->compound(compound).methods; }

    /** Writes a value at a key interned when building. */
    void set(std::string_view key, const htn::Value& value) { state->set(domain->symbols().keys.find(key), value); }

private:
    StrategyDomain(std::unique_ptr<htn::Domain> built, std::string_view compound_id)
        : domain(std::move(built)),
          state(std::make_unique<htn::WorldState>(domain->symbols())),
          compound(domain->find_compound(compound_id)) {}
};

/** Outcome of one ordering call. */
struct Ordered {
    htn::Status status = htn::Status::Ok;
    std::vector<std::string> ids;
    htn::ErrorInfo error;
};

/** Orders `methods` (all the compound's methods by default) and returns the IDs in order. */
inline Ordered order(htn::MethodSelectionStrategy& strategy, StrategyDomain& d, std::vector<int32_t> methods,
                     int32_t depth = 0, void* context = nullptr) {
    Ordered result;
    std::vector<int32_t> out(methods.size(), -1);
    result.status = strategy.order_methods(*d.domain, d.compound, methods, depth, *d.state, context, out, result.error);
    if (result.status == htn::Status::Ok) {
        for (const int32_t method : out) {
            result.ids.push_back(d.domain->method(method).id);
        }
    }
    return result;
}

inline Ordered order(htn::MethodSelectionStrategy& strategy, StrategyDomain& d) {
    return order(strategy, d, d.methods());
}

/** The IDs `prefix` + each suffix ("pick.m" with {1, 2, 0} gives pick.m1, pick.m2, pick.m0). */
inline std::vector<std::string> ids(std::string_view prefix, std::initializer_list<int32_t> suffixes) {
    std::vector<std::string> out;
    for (const int32_t suffix : suffixes) {
        out.push_back(std::string(prefix) + std::to_string(suffix));
    }
    return out;
}

/** A generator whose next_double returns a scripted sequence, cycling, and counts its calls (C# ScriptedRandom). */
class ScriptedRandom final : public htn::SystemRandom {
public:
    explicit ScriptedRandom(std::vector<double> values) : htn::SystemRandom(0), values_(std::move(values)) {}

    double next_double() override {
        const double value = values_[static_cast<std::size_t>(calls_) % values_.size()];
        ++calls_;
        return value;
    }

    int32_t calls() const { return calls_; }

private:
    std::vector<double> values_;
    int32_t calls_ = 0;
};

/** Score logic that returns a fixed value, counting its calls and recording `tag` in `seen`. */
class RecordingScore final : public htn::ScoreLogic {
public:
    RecordingScore(double value, int* calls = nullptr, std::vector<std::string>* seen = nullptr,
                   std::string tag = std::string(), int32_t code = 0)
        : value_(value), calls_(calls), seen_(seen), tag_(std::move(tag)), code_(code) {}

    int32_t score(const htn::WorldState&, void*, double& out) const override {
        if (calls_ != nullptr) {
            ++*calls_;
        }
        if (seen_ != nullptr) {
            seen_->push_back(tag_);
        }
        out = value_;
        return code_;
    }

private:
    double value_;
    int* calls_;
    std::vector<std::string>* seen_;
    std::string tag_;
    int32_t code_;
};

/** A declared heuristic with constant scores (C# Scores(...)). */
inline std::unique_ptr<htn::DeclaredHeuristicStrategy> constant_scores(
    std::initializer_list<std::pair<std::string_view, double>> scores) {
    auto strategy = std::make_unique<htn::DeclaredHeuristicStrategy>();
    htn::ErrorInfo error;
    for (const auto& [id, value] : scores) {
        strategy->add(id, htn::MethodScore::constant(value), error);
    }
    return strategy;
}

/** A key score that must be valid. */
inline htn::MethodScore key_score(std::string_view key) {
    htn::MethodScore score;
    htn::ErrorInfo error;
    htn::MethodScore::from_key(key, score, error);
    return score;
}

/** Evaluates a score on `state`: "<value>" or "error <status>: <message>". */
struct Scored {
    htn::Status status = htn::Status::Ok;
    double value = 0.0;
    htn::ErrorInfo error;
};

inline Scored evaluate(const htn::MethodScore& score, const htn::WorldState& state) {
    Scored result;
    result.status = score.evaluate(state, nullptr, result.value, result.error);
    return result;
}

}  // namespace htn_test
