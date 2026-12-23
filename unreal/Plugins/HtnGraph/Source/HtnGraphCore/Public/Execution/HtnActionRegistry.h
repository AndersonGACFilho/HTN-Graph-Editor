#pragma once

#include "Containers/ArrayView.h"
#include "CoreTypes.h"
#include "HtnError.h"
#include "Templates/Function.h"
#include "Templates/PimplPtr.h"
#include "Templates/UniquePtr.h"
#include "UObject/NameTypes.h"

class FHtnAction;

namespace UE::HtnGraph::Private
{
	struct FExecutionAccess;
}

/** Creates a new instance of an action; must return a valid instance (checkf). */
using FHtnActionFactory = TFunction<TUniquePtr<FHtnAction>()>;

/**
 * Maps action IDs to factories (C# ActionRegistry), over the native core's registry: IDs match IdPattern, are unique
 * and keep their registration order. Filled once, then shared read-only by every agent (TSharedRef<const ...>); not
 * thread-safe for writes. Agents keep a pool of instances per ID (four idle instances at most).
 */
class HTNGRAPHCORE_API FHtnActionRegistry
{
public:
	/** Pattern every action ID must match (C# ActionRegistry.IdPattern). */
	static constexpr const TCHAR* IdPattern = TEXT("^[a-z][a-z0-9_]*(\\.[a-z][a-z0-9_]*)+$");

	/** An empty registry. */
	FHtnActionRegistry();
	FHtnActionRegistry(const FHtnActionRegistry&) = delete;
	FHtnActionRegistry& operator=(const FHtnActionRegistry&) = delete;
	~FHtnActionRegistry();

	/**
	 * Registers Factory (bound, checkf otherwise) under ActionId: InvalidArgument (`Action id '<id>' must match <pattern>.`)
	 * for a malformed ID, InvalidOperation (`Action id '<id>' is already registered.`) for a repeated one; nothing is
	 * added on failure.
	 */
	FHtnVoidResult Register(FName ActionId, FHtnActionFactory Factory);
	/** Whether ActionId is registered. */
	bool Contains(FName ActionId) const;
	/** Number of registered IDs. */
	int32 Num() const;
	/** The registered IDs in registration order. */
	TConstArrayView<FName> GetActionIds() const;
	/** A new instance of the action; NotFound (`No action is registered with id '<id>'.`) for an unknown ID. */
	THtnResult<TUniquePtr<FHtnAction>> Create(FName ActionId) const;

private:
	friend struct UE::HtnGraph::Private::FExecutionAccess;
	struct FImpl;

	TPimplPtr<FImpl> Impl;
};
