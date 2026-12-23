#pragma once

#include "CoreTypes.h"

/** Severity of a log line (C# HtnLogLevel). */
enum class EHtnLogLevel : uint8
{
	/** Planner trace and per-tick task statuses. */
	Debug,
	/** Replans, plans, failures, aborts and goal stops. */
	Info,
	/** Empty plans, unplanned roots, depth limits and stops without a goal. */
	Warning,
	/** Errors. */
	Error,
};
