#include "Conformance/HtnScenarioLoader.h"
#include "Conformance/HtnScenarioResultSerializer.h"
#include "Dom/JsonObject.h"
#include "Dom/JsonValue.h"
#include "Misc/AutomationTest.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"

BEGIN_DEFINE_SPEC(FHtnScenarioResultSerializerSpec, "HtnGraph.Conformance.Serializer", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** Serializes an object with one field. */
static FString SerializeField(const FString& Name, const TSharedPtr<FJsonValue>& Value)
{
	const TSharedRef<FJsonObject> Object = MakeShared<FJsonObject>();
	Object->SetField(Name, Value);
	return FHtnScenarioResultSerializer::Serialize(MakeShared<FJsonValueObject>(Object));
}

/** Reads a text file; adds an error and returns an empty string when it cannot be read. */
FString ReadText(const FString& Path)
{
	FString Text;
	if (!FFileHelper::LoadFileToString(Text, *Path))
	{
		AddError(FString::Printf(TEXT("Cannot read '%s'"), *Path));
	}
	return Text;
}

END_DEFINE_SPEC(FHtnScenarioResultSerializerSpec)

void FHtnScenarioResultSerializerSpec::Define()
{
	It(TEXT("Serialize_Float_RoundsToSixDecimals"), [this]()
	{
		TestEqual(TEXT("Text"), SerializeField(TEXT("value"), MakeShared<FJsonValueNumber>(0.1234567)), FString(TEXT("{\n  \"value\": 0.123457\n}")));
	});

	It(TEXT("Serialize_HalfwayValue_RoundsToEven"), [this]()
	{
		// 0.0078125 is exact in binary; scaled by 1e6 it is 7812.5, which rounds to the even 7812.
		TestEqual(TEXT("Text"), SerializeField(TEXT("value"), MakeShared<FJsonValueNumber>(0.0078125)), FString(TEXT("{\n  \"value\": 0.007812\n}")));
	});

	It(TEXT("Serialize_IntegralFloat_KeepsPointZero"), [this]()
	{
		TestEqual(TEXT("Text"), SerializeField(TEXT("duration"), MakeShared<FJsonValueNumber>(1.0)), FString(TEXT("{\n  \"duration\": 1.0\n}")));
	});

	It(TEXT("Serialize_NullField_IsWritten"), [this]()
	{
		TestEqual(TEXT("Text"), SerializeField(TEXT("violation"), MakeShared<FJsonValueNull>()), FString(TEXT("{\n  \"violation\": null\n}")));
	});

	It(TEXT("Serialize_FormatExampleExpected_MatchesUnityText"), [this]()
	{
		const FString Fixture = ReadText(FPaths::Combine(FHtnScenarioLoader::GetFixturesDirectory(), TEXT("00-format-example.json")));
		const FString UnityText = ReadText(FPaths::Combine(FPaths::ProjectPluginsDir(), TEXT("HtnGraph/Source/HtnGraphTests/Private/Conformance/Data/format-example-expected.unity.txt")));
		TValueOrError<FHtnScenario, FHtnScenarioFormatError> Scenario = FHtnScenarioLoader::Parse(Fixture, TEXT("00-format-example.json"));
		const FString Actual = Scenario.HasError() ? Scenario.GetError().ToString() : FHtnScenarioResultSerializer::Serialize(MakeShared<FJsonValueObject>(Scenario.GetValue().Expected));
		TestEqual(TEXT("Serialized expected of 00-format-example"), Actual, UnityText);
	});
}
