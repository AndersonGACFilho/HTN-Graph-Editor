#pragma once

#include "CoreTypes.h"
#include "Events/HtnEvent.h"
#include "Execution/HtnSharedFact.h"
#include "Templates/PimplPtr.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

namespace UE::HtnGraph::Private
{
	struct FExecutionAccess;
}

/**
 * Per-world channel of shared facts (C# SharedFactChannel), over the native core's channel; never static. Raising
 * writes the fact into every listening agent's blackboard (FHtnAgent::ListenTo) unless filtered out or already
 * strictly equal, then calls the OnFactRaised handlers; it never plans or ticks. Not copyable.
 */
class HTNGRAPHCORE_API FHtnSharedFactChannel
{
public:
	/** A channel with no listener. */
	FHtnSharedFactChannel();
	FHtnSharedFactChannel(const FHtnSharedFactChannel&) = delete;
	FHtnSharedFactChannel& operator=(const FHtnSharedFactChannel&) = delete;
	/** Listening agents may outlive the channel; their later StopListening does nothing. */
	~FHtnSharedFactChannel();

	/** Raised for each fact, after the listening agents received it. */
	THtnEvent<FHtnSharedFact>& OnFactRaised();
	/** Publishes Key = Value (Key not NAME_None, checkf otherwise). */
	void Raise(FName Key, const FHtnWorldValue& Value);
	/** Publishes Fact (its key not NAME_None, checkf otherwise). */
	void Raise(const FHtnSharedFact& Fact);

private:
	friend struct UE::HtnGraph::Private::FExecutionAccess;
	struct FImpl;

	TPimplPtr<FImpl> Impl;
};
