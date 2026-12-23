#pragma once

#include "CoreTypes.h"
#include "Execution/HtnTaskStatus.h"

class FHtnAgentContext;

/**
 * A native C++ action executed for a primitive task (C# HtnAction; the UObject and Blueprint actions come with #67).
 * The agent calls OnStart once before the first Tick, Tick once per agent tick until it returns Success or Failure,
 * then OnEnd with that status, or OnAbort when the running action is interrupted. Instances are pooled per agent and
 * reused, so an action resets its own state in OnStart.
 */
class HTNGRAPHCORE_API FHtnAction
{
public:
	virtual ~FHtnAction() = default;

	/** Called once before the first Tick of an execution. */
	virtual void OnStart(FHtnAgentContext& Context) {}
	/** Advances the action by one agent tick. */
	virtual EHtnTaskStatus Tick(FHtnAgentContext& Context) = 0;
	/** Called once when Tick returned Success or Failure. */
	virtual void OnEnd(FHtnAgentContext& Context, EHtnTaskStatus Status) {}
	/** Called once when the running action is interrupted (a replan, the goal, a lost authority, the agent's destruction). */
	virtual void OnAbort(FHtnAgentContext& Context) {}
};
