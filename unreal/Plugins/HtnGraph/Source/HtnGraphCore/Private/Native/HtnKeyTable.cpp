#include "Native/HtnKeyTable.h"

int32 FHtnKeyTable::Find(const FName Name) const
{
	const int32* Id = Ids.Find(Name);
	return Id != nullptr ? *Id : INDEX_NONE;
}

FName FHtnKeyTable::GetName(const int32 Id) const
{
	return Names.IsValidIndex(Id) ? Names[Id] : NAME_None;
}

void FHtnKeyTable::Add(const FName Name, const int32 Id)
{
	checkf(!Name.IsNone(), TEXT("A world state key must not be NAME_None."));
	checkf(Id >= 0, TEXT("A key id must not be negative."));
	if (Id >= Names.Num())
	{
		Names.SetNum(Id + 1);
	}
	Names[Id] = Name;
	if (Ids.Contains(Name))
	{
		NoteSpelling(Name);
		return;
	}
	Ids.Add(Name, Id);
}

void FHtnKeyTable::NoteSpelling(const FName Name)
{
#if WITH_CASE_PRESERVING_NAME
	const int32* Id = Ids.Find(Name);
	if (Id == nullptr)
	{
		return;
	}
	const FName First = Names[*Id];
	if (Name.IsEqual(First, ENameCase::CaseSensitive))
	{
		return;
	}
	for (const TPair<FName, FName>& Pair : CaseCollisions)
	{
		if (Pair.Key.IsEqual(First, ENameCase::CaseSensitive) && Pair.Value.IsEqual(Name, ENameCase::CaseSensitive))
		{
			return;
		}
	}
	CaseCollisions.Emplace(First, Name);
#endif
}
