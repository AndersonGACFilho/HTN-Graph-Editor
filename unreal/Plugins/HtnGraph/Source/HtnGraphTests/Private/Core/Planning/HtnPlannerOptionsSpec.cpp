#include "Misc/AutomationTest.h"
#include "Planning/HtnPlannerOptions.h"

BEGIN_DEFINE_SPEC(FHtnPlannerOptionsSpec, "HtnGraph.Core.PlannerOptions", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnPlannerOptionsSpec)

void FHtnPlannerOptionsSpec::Define()
{
	It(TEXT("Make_Default_MaxDepthIsSixtyFour"), [this]()
	{
		TestEqual(TEXT("MaxDepth"), FHtnPlannerOptions().GetMaxDepth(), 64);
	});

	It(TEXT("Make_Zero_ReturnsInvalidArgumentError"), [this]()
	{
		const THtnResult<FHtnPlannerOptions> Options = FHtnPlannerOptions::Make(0);
		TestEqual(TEXT("Error"), Options.HasError() ? Options.GetError().ToString() : FString(), FString(TEXT("InvalidArgument: MaxDepth must lie in [1, 1024], got 0.")));
	});

	It(TEXT("Make_AboveMaxSupportedDepth_ReturnsInvalidArgumentError"), [this]()
	{
		const THtnResult<FHtnPlannerOptions> Options = FHtnPlannerOptions::Make(FHtnPlannerOptions::MaxSupportedDepth + 1);
		TestEqual(TEXT("Error"), Options.HasError() ? Options.GetError().ToString() : FString(), FString(TEXT("InvalidArgument: MaxDepth must lie in [1, 1024], got 1025.")));
	});
}
