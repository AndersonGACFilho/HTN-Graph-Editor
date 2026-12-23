#pragma once

#include "Native/HtnNativeAccess.h"

namespace UE::HtnGraph::Private
{
	/** The core value of a literal: a String's text is interned in the domain being built. */
	inline htn::Value Literal(FHtnNativeDomainBuilder& Owner, const FHtnWorldValue& Value)
	{
		if (Value.GetKind() != EHtnWorldValueKind::String)
		{
			return ToNative(Value);
		}
		return FNativeAccess::Impl(Owner).Builder.text(ToUtf8(FStringView(Value.AsString())));
	}

	/** The core form of an optional literal. */
	inline std::optional<htn::Value> Literal(FHtnNativeDomainBuilder& Owner, const TOptional<FHtnWorldValue>& Value)
	{
		return Value.IsSet() ? std::optional<htn::Value>(Literal(Owner, Value.GetValue())) : std::nullopt;
	}
} // namespace UE::HtnGraph::Private
