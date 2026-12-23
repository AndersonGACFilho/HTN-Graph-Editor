#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "Containers/Set.h"
#include "CoreTypes.h"
#include "Events/HtnEvent.h"
#include "Execution/HtnActionExecution.h"
#include "Execution/HtnAgentOptions.h"
#include "Execution/HtnAgentStopReason.h"
#include "Execution/HtnAgentTestHooks.h"
#include "Execution/HtnAgentTickResult.h"
#include "Execution/HtnExecutablePlan.h"
#include "Execution/HtnPlanChange.h"
#include "HtnError.h"
#include "Misc/Optional.h"
#include "Native/HtnNativeTaskRef.h"
#include "Templates/PimplPtr.h"
#include "Templates/SharedPointer.h"
#include "Templates/UniquePtr.h"
#include "UObject/NameTypes.h"

class FHtnActionRegistry;
class FHtnAgentContext;
class FHtnNativeWorldState;
class FHtnPlanner;
class FHtnSharedFactChannel;

namespace UE::HtnGraph::Private
{
	struct FExecutionAccess;
}

/**
 * Owns, validates, replans and executes the plan of one NPC (C# HtnAgent with immediate full replanning), over the
 * native core's agent. It owns its planner, its pool of action instances and its subscriptions, and shares the action
 * registry, the context (which owns the blackboard), the planning queue and the authority. Destroying it aborts the
 * running action (OnAbort), leaves its queue and stops listening to every channel, raising no event. Single owner
 * thread; not reentrant (Tick from one of its own event handlers is checkf).
 */
class HTNGRAPHCORE_API FHtnAgent
{
public:
	/**
	 * Creates an agent planning RootTasks (copied; a root of index INDEX_NONE fails when planned with UnknownTaskType)
	 * with Planner (valid, checkf otherwise). InvalidOperation (`Primitive tasks [<ids>] have no action or use action ids
	 * that are not registered: [<action ids>].`, an unbound action printed `none`) when a primitive reachable from the
	 * roots has no registered action; InvalidArgument (`Stall limit must be at least 1, got <value>.`) for a stall limit
	 * below 1. The context's blackboard must be a state of the planner's domain, and the goal a constraint of it (checkf).
	 */
	static THtnResult<TUniquePtr<FHtnAgent>> Create(TUniquePtr<FHtnPlanner> Planner, TSharedRef<const FHtnActionRegistry> Actions,
	                                                TSharedRef<FHtnAgentContext> Context, TArray<FHtnNativeTaskRef> RootTasks,
	                                                FHtnAgentOptions Options = FHtnAgentOptions());
	/** As Create, with test-only seams. */
	static THtnResult<TUniquePtr<FHtnAgent>> Create(TUniquePtr<FHtnPlanner> Planner, TSharedRef<const FHtnActionRegistry> Actions,
	                                                TSharedRef<FHtnAgentContext> Context, TArray<FHtnNativeTaskRef> RootTasks, FHtnAgentOptions Options,
	                                                FHtnAgentTestHooks Hooks);

	FHtnAgent(const FHtnAgent&) = delete;
	FHtnAgent& operator=(const FHtnAgent&) = delete;
	~FHtnAgent();

	/** Identifier taken from the context. */
	FName GetId() const;
	/** Planner used for every replan; its events are raised for the agent's plan calls too. */
	FHtnPlanner& GetPlanner() const;
	/** Context handed to actions. */
	FHtnAgentContext& GetContext() const;
	/** The blackboard (the context's). */
	FHtnNativeWorldState& GetBlackboard() const;
	/** The settings. */
	const FHtnAgentOptions& GetOptions() const;
	/** Root tasks planned on every replan, in order. */
	TConstArrayView<FHtnNativeTaskRef> GetRootTasks() const;
	/** Plan being executed; the empty plan when there is none. */
	const FHtnExecutablePlan& GetPlan() const;
	/** Execution of the current primitive, or null when none has started. */
	const FHtnActionExecution* GetCurrentExecution() const;
	/** Number of ticks run. */
	int64 GetTickCount() const;
	/** Whether the agent is stopped. */
	bool IsStopped() const;
	/** Why the agent stopped; unset when running. */
	TOptional<EHtnAgentStopReason> GetStopReason() const;
	/** Whether the agent is waiting in its planning queue or holds a plan not yet adopted. */
	bool IsWaitingForPlanning() const;
	/** Whether the last tick had authority; true before the first tick. */
	bool HadAuthority() const;

	/** Raised once per tick of a running agent with its result. */
	THtnEvent<FHtnAgentTickResult>& OnTicked();
	/** Raised whenever the agent replaces its plan. */
	THtnEvent<FHtnPlanChange>& OnPlanChanged();
	/** Raised once when the agent stops, after OnTicked of the same tick. */
	THtnEvent<EHtnAgentStopReason>& OnStopped();
	/** Raised at the start of a tick when the blackboard changed since the previous tick, with a snapshot. */
	THtnEvent<TSharedRef<const FHtnNativeWorldState>>& OnBlackboardChanged();

	/**
	 * Runs one tick: count, authority, observe, goal, decide, replan, execute one step, report. Planner, validation,
	 * condition and effect errors and an undefined action status (InvalidOperation, `Action '<id>' returned undefined
	 * status <n>.`) are returned and leave the agent as it was at the failing step; a later tick continues from there.
	 */
	THtnResult<FHtnAgentTickResult> Tick();
	/** Replaces the roots (the action check of Create); the next tick aborts the running action and replans. */
	FHtnVoidResult SetRootTasks(TArray<FHtnNativeTaskRef> RootTasks);
	/** Asks for a replan from the roots on the next tick; clears a stop. */
	void RequestReplan();
	/** Clears a stop; the next tick replans. */
	void Resume();
	/**
	 * Writes the facts of Channel into the blackboard until StopListening or destruction: a fact is skipped when
	 * AcceptedKeys is set and lacks its key, when the domain does not know the key, or when the blackboard already holds
	 * a strictly equal value. Listening again to the same channel replaces the filter.
	 */
	void ListenTo(FHtnSharedFactChannel& Channel, TOptional<TSet<FName>> AcceptedKeys = TOptional<TSet<FName>>());
	/** Stops listening to Channel; nothing happens when the agent does not listen to it. */
	void StopListening(const FHtnSharedFactChannel& Channel);

private:
	friend struct UE::HtnGraph::Private::FExecutionAccess;
	struct FImpl;

	FHtnAgent();

	TPimplPtr<FImpl> Impl;
};
