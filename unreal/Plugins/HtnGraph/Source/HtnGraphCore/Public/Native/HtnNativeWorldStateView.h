#pragma once

#include "CoreTypes.h"
#include "Templates/Function.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

class FHtnKeyTable;

namespace htn
{
	class WorldState;
}

namespace UE::HtnGraph::Private
{
	struct FNativeAccess;
}

/**
 * Read-only view of a native world state handed to free-logic constraints: the planner's simulated
 * state or the evaluated state. Valid only during the call that received it.
 */
class HTNGRAPHCORE_API FHtnNativeWorldStateView
{
public:
	/** Whether Key has a value. */
	bool Contains(FName Key) const;
	/** Writes the value of a present key to OutValue; false when the key is missing or not a key of the domain. */
	bool TryGet(FName Key, FHtnWorldValue& OutValue) const;
	/** Whether Key holds the Bool Expected (false when missing or of another kind). */
	bool IsBool(FName Key, bool bExpected) const;
	/** Number of keys present. */
	int32 Num() const;

private:
	friend struct UE::HtnGraph::Private::FNativeAccess;
	FHtnNativeWorldStateView(const htn::WorldState& InState, const FHtnKeyTable& InKeys)
	    : State(&InState), Keys(&InKeys) {}

	const htn::WorldState* State;
	const FHtnKeyTable* Keys;
};

/** Free logic of a constraint: true when it holds. It must only read the state; it cannot fail otherwise. */
using FHtnNativeConstraintFunction = TFunction<bool(const FHtnNativeWorldStateView&)>;
