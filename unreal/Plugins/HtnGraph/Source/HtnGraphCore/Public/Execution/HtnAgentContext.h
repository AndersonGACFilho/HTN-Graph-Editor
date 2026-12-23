#pragma once

#include "CoreTypes.h"
#include "Native/HtnNativeWorldState.h"
#include "UObject/NameTypes.h"

namespace UE::HtnGraph::Private
{
	struct FExecutionAccess;
}

/**
 * What an agent's actions receive (C# AgentContext; the services and the random source come with #67): the
 * agent's ID, its blackboard, which the context owns, and the number of the tick making the call. Shared by the
 * agent and the engine code that drives it; single owner thread.
 */
class HTNGRAPHCORE_API FHtnAgentContext
{
public:
	/** A context owning Blackboard (a valid state, checkf otherwise). */
	FHtnAgentContext(FName InAgentId, FHtnNativeWorldState InBlackboard);

	/** Identifier of the agent. */
	FName GetAgentId() const { return AgentId; }
	/** The blackboard the agent observes, validates against and writes PlanAndExecute effects to. */
	FHtnNativeWorldState& GetBlackboard() { return Blackboard; }
	/** The blackboard, read-only. */
	const FHtnNativeWorldState& GetBlackboard() const { return Blackboard; }
	/** Number of the agent tick making the current action call (C# TickIndex); 0 before the first one. */
	int64 GetTickIndex() const { return TickIndex; }

	/** Seconds since the previous tick, written by the engine before ticking (C# DeltaTime); 0 by default. */
	double DeltaTime = 0.0;

private:
	friend struct UE::HtnGraph::Private::FExecutionAccess;

	FName AgentId;
	FHtnNativeWorldState Blackboard;
	int64 TickIndex = 0;
};
