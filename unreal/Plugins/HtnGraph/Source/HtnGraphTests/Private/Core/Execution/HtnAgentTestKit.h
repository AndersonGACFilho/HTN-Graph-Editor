#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "Containers/Map.h"
#include "Containers/UnrealString.h"
#include "Core/Execution/HtnTestPlans.h"
#include "CoreTypes.h"
#include "Events/HtnEventSubscriptionSet.h"
#include "Execution/HtnActionRegistry.h"
#include "Execution/HtnAgent.h"
#include "Execution/HtnAgentContext.h"
#include "Execution/HtnAgentTickResult.h"
#include "Execution/HtnAuthority.h"
#include "Execution/HtnPlanChange.h"
#include "Execution/HtnPlanningQueue.h"
#include "Execution/HtnTaskStatus.h"
#include "HtnError.h"
#include "Misc/Optional.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeTaskRef.h"
#include "Native/HtnNativeWorldState.h"
#include "Planning/HtnMethodSelectionStrategy.h"
#include "Templates/SharedPointer.h"
#include "Templates/UniquePtr.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

class FHtnSharedFactChannel;

/**
 * Helpers of the agent, shared fact, planning queue, authority, two-world and logging specs (C# AgentTestKit,
 * RecordingAction and SwitchableAuthority): small domains described like the C# task graphs and built with the
 * adapter's builder (every key a spec writes is interned, because a native blackboard holds only the domain's
 * keys), scripted actions logging "OnStart:walk", "Tick:walk", "OnEnd:walk:Success" and "OnAbort:walk", a
 * counting validation seam, and the agent's events recorded as copies.
 */
namespace UE::HtnGraph::Private::AgentTests
{
	using ExecutionTests::FChange;
	using ExecutionTests::FRequirement;

	FHtnWorldValue Yes();
	FHtnWorldValue No();
	FHtnWorldValue Num(int64 Value);

	/** A subtask: a primitive (declared at its first use, with its preconditions and effects) or a compound call. */
	struct FSub
	{
		bool bCompound = false;
		FName Id;
		TArray<FRequirement> Preconditions;
		TArray<FChange> Effects;
	};

	/** C# AgentTestKit.Primitive: a primitive with action "test.<id>". */
	FSub Prim(FName Id, TArray<FRequirement> Preconditions = {}, TArray<FChange> Effects = {});
	/** A call to a compound of the same domain. */
	FSub Call(FName Id);

	/** C# AgentTestKit.Method: a method with its ID, preconditions, invariants and ordered subtasks. */
	struct FMethodSpec
	{
		FName Id;
		TArray<FRequirement> Preconditions;
		TArray<FRequirement> Invariants;
		TArray<FSub> Subtasks;
	};

	/** A compound task and its methods in port order. */
	struct FCompoundSpec
	{
		FName Id;
		TArray<FMethodSpec> Methods;
	};

	/** Patrol: [walk, look], no conditions. */
	FCompoundSpec Patrol();
	/** Enter: [walk, open_door], open_door requires door_locked false. */
	FCompoundSpec Enter();
	/** Conformance case 3: safe_route [take_detour, cross_detour] while dangerous, else direct [walk_direct]. */
	FCompoundSpec ReachExit();
	/** Watch: calm [idle] while alarm_raised is false (precondition and invariant), alert [run] once true. */
	FCompoundSpec Watch();
	/** A compound whose only method ("<id>.only") has the given subtasks. */
	FCompoundSpec Sequence(FName Id, TArray<FSub> Subtasks = {});
	/** A compound whose only method requires a key that is never set. */
	FCompoundSpec Impossible();
	/** Wander: left, right and stay, one method each (the seeded random strategy's choices). */
	FCompoundSpec Wander();

	/** Every key the agent specs write, interned in each test domain. */
	TArray<FName> StandardKeys();
	/** Builds a domain declaring Compounds (primitives under their first use), interning Keys and registering Constraints. */
	TSharedRef<const FHtnNativeDomain> BuildDomain(const TArray<FCompoundSpec>& Compounds, const TArray<FRequirement>& Constraints = {},
	                                               const TArray<FName>& Keys = StandardKeys());

	/** C# SwitchableAuthority: an authority whose answer the spec sets. */
	class FSwitchableAuthority final : public IHtnAuthority
	{
	public:
		virtual bool HasAuthority() const override { return bHasAuthority; }

		bool bHasAuthority = true;
	};

	/** A queue clock advancing MillisecondsPerCall on every read (C# SteppingClock), in seconds. */
	TFunction<double()> SteppingClock(double MillisecondsPerCall);
	/** C# `new PlanningQueue(max, milliseconds, clock)`; checkf when the arguments are rejected. */
	TSharedRef<FHtnPlanningQueue> MakeQueue(int32 MaxPlans = FHtnPlanningQueue::DefaultMaxPlansPerFrame, double Milliseconds = 0.0, TFunction<double()> Clock = nullptr);
	/** Processes one frame and returns the plans built (INDEX_NONE on error). */
	int32 ProcessFrame(FHtnPlanningQueue& Queue);

	/** Settings of a kit agent (C# HtnAgentOptions); the goal is registered in the agent's domain. */
	struct FKitOptions
	{
		TOptional<FRequirement> Goal;
		int32 StallLimit = FHtnAgentOptions::DefaultStallLimit;
		bool bValidateOnlyWhenChanged = true;
		TSharedPtr<FHtnPlanningQueue> PlanningQueue;
		TSharedPtr<const IHtnAuthority> Authority;
	};

	/**
	 * Builds one agent over a small domain with scripted actions and records what it does (C# AgentTestKit). Every
	 * primitive of the domain is registered as "test.<id>". Writes made with Set before the agent exists are applied to
	 * its blackboard when it is created. Not copyable (the actions refer to it).
	 */
	class FAgentTestKit
	{
	public:
		FAgentTestKit() = default;
		FAgentTestKit(const FAgentTestKit&) = delete;
		FAgentTestKit& operator=(const FAgentTestKit&) = delete;
		~FAgentTestKit();

		/** ID of the agent. */
		FName AgentId = TEXT("guard");
		/** Lifecycle calls, for example "OnStart:walk", "Tick:walk", "OnEnd:walk:Success", "OnAbort:walk". */
		TArray<FString> Log;
		/** Action instances the factories created. */
		int32 Created = 0;
		/** Number of validations the agent ran. */
		int32 Validations = 0;
		/** Results raised by OnTicked. */
		TArray<FHtnAgentTickResult> Ticks;
		/** Plan changes raised by OnPlanChanged. */
		TArray<FHtnPlanChange> Changes;
		/** Stop reasons raised by OnStopped. */
		TArray<EHtnAgentStopReason> Stops;
		/** Snapshots raised by OnBlackboardChanged. */
		TArray<TSharedRef<const FHtnNativeWorldState>> Snapshots;
		/** Error of the last Tick, if any. */
		TOptional<FHtnError> LastError;

		/** Scripts the statuses an action returns on successive ticks; afterwards it returns Success. */
		void Script(FName Primitive, TArray<EHtnTaskStatus> Statuses);
		/** Writes the blackboard now, or when the agent is created. */
		void Set(FName Key, const FHtnWorldValue& Value);
		/** Whether the blackboard holds Key. */
		bool Has(FName Key) const;
		/** The value at Key (Bool false when absent). */
		FHtnWorldValue Get(FName Key) const;

		/** Builds an agent planning Roots (each a compound of its own domain) depth-first or with Strategy. */
		FHtnAgent& Agent(const TArray<FCompoundSpec>& Roots, const FKitOptions& Options = FKitOptions(), TSharedPtr<IHtnMethodSelectionStrategy> Strategy = nullptr);
		/** Builds an agent over a given, possibly shared, domain. */
		FHtnAgent& AgentOver(const TSharedRef<const FHtnNativeDomain>& Domain, const TArray<FName>& Roots, const FKitOptions& Options = FKitOptions(),
		                     TSharedPtr<IHtnMethodSelectionStrategy> Strategy = nullptr);
		/** The agent. */
		FHtnAgent& GetAgent() const { return *AgentPtr; }
		/** Destroys the agent (the context and its blackboard stay). */
		void DestroyAgent();

		/** Ticks the agent, keeping an error in LastError, and returns its result (the default result on error). */
		FHtnAgentTickResult Tick();
		/** Ticks the agent Count times and returns the last result (C# TickTimes). */
		FHtnAgentTickResult TickTimes(int32 Count);

		/** The agent's domain. */
		const FHtnNativeDomain& GetDomain() const { return *Domain; }
		/** The blackboard (exists once the agent was created). */
		FHtnNativeWorldState& GetBlackboard() const { return Context->GetBlackboard(); }
		/** The compound with this ID. */
		FHtnNativeTaskRef Root(FName Id) const;
		/** The ID of a primitive, or "" for INDEX_NONE (C# null). */
		FString Id(int32 Task) const;
		/** The IDs of primitives. */
		TArray<FString> Ids(TConstArrayView<int32> Tasks) const;
		/** Number of log entries equal to Entry. */
		int32 Count(const FString& Entry) const;
		/** Whether the log holds Entry. */
		bool Logged(const FString& Entry) const;

		/** Records a lifecycle call (the scripted actions). */
		void Note(const FString& Entry) { Log.Add(Entry); }
		/** The next scripted status of the action of Primitive. */
		EHtnTaskStatus Next(FName Primitive);

	private:
		struct FScript
		{
			TArray<EHtnTaskStatus> Statuses;
			int32 Next = 0;
		};

		TMap<FName, FScript> Scripts;
		TArray<TPair<FName, FHtnWorldValue>> Pending;
		TSharedPtr<const FHtnNativeDomain> Domain;
		TSharedPtr<FHtnAgentContext> Context;
		FHtnEventSubscriptionSet Subscriptions;
		TUniquePtr<FHtnAgent> AgentPtr;
	};
} // namespace UE::HtnGraph::Private::AgentTests
