#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "CoreTypes.h"

/**
 * A method that decomposed a compound task over the half-open plan span [Start, End) (C# MethodDecomposition),
 * with methods and compounds as indices of the planner's native domain. Immutable value.
 */
class HTNGRAPHCORE_API FHtnMethodDecomposition
{
public:
	/**
	 * Failed are the first FailedCount entries of Candidates; checkf on inconsistent arguments (negative
	 * indices, end before start, negative depth, FailedCount outside [0, Candidates.Num()]).
	 */
	FHtnMethodDecomposition(int32 Method, int32 CompoundTask, int32 StartIndex, int32 EndIndex, int32 Depth, TArray<int32> Candidates,
	                        int32 FailedCount, bool bOpened = false);

	/** Index of the method applied. */
	int32 GetMethod() const { return Method; }
	/** Index of the compound task the method decomposed. */
	int32 GetCompoundTask() const { return CompoundTask; }
	int32 GetStartIndex() const { return StartIndex; }
	int32 GetEndIndex() const { return EndIndex; }
	/** Decomposition depth of the compound task; 0 for a root. */
	int32 GetDepth() const { return Depth; }
	/** Feasible methods in the order the strategy offered them. */
	TConstArrayView<int32> GetCandidates() const { return Candidates; }
	/** Methods tried before the chosen one and discarded by backtracking (a prefix of Candidates). */
	TConstArrayView<int32> GetFailed() const { return TConstArrayView<int32>(Candidates.GetData(), FailedCount); }
	/** Whether execution entered the span; false in planner output. */
	bool IsOpened() const { return bOpened; }
	/** True when the span holds no primitive task. */
	bool IsEmpty() const { return StartIndex == EndIndex; }
	/** A copy with a new span and opened flag. */
	FHtnMethodDecomposition Rebased(int32 NewStartIndex, int32 NewEndIndex, bool bNewOpened) const;
	/** Same method and task, span, depth, flag and candidate and failed sequences. */
	bool operator==(const FHtnMethodDecomposition& Other) const;

private:
	int32 Method;
	int32 CompoundTask;
	int32 StartIndex;
	int32 EndIndex;
	int32 Depth;
	TArray<int32> Candidates;
	int32 FailedCount;
	bool bOpened;
};
