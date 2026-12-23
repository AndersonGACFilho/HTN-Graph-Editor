#pragma once

#include "CoreTypes.h"

/** Whether this instance may plan and execute for its NPC (C# IAuthority); read once per tick and by the planning queue. */
class IHtnAuthority
{
public:
	virtual ~IHtnAuthority() = default;

	/** True when this instance plans and executes for the NPC. */
	virtual bool HasAuthority() const = 0;
};

/** Authority of a game without networking: always true. Stateless; one instance per agent, no static instance. */
class HTNGRAPHCORE_API FHtnLocalAuthority final : public IHtnAuthority
{
public:
	/** Always true. */
	virtual bool HasAuthority() const override;
};
