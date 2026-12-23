#pragma once

#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Effects/HtnEffectType.h"
#include "Templates/Function.h"
#include "UObject/NameTypes.h"

class FHtnNativeConditionListBuilder;
class FHtnNativeDomainBuilder;
class FHtnNativeEffectListBuilder;
class FHtnNativeMethodBuilder;

/** Declares the action, preconditions and effects of one primitive (C# PrimitiveBuilder). */
class HTNGRAPHCORE_API FHtnNativePrimitiveBuilder
{
public:
	/** Binds the action by its stable ID (C# Do); a second one is kept as an InvalidOperation error. */
	FHtnNativePrimitiveBuilder& Do(FName ActionId);
	/** Adds a precondition by constraint name, resolved when building. */
	FHtnNativePrimitiveBuilder& Condition(const FString& ConstraintName);
	/** Defines a named constraint inline, registers it and adds it as a precondition. */
	FHtnNativePrimitiveBuilder& Condition(const FString& Name, TFunctionRef<void(FHtnNativeConditionListBuilder&)> Define);
	/** Adds an effect set by name, resolved when building. */
	FHtnNativePrimitiveBuilder& Effect(const FString& EffectSetName);
	/** Defines a named effect set inline, registers it and adds it. */
	FHtnNativePrimitiveBuilder& Effect(const FString& Name, EHtnEffectType Type, TFunctionRef<void(FHtnNativeEffectListBuilder&)> Define);
	/** Returns to the method builder. */
	FHtnNativeMethodBuilder End();
	/** Declaration index of the primitive (INDEX_NONE after a failed declaration). */
	int32 GetIndex() const { return Index; }

private:
	friend class FHtnNativeMethodBuilder;
	FHtnNativePrimitiveBuilder(FHtnNativeDomainBuilder& InOwner, int32 InCompound, int32 InMethod, int32 InIndex)
	    : Owner(&InOwner), Compound(InCompound), Method(InMethod), Index(InIndex) {}

	FHtnNativeDomainBuilder* Owner;
	int32 Compound;
	int32 Method;
	int32 Index;
};
