#pragma once

#include "CoreTypes.h"

/** Status an action returns from one tick (C# TaskStatus); the values equal the native core's. */
enum class EHtnTaskStatus : uint8
{
	/** Still in progress; tick again next agent tick. */
	Running,
	/** Finished successfully. */
	Success,
	/** Finished without achieving its purpose. */
	Failure,
};

/** "Running", "Success" or "Failure" (C# TaskStatus.ToString()). */
HTNGRAPHCORE_API const TCHAR* LexToString(EHtnTaskStatus Status);
