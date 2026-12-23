#pragma once

#include "HtnError.h"
#include "Native/HtnKeyTable.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

namespace htn
{
	class WorldState;
}

namespace UE::HtnGraph::Private
{
	/** Writes Value at Key through the core's only write path; InvalidArgument for a key the domain does not have. */
	FHtnVoidResult SetValue(htn::WorldState& State, const FHtnKeyTable& Keys, FName Key, const FHtnWorldValue& Value);
} // namespace UE::HtnGraph::Private
