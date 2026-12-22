#pragma once

#include "Containers/Array.h"
#include "Containers/UnrealString.h"
#include "Conformance/HtnScenario.h"
#include "Templates/UniquePtr.h"

/** Runs a scenario against the port; implemented by the conformance cases issue. */
class IHtnConformanceHarness
{
public:
	virtual ~IHtnConformanceHarness() = default;

	/** Features this harness can run (FHtnConformanceFeatures values). */
	virtual TArray<FString> GetFeatures() const = 0;

	/** Runs the scenario and returns its result in the fixture shape. */
	virtual FHtnScenarioResult Run(const FHtnScenario& Scenario) = 0;
};

/** Returns the harness, or nullptr while none exists. Defined in HtnConformanceHarnessFactory.cpp. */
TUniquePtr<IHtnConformanceHarness> CreateConformanceHarness();

/** Feature names a scenario can require. */
struct FHtnConformanceFeatures
{
	static constexpr const TCHAR* const Planning = TEXT("planning");
	static constexpr const TCHAR* const Execution = TEXT("execution");
	static constexpr const TCHAR* const DeclaredHeuristic = TEXT("declaredHeuristic");
	static constexpr const TCHAR* const PlanningCost = TEXT("planningCost");
	static constexpr const TCHAR* const DepthLimit = TEXT("depthLimit");
	static constexpr const TCHAR* const Returns = TEXT("returns");

	/** Every known feature name. */
	static TArray<FString> All()
	{
		return {Planning, Execution, DeclaredHeuristic, PlanningCost, DepthLimit, Returns};
	}
};
