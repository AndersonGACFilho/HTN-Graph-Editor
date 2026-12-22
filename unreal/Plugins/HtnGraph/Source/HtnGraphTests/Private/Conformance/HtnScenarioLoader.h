#pragma once

#include "Containers/Array.h"
#include "Containers/UnrealString.h"
#include "Conformance/HtnScenario.h"
#include "Templates/ValueOrError.h"

/** Error of a malformed fixture: file, JSON path and problem. */
struct FHtnScenarioFormatError
{
	FString FileName;
	FString JsonPath;
	FString Problem;

	/** "<fileName>: <jsonPath>: <problem>", or only the problem when there is no file (missing folder). */
	FString ToString() const;
};

/** Finds the fixtures folder and loads scenarios. */
struct FHtnScenarioLoader
{
	/** Absolute path of <repository>/conformance/fixtures. */
	static FString GetFixturesDirectory();

	/** Loads every *.json of the folder, ordered by file name (ordinal). */
	static TValueOrError<TArray<FHtnScenario>, FHtnScenarioFormatError> LoadAll();

	/** Test-only overload: loads every *.json of Directory, ordered by file name (ordinal). */
	static TValueOrError<TArray<FHtnScenario>, FHtnScenarioFormatError> LoadAll(const FString& Directory);

	/** Parses one scenario; FileName is used for the id check and error messages. */
	static TValueOrError<FHtnScenario, FHtnScenarioFormatError> Parse(const FString& JsonText, const FString& FileName);
};
