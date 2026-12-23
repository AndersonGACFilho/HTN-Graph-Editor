#include "Planning/HtnMethodDecomposition.h"

#include "Misc/AssertionMacros.h"

FHtnMethodDecomposition::FHtnMethodDecomposition(const int32 InMethod, const int32 InCompoundTask, const int32 InStartIndex, const int32 InEndIndex,
                                                 const int32 InDepth, TArray<int32> InCandidates, const int32 InFailedCount, const bool bInOpened)
    : Method(InMethod), CompoundTask(InCompoundTask), StartIndex(InStartIndex), EndIndex(InEndIndex), Depth(InDepth),
      Candidates(MoveTemp(InCandidates)), FailedCount(InFailedCount), bOpened(bInOpened)
{
	checkf(StartIndex >= 0, TEXT("The start index must not be negative."));
	checkf(EndIndex >= StartIndex, TEXT("The end index must not be below the start index."));
	checkf(Depth >= 0, TEXT("The depth must not be negative."));
	checkf(FailedCount >= 0 && FailedCount <= Candidates.Num(), TEXT("The failed count must lie in [0, %d], got %d."), Candidates.Num(), FailedCount);
}

FHtnMethodDecomposition FHtnMethodDecomposition::Rebased(const int32 NewStartIndex, const int32 NewEndIndex, const bool bNewOpened) const
{
	return FHtnMethodDecomposition(Method, CompoundTask, NewStartIndex, NewEndIndex, Depth, Candidates, FailedCount, bNewOpened);
}

bool FHtnMethodDecomposition::operator==(const FHtnMethodDecomposition& Other) const
{
	return Method == Other.Method && CompoundTask == Other.CompoundTask && StartIndex == Other.StartIndex && EndIndex == Other.EndIndex && Depth == Other.Depth &&
	       bOpened == Other.bOpened && FailedCount == Other.FailedCount && Candidates == Other.Candidates;
}
