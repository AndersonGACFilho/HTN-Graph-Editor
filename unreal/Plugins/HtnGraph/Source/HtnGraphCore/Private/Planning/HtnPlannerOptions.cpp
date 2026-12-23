#include "Planning/HtnPlannerOptions.h"

#include "Native/HtnNativeAccess.h"

THtnResult<FHtnPlannerOptions> FHtnPlannerOptions::Make(const int32 MaxDepth)
{
	using namespace UE::HtnGraph::Private;
	htn::PlannerOptions Native;
	htn::ErrorInfo Error;
	if (htn::PlannerOptions::make(MaxDepth, Native, Error) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(Error, nullptr, nullptr));
	}
	return MakeValue(FHtnPlannerOptions(Native.max_depth));
}
