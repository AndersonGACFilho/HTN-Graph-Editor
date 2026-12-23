#pragma once

#include "Containers/UnrealString.h"
#include "CoreTypes.h"
#include "Diagnostics/HtnLogLevel.h"

/** Sink for log lines produced by the plugin (C# IHtnLogger). */
class IHtnLogger
{
public:
	virtual ~IHtnLogger() = default;

	/** Whether lines of Level are written; checked before formatting. */
	virtual bool IsEnabled(EHtnLogLevel Level) const = 0;
	/** Writes one line. */
	virtual void Log(EHtnLogLevel Level, const FString& Message) = 0;
};
