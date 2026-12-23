#include "Native/HtnNativeValidationReport.h"

int32 FHtnNativeValidationReport::Num(const EHtnValidationSeverity Severity) const
{
	int32 Count = 0;
	for (const FHtnNativeValidationIssue& Issue : Issues)
	{
		Count += Issue.Severity == Severity ? 1 : 0;
	}
	return Count;
}

TArray<FHtnNativeValidationIssue> FHtnNativeValidationReport::WithCode(const FString& Code) const
{
	return Issues.FilterByPredicate([&Code](const FHtnNativeValidationIssue& Issue)
	{
		return Issue.Code.Equals(Code, ESearchCase::CaseSensitive);
	});
}
