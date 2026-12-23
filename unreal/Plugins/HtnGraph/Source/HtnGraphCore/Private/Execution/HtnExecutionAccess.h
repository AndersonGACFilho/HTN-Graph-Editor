#pragma once

#include "Containers/Array.h"
#include "Containers/Map.h"
#include "CoreTypes.h"
#include "Events/HtnEvent.h"
#include "Execution/HtnAction.h"
#include "Execution/HtnActionRegistry.h"
#include "Execution/HtnAgentContext.h"
#include "Execution/HtnPlanningQueue.h"
#include "Execution/HtnSharedFact.h"
#include "Execution/HtnSharedFactChannel.h"
#include "HtnError.h"
#include "Misc/Optional.h"
#include "Native/HtnNativeAccess.h"
#include "Templates/Function.h"
#include "Templates/UniquePtr.h"
#include "UObject/NameTypes.h"

#include "Native/HtnNativeCore.h"

#include <cstdint>
#include <memory>

class FHtnAgent;
class FHtnPlanner;

/** The core's registry (ids and dispatch callbacks) and the engine names and factories by core index. */
struct FHtnActionRegistry::FImpl
{
	htn::ActionRegistry Native;
	TArray<FName> Ids;
	TArray<FHtnActionFactory> Factories;
};

/** The core's channel and the engine event raised after the listening agents. */
struct FHtnSharedFactChannel::FImpl
{
	htn::SharedFactChannel Native;
	THtnEvent<FHtnSharedFact> FactRaised;
};

namespace UE::HtnGraph::Private
{
	struct FAgentCallContext;

	/**
	 * Idle instances of the actions one agent ran, per registry index (C# ActionInstancePool): renting pops an idle
	 * instance or creates one; returning keeps at most Capacity idle instances per action.
	 */
	class FActionInstancePool
	{
	public:
		/** Idle instances kept per action (C# ActionInstancePool.DefaultCapacityPerAction). */
		static constexpr int32 DefaultCapacityPerAction = 4;

		explicit FActionInstancePool(const FHtnActionRegistry& InRegistry, int32 InCapacity = DefaultCapacityPerAction);

		/** An idle instance of the action at Action, or a new one. */
		TUniquePtr<FHtnAction> Rent(int32 Action);
		/** Keeps Instance for a later Rent unless Capacity instances of the action are idle. */
		void Return(int32 Action, TUniquePtr<FHtnAction> Instance);

	private:
		const FHtnActionRegistry& Registry;
		int32 Capacity;
		TMap<int32, TArray<TUniquePtr<FHtnAction>>> Idle;
	};

	/**
	 * The core call context of one agent: the keys and error slot every free-logic, score and strategy callback reads
	 * (FCallContext), plus what the action dispatcher and the planning queue need.
	 */
	struct FAgentCallContext : FCallContext
	{
		FAgentCallContext(FHtnAgentContext& InAgentContext, FHtnPlanner& InPlanner, const FHtnNativeDomain& InDomain, FActionInstancePool& InPool)
		    : AgentContext(&InAgentContext), Planner(&InPlanner), Domain(&InDomain), Pool(&InPool)
		{
			Keys = &InDomain.GetKeys();
			Error = &CallbackError;
		}

		FAgentCallContext(const FAgentCallContext&) = delete;
		FAgentCallContext& operator=(const FAgentCallContext&) = delete;

		/** The call context the core hands back to a callback. */
		static FAgentCallContext& From(void* Context) { return static_cast<FAgentCallContext&>(*static_cast<FCallContext*>(Context)); }
		/** The pointer passed to the core as the agent's call context. */
		void* AsContext() { return static_cast<FCallContext*>(this); }

		FHtnAgentContext* AgentContext;
		FHtnPlanner* Planner;
		const FHtnNativeDomain* Domain;
		FActionInstancePool* Pool;
		/** The instance rented for the current execution. */
		TUniquePtr<FHtnAction> Current;
		/** The first engine error of the current core call (a strategy, score or validation seam error). */
		TOptional<FHtnError> CallbackError;
	};

	/** The core's action callback: forwards every phase to the agent's pooled instance. */
	int32_t DispatchAction(const htn::ActionCall& Call, void* User, void* Context, int32_t* OutStatus);

	/** Access to the private parts of the execution types. */
	struct FExecutionAccess
	{
		static const htn::ActionRegistry& Native(const FHtnActionRegistry& Registry) { return Registry.Impl->Native; }
		static FHtnActionRegistry::FImpl& Impl(const FHtnActionRegistry& Registry) { return *Registry.Impl; }
		static htn::SharedFactChannel& Native(FHtnSharedFactChannel& Channel) { return Channel.Impl->Native; }
		static const htn::SharedFactChannel& Native(const FHtnSharedFactChannel& Channel) { return Channel.Impl->Native; }
		static void SetTickIndex(FHtnAgentContext& Context, const int64 TickIndex) { Context.TickIndex = TickIndex; }
		/** The core queue of an engine queue. */
		static htn::PlanningQueue& Native(FHtnPlanningQueue& Queue);
		/** Registers an agent created with Queue, so ProcessFrame prepares its plan calls. */
		static void Attach(FHtnPlanningQueue& Queue, FAgentCallContext& Agent);
		/** Unregisters an agent being destroyed. */
		static void Detach(FHtnPlanningQueue& Queue, FAgentCallContext& Agent);
		/** The core agent of an engine agent. */
		static const htn::Agent& Native(const FHtnAgent& Agent);
	};
} // namespace UE::HtnGraph::Private
