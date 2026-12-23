#include "Diagnostics/HtnLogFormat.h"

#include "Native/HtnNativeDomain.h"

FString FHtnLogFormat::Conditions(const FHtnNativeDomain& Domain, const TConstArrayView<FHtnNativeUnsatisfiedCondition> Failed)
{
	FString Text = TEXT("[");
	for (int32 Index = 0; Index < Failed.Num(); ++Index)
	{
		const FHtnNativeUnsatisfiedCondition& Entry = Failed[Index];
		if (Index > 0)
		{
			Text += TEXT(", ");
		}
		if (Entry.IsOpaque() || !Domain.GetConstraints().IsValidIndex(Entry.Constraint) || !Domain.GetConstraints()[Entry.Constraint].Conditions.IsValidIndex(Entry.Condition))
		{
			Text += Entry.Text;
		}
		else
		{
			Text += Domain.GetConstraints()[Entry.Constraint].Conditions[Entry.Condition].Text;
		}
	}
	Text += TEXT("]");
	return Text;
}

FString FHtnLogFormat::Ids(const TConstArrayView<FName> Ids)
{
	FString Text = TEXT("[");
	for (int32 Index = 0; Index < Ids.Num(); ++Index)
	{
		if (Index > 0)
		{
			Text += TEXT(", ");
		}
		Text += Ids[Index].ToString();
	}
	Text += TEXT("]");
	return Text;
}
