#pragma once

#include "CoreTypes.h"
#include "HtnError.h"
#include "Templates/Function.h"
#include "UObject/NameTypes.h"

class FHtnNativeWorldStateView;
struct FHtnMethodScores;

namespace UE::HtnGraph::Private
{
	struct FNativeAccess;
}

/** A score computed by engine code: the score of a method in a simulated state, or an error. */
using FHtnMethodScoreFunction = TFunction<THtnResult<double>(const FHtnNativeWorldStateView& State)>;

/** Score of one method in a simulated state; lower is tried first (C# MethodScore). */
class HTNGRAPHCORE_API FHtnMethodScore
{
public:
	/** A score computed by Function (implicit, so a lambda is a score); it must be bound (checkf where it is used). */
	FHtnMethodScore(FHtnMethodScoreFunction InFunction);

	/**
	 * Evaluates the score on State: the constant, the key's value (Int as double, Float as is; a missing key
	 * is a MissingWorldKey error with Key set, a Bool or String value a WorldValue error, both with the C#
	 * messages), or the function's result.
	 */
	THtnResult<double> Evaluate(const FHtnNativeWorldStateView& State) const;

private:
	friend struct FHtnMethodScores;
	friend struct UE::HtnGraph::Private::FNativeAccess;

	enum class EKind : uint8
	{
		Constant,
		Key,
		Function,
	};

	FHtnMethodScore() = default;

	EKind Kind = EKind::Constant;
	double Value = 0.0;
	FName Key;
	FHtnMethodScoreFunction Function;
};

/** Factory of common scores (C# MethodScores). */
struct HTNGRAPHCORE_API FHtnMethodScores
{
	/** A score ignoring the state. */
	static FHtnMethodScore Constant(double Value);
	/** A score reading a numeric key (Int or Float) as a double; checkf on NAME_None. */
	static FHtnMethodScore FromKey(FName Key);
};
