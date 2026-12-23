#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "CoreTypes.h"
#include "HtnError.h"
#include "Native/HtnNativeDecomposition.h"
#include "Native/HtnNativeTaskRef.h"
#include "Templates/PimplPtr.h"
#include "Templates/SharedPointer.h"

class FHtnNativeDomain;
class FHtnNativeWorldState;

/**
 * Depth-first planner with method backtracking over the native core. Single owner, move-only, one plan
 * call at a time; its buffers are reused, so planning does not allocate after warm-up.
 */
class HTNGRAPHCORE_API FHtnNativePlanner
{
public:
	/** Smallest depth limit. */
	static constexpr int32 MinDepth = 1;
	/** Largest depth limit. */
	static constexpr int32 MaxDepthLimit = 1024;
	/** Default depth limit. */
	static constexpr int32 DefaultMaxDepth = 64;

	/** A planner of Domain; MaxDepth must lie in [MinDepth, MaxDepthLimit] (checkf). */
	explicit FHtnNativePlanner(const TSharedRef<const FHtnNativeDomain>& Domain, int32 MaxDepth = DefaultMaxDepth);
	FHtnNativePlanner(FHtnNativePlanner&& Other);
	FHtnNativePlanner& operator=(FHtnNativePlanner&& Other);
	FHtnNativePlanner(const FHtnNativePlanner&) = delete;
	FHtnNativePlanner& operator=(const FHtnNativePlanner&) = delete;
	~FHtnNativePlanner();

	/** False once moved from; any other call on it is then a programming error (checkf). */
	bool IsValid() const { return Impl.IsValid(); }

	/**
	 * Plans Roots in order from a copy of State (a state of the planner's domain), which is never
	 * written: true when every root planned, false when one failed (the result keeps the planned
	 * prefix), or the error of a condition, effect or free logic (the result is then empty).
	 */
	THtnResult<bool> Plan(const FHtnNativeWorldState& State, TConstArrayView<FHtnNativeTaskRef> Roots);
	/** Primitive indices of the last plan. */
	TConstArrayView<int32> GetTasks() const;
	/** Decomposition records of the last plan, inner methods first. */
	TConstArrayView<FHtnNativeDecomposition> GetRecords() const;
	/** Number of roots the last plan call planned. */
	int32 GetPlannedRoots() const;
	/** Depth limit. */
	int32 GetMaxDepth() const;

private:
	struct FImpl;

	TPimplPtr<FImpl> Impl;
};
