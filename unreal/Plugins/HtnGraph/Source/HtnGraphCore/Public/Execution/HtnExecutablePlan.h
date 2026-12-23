#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "CoreTypes.h"
#include "HtnError.h"
#include "Planning/HtnMethodDecomposition.h"
#include "Templates/SharedPointer.h"

class FHtnNativeDomain;
struct FHtnPlanningResult;

namespace UE::HtnGraph::Private
{
	struct FNativeAccess;
}

/**
 * Planned primitives with their decomposition records and an execution cursor (C# ExecutablePlan), over the native
 * core's executable plan. Immutable and cheap to copy: every copy, advanced or started plan shares the tasks and
 * records (Advance and StartCurrent allocate one small cursor and never copy them). Methods, compounds and
 * primitives are indices of the plan's native domain, which the plan keeps alive.
 */
class HTNGRAPHCORE_API FHtnExecutablePlan
{
public:
	/** The empty plan: complete, no current task, no domain. */
	FHtnExecutablePlan();

	/**
	 * A plan at cursor 0, not started: Tasks are primitive indices, Decompositions the records with absolute spans.
	 * InvalidArgument when a record ends beyond the tasks (`Decomposition of method '<id>' spans [<start>,<end>)
	 * outside a plan of <count> tasks.`) or an index is outside the domain.
	 */
	static THtnResult<FHtnExecutablePlan> Make(TSharedRef<const FHtnNativeDomain> Domain, TArray<int32> Tasks,
	                                           TArray<FHtnMethodDecomposition> Decompositions);
	/** The plan of a planning result (moves its records). */
	static FHtnExecutablePlan FromResult(FHtnPlanningResult&& Result);

	/** Domain the plan references; null for the empty plan. */
	const TSharedPtr<const FHtnNativeDomain>& GetDomain() const { return Domain; }
	/** Every task of the plan, executed ones included; a view valid while any copy of the plan lives. */
	TConstArrayView<int32> GetTasks() const;
	/** Records as produced by the planner, absolute spans. */
	TConstArrayView<FHtnMethodDecomposition> GetDecompositions() const;
	/** Tasks already succeeded; the cursor. */
	int32 GetExecutedCount() const;
	/** Whether the task at the cursor has started running. */
	bool IsCurrentStarted() const;
	/** True when every task has been executed (or the plan is empty). */
	bool IsComplete() const;
	/** Primitive at the cursor, or INDEX_NONE when complete. */
	int32 GetCurrent() const;
	/** Tasks not yet executed, current first; a view into the shared array. */
	TConstArrayView<int32> GetRemainingTasks() const;
	/** Records still relevant, rebased on the remaining tasks and flagged opened or not (a new array). */
	TArray<FHtnMethodDecomposition> GetRemainingDecompositions() const;
	/** The plan with the current task executed and the next not started; checkf when complete. */
	FHtnExecutablePlan Advance() const;
	/** The plan with the current task running; checkf when complete. */
	FHtnExecutablePlan StartCurrent() const;
	/** Whether execution entered the span of a record of this plan (absolute indices). */
	bool IsOpened(const FHtnMethodDecomposition& Decomposition) const;

private:
	friend struct UE::HtnGraph::Private::FNativeAccess;
	struct FState;

	FHtnExecutablePlan(TSharedPtr<const FHtnNativeDomain> InDomain, TSharedPtr<const FState> InState);

	TSharedPtr<const FHtnNativeDomain> Domain;
	TSharedPtr<const FState> State;
};
