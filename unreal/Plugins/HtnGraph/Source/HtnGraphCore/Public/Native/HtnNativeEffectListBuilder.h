#pragma once

#include "CoreTypes.h"
#include "Effects/HtnEffectOperator.h"
#include "Misc/Optional.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

class FHtnNativeDomainBuilder;

namespace htn
{
	class EffectListBuilder;
}

namespace UE::HtnGraph::Private
{
	struct FNativeAccess;
}

/**
 * Builds the effect list of an inline effect set (C# EffectListBuilder), one method per operator.
 * Arithmetic on a missing key starts from Default when given. The first invalid effect is kept and
 * returned by the domain builder; later calls are ignored.
 */
class HTNGRAPHCORE_API FHtnNativeEffectListBuilder
{
public:
	/** Adds Key = Value. */
	FHtnNativeEffectListBuilder& Set(FName Key, const FHtnWorldValue& Value);
	/** Adds Key + Value. */
	FHtnNativeEffectListBuilder& Add(FName Key, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default = {});
	/** Adds Key - Value. */
	FHtnNativeEffectListBuilder& Subtract(FName Key, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default = {});
	/** Adds Key * Value. */
	FHtnNativeEffectListBuilder& Multiply(FName Key, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default = {});
	/** Adds Key / Value. */
	FHtnNativeEffectListBuilder& Divide(FName Key, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default = {});
	/** Adds Key % Value. */
	FHtnNativeEffectListBuilder& Modulo(FName Key, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default = {});
	/** Adds Key ** Value. */
	FHtnNativeEffectListBuilder& Power(FName Key, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default = {});
	/** Adds Key // Value. */
	FHtnNativeEffectListBuilder& FloorDivide(FName Key, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default = {});
	/** Adds not Key (C# Not). */
	FHtnNativeEffectListBuilder& Not(FName Key, const TOptional<FHtnWorldValue>& Default = {});
	/** Adds Key Op Value. */
	FHtnNativeEffectListBuilder& AddEffect(FName Key, EHtnEffectOperator Op, const FHtnWorldValue& Value, const TOptional<FHtnWorldValue>& Default = {});

private:
	friend struct UE::HtnGraph::Private::FNativeAccess;
	FHtnNativeEffectListBuilder(htn::EffectListBuilder& InEffects, FHtnNativeDomainBuilder& InOwner)
	    : Effects(&InEffects), Owner(&InOwner) {}

	htn::EffectListBuilder* Effects;
	FHtnNativeDomainBuilder* Owner;
};
