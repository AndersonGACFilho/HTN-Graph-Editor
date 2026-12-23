#pragma once

#include "Containers/UnrealString.h"
#include "Conformance/HtnScenario.h"

/**
 * The native path of the conformance runner: builds a scenario's domain through the native core's
 * adapter (FHtnNativeDomainBuilder), plans its roots once with FHtnNativePlanner and compares the
 * first plan (tasks and decomposition records) with the fixture. Execution, cost and the candidates
 * of records are not in the native core yet, so only the scenarios listed as supported run.
 */
struct FHtnConformanceNativePath
{
	/** The reason every scenario but the supported ones is disabled on the native path. */
	static constexpr const TCHAR* NotImplemented = TEXT("native core: feature not implemented");

	/** Why the native path cannot run the scenario yet; empty when it can. */
	static FString DisabledReason(const FHtnScenario& Scenario);
	/** The first plan through the adapter: "tasks: a, b; records: m c [0,2) 1, ...", or the error. */
	static FString Run(const FHtnScenario& Scenario);
	/** The same text from the fixture: ticksLog[0].planned and plans[0]. */
	static FString Expected(const FHtnScenario& Scenario);
};
