#pragma once

#include "CoreTypes.h"
#include "HtnError.h"

namespace htn
{
	class WorldState;
}

namespace UE::HtnGraph::Private
{
	struct FNativeAccess;
}

/**
 * RAII handle of one trial of a native world state: the destructor closes it, rolling back unless
 * committed. A state must outlive its open scopes. Move-only.
 */
class HTNGRAPHCORE_API FHtnNativeTrialScope
{
public:
	/** A closed handle. */
	FHtnNativeTrialScope() = default;
	/** Takes the trial of Other, which becomes closed. */
	FHtnNativeTrialScope(FHtnNativeTrialScope&& Other);
	FHtnNativeTrialScope& operator=(FHtnNativeTrialScope&&) = delete;
	FHtnNativeTrialScope(const FHtnNativeTrialScope&) = delete;
	FHtnNativeTrialScope& operator=(const FHtnNativeTrialScope&) = delete;
	/** Close(); a trial closed out of order stays open. */
	~FHtnNativeTrialScope();

	/** Whether the trial is open. */
	bool IsOpen() const;
	/** Keeps the writes of this trial when it closes; InvalidOperation with the core's message when not open. */
	FHtnVoidResult Commit();
	/**
	 * Closes the trial, rolling back unless committed; a no-op when closed; InvalidOperation with the
	 * core's message when a later trial is still open.
	 */
	FHtnVoidResult Close();

private:
	friend struct UE::HtnGraph::Private::FNativeAccess;
	FHtnNativeTrialScope(htn::WorldState& InState, int64 InId) : State(&InState), Id(InId) {}

	htn::WorldState* State = nullptr;
	int64 Id = 0;
};
