#pragma once

#include "CoreTypes.h"
#include "HtnError.h"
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
 * Write access to a native world state handed to free-logic effect sets: writes go through the state's
 * only write path, so an open trial undoes them. Valid only during the call that received it.
 */
class HTNGRAPHCORE_API FHtnNativeWorldStateWriter
{
public:
	/** Writes the value of a present key to OutValue; false when the key is missing. */
	bool TryGet(FName Key, FHtnWorldValue& OutValue) const;
	/** Writes Value at Key; InvalidArgument when Key is not a key of the domain. */
	FHtnVoidResult Set(FName Key, const FHtnWorldValue& Value);

private:
	friend struct UE::HtnGraph::Private::FNativeAccess;
	FHtnNativeWorldStateWriter(htn::WorldState& InState, const FHtnKeyTable& InKeys)
	    : State(&InState), Keys(&InKeys) {}

	htn::WorldState* State;
	const FHtnKeyTable* Keys;
};

/**
 * Free logic of an effect set: true when it applied. Returning false aborts the call that applied it
 * with a Callback error (no exceptions exist); it must not open or close trials.
 */
using FHtnNativeEffectFunction = TFunction<bool(FHtnNativeWorldStateWriter&)>;
