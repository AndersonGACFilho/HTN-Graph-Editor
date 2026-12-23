#include "Diagnostics/HtnNullLogger.h"

bool FHtnNullLogger::IsEnabled(const EHtnLogLevel) const
{
	return false;
}

void FHtnNullLogger::Log(const EHtnLogLevel, const FString&)
{
}
