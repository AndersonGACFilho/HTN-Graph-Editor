#pragma once

#include "Containers/UnrealString.h"
#include "Conformance/HtnScenario.h"

/**
 * The native path of the conformance runner: builds a scenario's domain through the native core's
 * adapter (FHtnNativeDomainBuilder), plans its roots once from the initial state with FHtnPlanner and the
 * scenario's strategy and depth limit, and compares the first plan (tasks, records with candidates and
 * failed methods), its planning stats and, for a fixture that builds one plan, the planning cost with the
 * fixture; and runs complete scenarios tick by tick through FHtnAgent (the conformance harness, #68), with
 * scripted actions, the scripted sensor's changes, the goal and terminal conditions and the span returns of
 * the C# harness. A scenario whose strategy kind the path does not build is disabled, and full scenarios
 * that replan partially (#74) are disabled too.
 */
struct FHtnConformanceNativePath
{
	/** The reason a scenario with a strategy kind the native path does not build is disabled. */
	static constexpr const TCHAR* NotImplemented = TEXT("native core: feature not implemented");

	/** The reason a scenario that replans partially is disabled as a full scenario. */
	static constexpr const TCHAR* PartialReplanning = TEXT("native agent: partial replanning not implemented (#74)");

	/** Why the native path cannot plan the scenario's first plan yet; empty when it can. */
	static FString DisabledReason(const FHtnScenario& Scenario);
	/** The first plan through the adapter: "tasks: a, b; records: m c [0,2) 1 candidates [..] failed [..]; stats: ...; cost: ...", or the error. */
	static FString Run(const FHtnScenario& Scenario);
	/** The same text from the fixture: ticksLog[0].planned, plans[0], planStats[0] and, for one plan, cost. */
	static FString Expected(const FHtnScenario& Scenario);
	/** Why the native path cannot run the complete scenario yet; empty when it can. */
	static FString ScenarioDisabledReason(const FHtnScenario& Scenario);
	/** The complete scenario through FHtnAgent, in the fixture's "expected" shape; an error is reported in "end". */
	static FHtnScenarioResult RunScenario(const FHtnScenario& Scenario);
};
