// Method selection strategies (C# IMethodSelectionStrategy, DepthFirstStrategy, RandomStrategy,
// DeclaredHeuristicStrategy, MethodScore and MethodScores, #15 and #17): the order in which the
// planner tries the feasible methods of a compound, the generator that makes random orders equal to
// the C# core's, and the strategies written in an engine's language, whose orders the core verifies.
#pragma once

#include <cstddef>
#include <cstdint>
#include <memory>
#include <span>
#include <string>
#include <string_view>
#include <unordered_map>
#include <vector>

#include "htn/api.hpp"
#include "htn/domain.hpp"
#include "htn/status.hpp"
#include "htn/world_state.hpp"

namespace htn {

/**
 * .NET's seeded System.Random (`new Random(seed)`, the subtractive generator of Knuth that .NET
 * Framework, Mono and .NET's seeded compatibility implementation share), reproduced exactly: for the
 * same seed, next_double() returns the same doubles as System.Random.NextDouble on every runtime, so
 * native random orders equal the C# core's. next_double() is virtual, as NextDouble is, so tests can
 * script the draws. Single owner.
 */
class HTN_CORE_API SystemRandom {
public:
    /** Seeds the generator as `new Random(seed)` does (a negative seed counts as its absolute value). */
    explicit SystemRandom(int32_t seed);

    virtual ~SystemRandom();

    SystemRandom(const SystemRandom&) = default;
    SystemRandom& operator=(const SystemRandom&) = default;

    /** The next value in [0, 1), as System.Random.NextDouble. */
    virtual double next_double();

protected:
    /** The next value in [0, int.MaxValue) (System.Random.InternalSample). */
    int32_t next_sample();

private:
    static constexpr int32_t kSlots = 56;

    int32_t seeds_[kSlots] = {};
    int32_t next_ = 0;
    int32_t next_plus_ = 21;
};

/**
 * Orders the feasible methods of a compound before the planner explores them (C#
 * IMethodSelectionStrategy). Every implementation writes a permutation of its input and never writes
 * the state; the planner (#65) checks the orders of strategies written in an engine's language.
 */
class HTN_CORE_API MethodSelectionStrategy {
public:
    virtual ~MethodSelectionStrategy();

    /** Name of the strategy in the method-ordering message (the C# type name of a built-in strategy). */
    virtual std::string_view name() const = 0;

    /**
     * Writes the methods of `feasible` (method indices of `domain` whose preconditions and invariants
     * hold, in port order) in the order the planner must try them to `out`, which has one entry per
     * feasible method. `compound` is the compound being decomposed, `depth` its depth (0 for a root),
     * `state` the simulated state (never written) and `context` the plan call's context, passed to every
     * callback. Argument when `compound` or an entry of `feasible` is not an index of `domain`, `state`
     * belongs to another domain or `out` has another size; otherwise the strategy's own outcome, details
     * in `error`.
     */
    Status order_methods(const Domain& domain, int32_t compound, std::span<const int32_t> feasible, int32_t depth,
                         const WorldState& state, void* context, std::span<int32_t> out, ErrorInfo& error);

private:
    virtual Status order(const Domain& domain, int32_t compound, std::span<const int32_t> feasible, int32_t depth,
                         const WorldState& state, void* context, std::span<int32_t> out, ErrorInfo& error) = 0;
};

/** Keeps port order; the default strategy. Stateless, so one instance may serve any number of planners and threads. */
class HTN_CORE_API DepthFirstStrategy final : public MethodSelectionStrategy {
public:
    std::string_view name() const override { return "DepthFirstStrategy"; }

private:
    Status order(const Domain& domain, int32_t compound, std::span<const int32_t> feasible, int32_t depth,
                 const WorldState& state, void* context, std::span<int32_t> out, ErrorInfo& error) override;
};

/**
 * Orders the methods by one uniform draw each, in input order, sorted ascending with ties kept in port
 * order (C# RandomStrategy); no draw for an empty input. The task, depth and state are ignored. Belongs
 * to one agent: another agent's draws would change its orders. Its buffers are reused, so ordering
 * does not allocate after warm-up.
 */
class HTN_CORE_API RandomStrategy final : public MethodSelectionStrategy {
public:
    /** Draws from a generator seeded with `seed`, owned by the strategy. */
    explicit RandomStrategy(int32_t seed);

    /** Draws from `random`, which must outlive the strategy and be drawn from nowhere else for reproducible orders. */
    explicit RandomStrategy(SystemRandom& random);

    RandomStrategy(const RandomStrategy&) = delete;
    RandomStrategy& operator=(const RandomStrategy&) = delete;

    std::string_view name() const override { return "RandomStrategy"; }

    /** The draws of the last call, one per method in input order; diagnostics only (the debugger's values). */
    std::span<const double> last_draws() const { return draws_; }

private:
    Status order(const Domain& domain, int32_t compound, std::span<const int32_t> feasible, int32_t depth,
                 const WorldState& state, void* context, std::span<int32_t> out, ErrorInfo& error) override;

    SystemRandom own_;
    SystemRandom* random_;
    std::vector<double> draws_;
    std::vector<int32_t> positions_;
    std::vector<int32_t> scratch_;
    bool ordering_ = false;
};

/** Free logic of a method score: writes the score to `out` and returns 0, or a negative value to abort the call. */
class ScoreLogic {
public:
    virtual ~ScoreLogic() = default;

    /** Scores a method against `state` (read only); `context` is the plan call's. */
    virtual int32_t score(const WorldState& state, void* context, double& out) const = 0;
};

/** How a method score is computed. Values equal the C ABI's HTN_SCORE_* codes. */
enum class ScoreKind : int32_t {
    Constant = 0,
    Key = 1,
    Logic = 2,
};

/** The score of one method in a simulated state; lower is tried first (C# MethodScore and MethodScores). */
class HTN_CORE_API MethodScore {
public:
    /** A constant score of 0. */
    MethodScore() = default;

    /** A score that ignores the state (C# MethodScores.Constant). */
    static MethodScore constant(double value);

    /**
     * A score reading a numeric key (C# MethodScores.FromKey): an Int as a double, a Float as is.
     * Argument (ArgumentKind::ScoreKey, `The score key must not be blank`) for a blank key.
     */
    static Status from_key(std::string_view key, MethodScore& out, ErrorInfo& error);

    /** A score computed by free logic; null logic is rejected by DeclaredHeuristicStrategy::add. */
    static MethodScore from_logic(std::shared_ptr<const ScoreLogic> logic);

    ScoreKind kind() const { return kind_; }

    /** The value of a constant score. */
    double value() const { return value_; }

    /** The key of a key score. */
    const std::string& key() const { return key_; }

    /** The free logic of a logic score. */
    const ScoreLogic* logic() const { return logic_.get(); }

    /**
     * Evaluates the score: Ok with `out`; for a key score MissingKey (`Score key '<key>' is missing
     * from the world state.`, `error.key` the key or -1 when the domain does not know it) or Type
     * (`Score key '<key>' holds <Kind>; expected Int or Float.`); Callback (the code in `error.a`) when
     * free logic returns a negative value.
     */
    Status evaluate(const WorldState& state, void* context, double& out, ErrorInfo& error) const;

private:
    ScoreKind kind_ = ScoreKind::Constant;
    double value_ = 0.0;
    std::string key_;
    std::shared_ptr<const ScoreLogic> logic_;
};

/**
 * Orders the methods by scores declared per method ID (C# DeclaredHeuristicStrategy): each score
 * evaluated once, in input order, an unscored method scoring 0, sorted ascending with ties kept in
 * port order; a NaN score is an error. The task and depth are ignored. Its buffers (and the last
 * scores) are reused, so ordering does not allocate after warm-up, and an instance orders for one call
 * at a time: agents may share it on one thread when its scores are pure.
 */
class HTN_CORE_API DeclaredHeuristicStrategy final : public MethodSelectionStrategy {
public:
    /** Score of a method without a declared score. */
    static constexpr double kUnscoredValue = 0.0;

    DeclaredHeuristicStrategy() = default;
    DeclaredHeuristicStrategy(const DeclaredHeuristicStrategy&) = delete;
    DeclaredHeuristicStrategy& operator=(const DeclaredHeuristicStrategy&) = delete;

    std::string_view name() const override { return "DeclaredHeuristicStrategy"; }

    /**
     * Declares the score of a method ID (copied, compared ordinally). Argument (ArgumentKind::Scores)
     * when the ID already has a score (`Method '<methodId>' already has a score`) or the score is
     * logic without logic (`Score of method '<methodId>' is null.`).
     */
    Status add(std::string_view method_id, MethodScore score, ErrorInfo& error);

    /** IDs with a declared score, in declaration order. */
    std::span<const std::string> scored_method_ids() const { return ids_; }

    /** Replaces `out` with the declared IDs that name no method of `domain`, in ordinal order (C#
     * StringComparer.Ordinal). */
    void find_unknown_method_ids(const Domain& domain, std::vector<std::string>& out) const;

    /** The scores of the last call, one per method in returned order; diagnostics only (the debugger's values). */
    std::span<const double> last_scores() const { return sorted_scores_; }

private:
    Status order(const Domain& domain, int32_t compound, std::span<const int32_t> feasible, int32_t depth,
                 const WorldState& state, void* context, std::span<int32_t> out, ErrorInfo& error) override;

    std::vector<std::string> ids_;
    std::unordered_map<std::string, MethodScore> scores_;
    std::vector<double> scores_by_position_;
    std::vector<double> sorted_scores_;
    std::vector<int32_t> positions_;
    std::vector<int32_t> scratch_;
    bool ordering_ = false;
};

/**
 * A strategy written in an engine's language (ADR 0002, decision 3): called once per expansion, it
 * writes its order, and the core verifies that the order is a permutation of the input
 * (MethodOrdering with the C# core's message otherwise). Subclasses implement order_external.
 */
class HTN_CORE_API CallbackStrategy : public MethodSelectionStrategy {
public:
    /** `name` is shown in the method-ordering message (the C# adapter passes the strategy's type name). */
    explicit CallbackStrategy(std::string_view name);

    CallbackStrategy(const CallbackStrategy&) = delete;
    CallbackStrategy& operator=(const CallbackStrategy&) = delete;

    std::string_view name() const final { return name_; }

protected:
    /**
     * Writes up to out.size() method indices to `out` and returns the length of its order (a length
     * above out.size() means entries were left out; the order is then invalid), or a negative value to
     * abort the call with Callback.
     */
    virtual int32_t order_external(const Domain& domain, int32_t compound, std::span<const int32_t> feasible,
                                   int32_t depth, const WorldState& state, void* context, std::span<int32_t> out) = 0;

private:
    Status order(const Domain& domain, int32_t compound, std::span<const int32_t> feasible, int32_t depth,
                 const WorldState& state, void* context, std::span<int32_t> out, ErrorInfo& error) final;

    std::string name_;
    std::vector<uint8_t> used_;
    bool ordering_ = false;
};

/**
 * True when `ordered` holds the entries of `feasible`, each exactly once (as many times as it
 * appears there). `used` is a reusable buffer, so the check does not allocate after warm-up.
 */
HTN_CORE_API bool is_permutation_of(std::span<const int32_t> feasible, std::span<const int32_t> ordered,
                                    std::vector<uint8_t>& used);

/**
 * Fills `error` with MethodOrdering, `compound` as the element, and the C# core's message: `Strategy
 * <strategy> returned an invalid order for task '<compound>': expected a permutation of [<ids>], got
 * [<ids>].` (an index that names no method of `domain` reads `null`). `truncated` adds `...` after the
 * entries of an order longer than its buffer, whose remaining entries the core never saw.
 */
HTN_CORE_API void method_ordering_error(std::string_view strategy, const Domain& domain, int32_t compound,
                                        std::span<const int32_t> feasible, std::span<const int32_t> ordered,
                                        ErrorInfo& error, bool truncated = false);

}  // namespace htn
