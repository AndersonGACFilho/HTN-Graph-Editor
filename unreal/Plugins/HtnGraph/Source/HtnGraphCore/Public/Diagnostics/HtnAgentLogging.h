#pragma once

#include "CoreTypes.h"
#include "Events/HtnEventSubscriptionSet.h"
#include "Templates/SharedPointer.h"

class FHtnAgent;
class IHtnLogger;

/** Turns the events of one agent and its planner into log lines (C# AgentLogging); holds no state. */
struct HTNGRAPHCORE_API FHtnAgentLogging
{
	/**
	 * Subscribes to the agent's and its planner's events; resetting or destroying the set unsubscribes all. The planner
	 * trace is subscribed only when Debug is enabled at attach time, the plan durations only when Info is. Every line
	 * starts with "[<agentId>] "; levels are checked before formatting.
	 */
	[[nodiscard]] static FHtnEventSubscriptionSet Attach(FHtnAgent& Agent, TSharedRef<IHtnLogger> Logger);
};
