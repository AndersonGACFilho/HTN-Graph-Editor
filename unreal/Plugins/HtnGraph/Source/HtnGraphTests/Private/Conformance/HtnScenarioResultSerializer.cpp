#include "Conformance/HtnScenarioResultSerializer.h"

#include "Algo/StableSort.h"
#include "Dom/JsonObject.h"
#include "Math/UnrealMathUtility.h"
#include "Misc/CString.h"

#include <cmath>

namespace UE::HtnGraph::Private::ScenarioSerializer
{
	/**
	 * One priority list orders the keys of every object kind of a result as the C# classes declare them:
	 * result, decomposition, plan stats, cost, tick, violation, plan returns, method return, replan, abort.
	 */
	constexpr const TCHAR* KeyOrder[] = {
	    TEXT("kind"), TEXT("planIndex"), TEXT("replanTarget"), TEXT("method"), TEXT("value"), TEXT("steps"),
	    TEXT("duration"), TEXT("complete"), TEXT("compound"), TEXT("start"), TEXT("end"), TEXT("depth"),
	    TEXT("candidates"), TEXT("failed"), TEXT("failedConditions"), TEXT("ticks"), TEXT("succeeded"), TEXT("plans"),
	    TEXT("planStats"), TEXT("cost"), TEXT("ticksLog"), TEXT("reason"), TEXT("returns"), TEXT("plansBuilt"),
	    TEXT("replans"), TEXT("feasible"), TEXT("tried"), TEXT("backtracks"), TEXT("maxDepth"), TEXT("decisions"),
	    TEXT("aborts"), TEXT("tick"), TEXT("trigger"), TEXT("scope"), TEXT("targetCompound"), TEXT("levelsClimbed"),
	    TEXT("excludedMethods"), TEXT("spliceStart"), TEXT("discarded"), TEXT("inserted"), TEXT("task"), TEXT("status"),
	    TEXT("replanned"), TEXT("planned"), TEXT("remaining"), TEXT("violation")};

	constexpr double RoundScale = 1e6;
	constexpr double RoundLimit = 1e16;

	int32 KeyRank(const FString& Key)
	{
		for (int32 Index = 0; Index < UE_ARRAY_COUNT(KeyOrder); ++Index)
		{
			if (Key.Equals(KeyOrder[Index], ESearchCase::CaseSensitive))
			{
				return Index;
			}
		}
		return UE_ARRAY_COUNT(KeyOrder);
	}

	/** Members typed double in the C# classes (ExpectedMethodReturn.Value and Duration). */
	bool IsFloatKey(const FString& Key)
	{
		return Key.Equals(TEXT("value"), ESearchCase::CaseSensitive) || Key.Equals(TEXT("duration"), ESearchCase::CaseSensitive);
	}

	/** Math.Round(Value, 6, MidpointRounding.ToEven): scale, round half to even, unscale. */
	double RoundToSixDecimals(double Value)
	{
		if (FMath::Abs(Value) >= RoundLimit)
		{
			return Value;
		}
		const double Scaled = Value * RoundScale;
		const double Floor = FMath::FloorToDouble(Scaled);
		const double Fraction = Scaled - Floor;
		double Rounded = Floor;
		if (Fraction > 0.5 || (Fraction == 0.5 && FMath::Fmod(Floor, 2.0) != 0.0))
		{
			Rounded = Floor + 1.0;
		}
		return Rounded / RoundScale;
	}

	/** Shortest round-trip form in the invariant culture, as .NET's "R" format, then ".0" when integral. */
	FString FormatDouble(double Value)
	{
		if (FMath::IsNaN(Value))
		{
			return TEXT("\"NaN\"");
		}
		if (!FMath::IsFinite(Value))
		{
			return Value > 0.0 ? TEXT("\"Infinity\"") : TEXT("\"-Infinity\"");
		}
		const bool bNegative = std::signbit(Value);
		const double Magnitude = FMath::Abs(Value);
		FString Digits = TEXT("0");
		int32 Exponent = 0;
		if (Magnitude != 0.0)
		{
			ANSICHAR Buffer[64];
			for (int32 Precision = 1; Precision <= 17; ++Precision)
			{
				FCStringAnsi::Snprintf(Buffer, UE_ARRAY_COUNT(Buffer), "%.*e", Precision - 1, Magnitude);
				if (FCStringAnsi::Atod(Buffer) == Magnitude)
				{
					break;
				}
			}
			const FString Scientific(Buffer);
			int32 ExponentAt = INDEX_NONE;
			Scientific.FindChar(TEXT('e'), ExponentAt);
			Digits = Scientific.Left(ExponentAt).Replace(TEXT("."), TEXT(""));
			while (Digits.Len() > 1 && Digits.EndsWith(TEXT("0")))
			{
				Digits.LeftChopInline(1);
			}
			Exponent = FCString::Atoi(*Scientific.Mid(ExponentAt + 1));
		}

		FString Text = bNegative ? TEXT("-") : TEXT("");
		if (Exponent >= 15 || Exponent < -5)
		{
			Text += Digits.Left(1);
			if (Digits.Len() > 1)
			{
				Text += TEXT(".") + Digits.Mid(1);
			}
			Text += FString::Printf(TEXT("E%s%02d"), Exponent < 0 ? TEXT("-") : TEXT("+"), FMath::Abs(Exponent));
			return Text;
		}
		if (Exponent < 0)
		{
			Text += TEXT("0.") + FString::ChrN(-Exponent - 1, TEXT('0')) + Digits;
			return Text;
		}
		if (Digits.Len() <= Exponent + 1)
		{
			Text += Digits + FString::ChrN(Exponent + 1 - Digits.Len(), TEXT('0')) + TEXT(".0");
			return Text;
		}
		Text += Digits.Left(Exponent + 1) + TEXT(".") + Digits.Mid(Exponent + 1);
		return Text;
	}

	bool IsIntegerLiteral(const FString& Literal)
	{
		if (Literal.IsEmpty())
		{
			return false;
		}
		for (const TCHAR Char : Literal)
		{
			if (Char == TEXT('.') || Char == TEXT('e') || Char == TEXT('E'))
			{
				return false;
			}
		}
		return true;
	}

	FString FormatNumber(const FJsonValue& Value, bool bFloatKey)
	{
		double Number = 0.0;
		Value.TryGetNumber(Number);
		FString Literal;
		const bool bHasLiteral = Value.PreferStringRepresentation() && Value.TryGetString(Literal);
		if (bFloatKey)
		{
			return FormatDouble(RoundToSixDecimals(Number));
		}
		if (bHasLiteral && IsIntegerLiteral(Literal))
		{
			// JSON integer literals are canonical except "-0", which Newtonsoft writes as 0.
			return Literal == TEXT("-0") ? FString(TEXT("0")) : Literal;
		}
		if (!bHasLiteral && FMath::IsFinite(Number) && Number == FMath::FloorToDouble(Number) && FMath::Abs(Number) < 9.2e18)
		{
			return FString::Printf(TEXT("%lld"), static_cast<int64>(Number));
		}
		return FormatDouble(RoundToSixDecimals(Number));
	}

	/** Escapes a string as Newtonsoft's default StringEscapeHandling does. */
	FString Quote(const FString& Text)
	{
		FString Quoted = TEXT("\"");
		for (const TCHAR Char : Text)
		{
			switch (Char)
			{
			case TEXT('"'):
				Quoted += TEXT("\\\"");
				break;
			case TEXT('\\'):
				Quoted += TEXT("\\\\");
				break;
			case TEXT('\n'):
				Quoted += TEXT("\\n");
				break;
			case TEXT('\r'):
				Quoted += TEXT("\\r");
				break;
			case TEXT('\t'):
				Quoted += TEXT("\\t");
				break;
			case TEXT('\f'):
				Quoted += TEXT("\\f");
				break;
			case TEXT('\b'):
				Quoted += TEXT("\\b");
				break;
			default:
				if (Char < 0x20 || Char == 0x0085 || Char == 0x2028 || Char == 0x2029)
				{
					Quoted += FString::Printf(TEXT("\\u%04x"), static_cast<uint32>(Char));
				}
				else
				{
					Quoted.AppendChar(Char);
				}
				break;
			}
		}
		Quoted += TEXT("\"");
		return Quoted;
	}

	void Indent(FString& Out, int32 Depth)
	{
		Out += FString::ChrN(Depth * 2, TEXT(' '));
	}

	void Write(FString& Out, const TSharedPtr<FJsonValue>& Value, int32 Depth, bool bFloatKey)
	{
		if (!Value.IsValid())
		{
			Out += TEXT("null");
			return;
		}
		switch (Value->Type)
		{
		case EJson::String:
			Out += Quote(Value->AsString());
			return;
		case EJson::Boolean:
			Out += Value->AsBool() ? TEXT("true") : TEXT("false");
			return;
		case EJson::Number:
			Out += FormatNumber(*Value, bFloatKey);
			return;
		case EJson::Array:
		{
			const TArray<TSharedPtr<FJsonValue>>& Items = Value->AsArray();
			if (Items.IsEmpty())
			{
				Out += TEXT("[]");
				return;
			}
			Out += TEXT("[\n");
			for (int32 Index = 0; Index < Items.Num(); ++Index)
			{
				Indent(Out, Depth + 1);
				Write(Out, Items[Index], Depth + 1, false);
				Out += Index + 1 < Items.Num() ? TEXT(",\n") : TEXT("\n");
			}
			Indent(Out, Depth);
			Out += TEXT("]");
			return;
		}
		case EJson::Object:
		{
			const TSharedPtr<FJsonObject>& Object = Value->AsObject();
			TArray<TPair<FString, TSharedPtr<FJsonValue>>> Members;
			for (const auto& Member : Object->Values)
			{
				Members.Emplace(FString(*Member.Key), Member.Value);
			}
			if (Members.IsEmpty())
			{
				Out += TEXT("{}");
				return;
			}
			Algo::StableSort(Members, [](const TPair<FString, TSharedPtr<FJsonValue>>& A, const TPair<FString, TSharedPtr<FJsonValue>>& B)
			{
				const int32 RankA = KeyRank(A.Key);
				const int32 RankB = KeyRank(B.Key);
				return RankA != RankB ? RankA < RankB : A.Key.Compare(B.Key, ESearchCase::CaseSensitive) < 0;
			});
			Out += TEXT("{\n");
			for (int32 Index = 0; Index < Members.Num(); ++Index)
			{
				Indent(Out, Depth + 1);
				Out += Quote(Members[Index].Key) + TEXT(": ");
				Write(Out, Members[Index].Value, Depth + 1, IsFloatKey(Members[Index].Key));
				Out += Index + 1 < Members.Num() ? TEXT(",\n") : TEXT("\n");
			}
			Indent(Out, Depth);
			Out += TEXT("}");
			return;
		}
		default:
			Out += TEXT("null");
			return;
		}
	}
} // namespace UE::HtnGraph::Private::ScenarioSerializer

FString FHtnScenarioResultSerializer::Serialize(const TSharedPtr<FJsonValue>& ResultPart)
{
	FString Text;
	UE::HtnGraph::Private::ScenarioSerializer::Write(Text, ResultPart, 0, false);
	return Text;
}
