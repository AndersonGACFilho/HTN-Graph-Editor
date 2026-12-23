#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "Containers/Map.h"
#include "CoreTypes.h"
#include "Templates/Tuple.h"
#include "UObject/NameTypes.h"

/**
 * Maps world state keys between FName and the native core's interned key id, one table per domain.
 * Lookup compares FNames (comparison index and number), so a name already seen is never converted to
 * text. FName compares case-insensitively, so "HasA" and "hasa" are one key (D-U4-1); the spellings
 * that differ only by case are recorded for the key-case-collision validation warning.
 */
class HTNGRAPHCORE_API FHtnKeyTable
{
public:
	/** The id of a key, or INDEX_NONE when the table does not know it. */
	int32 Find(FName Name) const;
	/** The name of a key id, as first registered; NAME_None when the id is out of range. */
	FName GetName(int32 Id) const;
	/** Number of ids (the domain's key count once built). */
	int32 Num() const { return Names.Num(); }

	/**
	 * Registers the name of the core key Id. When an equal FName already has another id (two core keys
	 * differing only by case, as an included domain can bring), the first id keeps the name and the
	 * spellings are recorded.
	 */
	void Add(FName Name, int32 Id);
	/** Records Name's spelling when it differs only by case from the spelling registered for the same key. */
	void NoteSpelling(FName Name);
	/** Pairs of spellings of one key (registered first, other), in order of first appearance. */
	TConstArrayView<TPair<FName, FName>> GetCaseCollisions() const { return CaseCollisions; }

private:
	TMap<FName, int32> Ids;
	TArray<FName> Names;
	TArray<TPair<FName, FName>> CaseCollisions;
};
