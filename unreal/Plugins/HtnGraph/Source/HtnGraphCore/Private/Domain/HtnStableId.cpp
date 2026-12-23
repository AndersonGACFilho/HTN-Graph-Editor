#include "Domain/HtnStableId.h"

#include "Native/HtnNativeAccess.h"

#include <string>

bool FHtnStableId::IsValidSegment(const FStringView Text)
{
	return htn::StableId::is_valid_segment(UE::HtnGraph::Private::ToUtf8(Text));
}

bool FHtnStableId::IsValidTaskId(const FStringView Text)
{
	return htn::StableId::is_valid_task_id(UE::HtnGraph::Private::ToUtf8(Text));
}

bool FHtnStableId::IsValidMethodId(const FStringView Text)
{
	return htn::StableId::is_valid_method_id(UE::HtnGraph::Private::ToUtf8(Text));
}

THtnResult<FName> FHtnStableId::FromName(const FStringView Name)
{
	using namespace UE::HtnGraph::Private;
	std::string Id;
	htn::ErrorInfo Error;
	if (htn::StableId::from_name(ToUtf8(Name), Id, Error) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(Error, nullptr, nullptr));
	}
	return MakeValue(NameFromUtf8(Id));
}

THtnResult<FName> FHtnStableId::Qualify(const FName Prefix, const FName Id)
{
	using namespace UE::HtnGraph::Private;
	std::string Qualified;
	htn::ErrorInfo Error;
	if (htn::StableId::qualify(ToUtf8(Prefix), ToUtf8(Id), Qualified, Error) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(Error, nullptr, nullptr));
	}
	return MakeValue(NameFromUtf8(Qualified));
}
