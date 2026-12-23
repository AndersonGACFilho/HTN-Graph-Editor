#include "Execution/HtnAgentContext.h"

#include "Misc/AssertionMacros.h"

FHtnAgentContext::FHtnAgentContext(const FName InAgentId, FHtnNativeWorldState InBlackboard) : AgentId(InAgentId), Blackboard(MoveTemp(InBlackboard))
{
	checkf(Blackboard.IsValid(), TEXT("An agent context needs a valid blackboard."));
}
