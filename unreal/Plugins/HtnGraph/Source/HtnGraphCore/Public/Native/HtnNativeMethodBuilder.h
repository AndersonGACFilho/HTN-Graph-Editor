#pragma once

#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Native/HtnNativePrimitiveBuilder.h"
#include "Templates/Function.h"
#include "UObject/NameTypes.h"

class FHtnNativeCompoundBuilder;
class FHtnNativeConditionListBuilder;
class FHtnNativeDomainBuilder;

/** Declares the conditions and ordered subtasks of one method (C# MethodBuilder). */
class HTNGRAPHCORE_API FHtnNativeMethodBuilder
{
public:
	/** Adds a precondition by constraint name, resolved when building. */
	FHtnNativeMethodBuilder& Condition(const FString& ConstraintName);
	/** Defines a named constraint inline, registers it and adds it as a precondition. */
	FHtnNativeMethodBuilder& Condition(const FString& Name, TFunctionRef<void(FHtnNativeConditionListBuilder&)> Define);
	/** Adds an invariant by constraint name, resolved when building. */
	FHtnNativeMethodBuilder& Invariant(const FString& ConstraintName);
	/** Defines a named constraint inline, registers it and adds it as an invariant. */
	FHtnNativeMethodBuilder& Invariant(const FString& Name, TFunctionRef<void(FHtnNativeConditionListBuilder&)> Define);
	/** Declares a new primitive as the next subtask (C# Action); Id defaults to the ID derived from Name. */
	FHtnNativePrimitiveBuilder Action(const FString& Name, FName Id = NAME_None);
	/** Adds a primitive declared elsewhere in the builder or included, by name or ID. */
	FHtnNativeMethodBuilder& UsePrimitive(const FString& NameOrId);
	/** Adds a call to a compound by name or ID. */
	FHtnNativeMethodBuilder& Call(const FString& CompoundNameOrId);
	/** Returns to the compound builder. */
	FHtnNativeCompoundBuilder End();
	/** Declaration index of the method (INDEX_NONE after a failed declaration). */
	int32 GetIndex() const { return Index; }

private:
	friend class FHtnNativeCompoundBuilder;
	friend class FHtnNativePrimitiveBuilder;
	FHtnNativeMethodBuilder(FHtnNativeDomainBuilder& InOwner, int32 InCompound, int32 InIndex)
	    : Owner(&InOwner), Compound(InCompound), Index(InIndex) {}

	FHtnNativeMethodBuilder& AddConstraint(const FString& Name, TFunctionRef<void(FHtnNativeConditionListBuilder&)> Define, bool bInvariant);

	FHtnNativeDomainBuilder* Owner;
	int32 Compound;
	int32 Index;
};
