#include "Conformance/HtnConformanceHarness.h"
#include "Conformance/HtnConformanceNativePath.h"

namespace UE::HtnGraph::Private::ConformanceHarness
{
	/** Runs complete scenarios through the native core's adapter and FHtnAgent. */
	class FNativeHarness final : public IHtnConformanceHarness
	{
	public:
		virtual TArray<FString> GetFeatures() const override
		{
			return FHtnConformanceFeatures::All();
		}

		virtual FHtnScenarioResult Run(const FHtnScenario& Scenario) override
		{
			return FHtnConformanceNativePath::RunScenario(Scenario);
		}

		virtual FString GetDisabledReason(const FHtnScenario& Scenario) const override
		{
			return FHtnConformanceNativePath::ScenarioDisabledReason(Scenario);
		}
	};
} // namespace UE::HtnGraph::Private::ConformanceHarness

TUniquePtr<IHtnConformanceHarness> CreateConformanceHarness()
{
	return MakeUnique<UE::HtnGraph::Private::ConformanceHarness::FNativeHarness>();
}
