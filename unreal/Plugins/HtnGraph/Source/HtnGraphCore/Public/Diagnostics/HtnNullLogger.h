#pragma once

#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Diagnostics/HtnLogger.h"

/** Logger that discards everything (C# NullHtnLogger); stateless, one instance per user, no static instance. */
class HTNGRAPHCORE_API FHtnNullLogger final : public IHtnLogger
{
public:
	/** Always false. */
	virtual bool IsEnabled(EHtnLogLevel Level) const override;
	/** Does nothing. */
	virtual void Log(EHtnLogLevel Level, const FString& Message) override;
};
