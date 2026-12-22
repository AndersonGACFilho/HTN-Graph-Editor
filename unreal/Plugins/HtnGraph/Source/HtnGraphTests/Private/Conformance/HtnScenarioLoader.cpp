#include "Conformance/HtnScenarioLoader.h"

#include "Algo/StableSort.h"
#include "Conformance/HtnConformanceHarness.h"
#include "Dom/JsonValue.h"
#include "HAL/FileManager.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonTypes.h"

namespace UE::HtnGraph::Private::ScenarioLoader
{
	/** JSON token types as Newtonsoft names them; a number is Integer or Float by its literal text. */
	enum class EScenarioTokenType : uint8
	{
		Object,
		Array,
		String,
		Integer,
		Float,
		Boolean,
		Null
	};

	/** A node of the ordered JSON tree the checks walk; object members keep file order. */
	struct FScenarioJsonNode
	{
		EScenarioTokenType Type = EScenarioTokenType::Null;
		/** String value, or the literal text of a number. */
		FString Text;
		bool bBool = false;
		/** Newtonsoft-style path without the "$" prefix, for example "domain.roots[0]". */
		FString Path;
		/** Member names of an object, in file order. */
		TArray<FString> Names;
		TArray<TSharedRef<FScenarioJsonNode>> Children;

		const FScenarioJsonNode* Find(const FString& Name) const
		{
			for (int32 Index = 0; Index < Names.Num(); ++Index)
			{
				if (Names[Index].Equals(Name, ESearchCase::CaseSensitive))
				{
					return &Children[Index].Get();
				}
			}
			return nullptr;
		}
	};

	using FNode = FScenarioJsonNode;

	constexpr const TCHAR* ConditionOperators[] = {TEXT("="), TEXT("!="), TEXT(">"), TEXT("<"), TEXT(">="), TEXT("<=")};
	constexpr const TCHAR* EffectOperators[] = {TEXT("="), TEXT("+"), TEXT("-"), TEXT("*"), TEXT("/"), TEXT("%"), TEXT("**"), TEXT("//"), TEXT("not")};
	constexpr const TCHAR* ExpectedSources[] = {TEXT("spec"), TEXT("handWritten")};
	constexpr const TCHAR* StrategyKinds[] = {TEXT("depthFirst"), TEXT("declaredHeuristic")};
	constexpr const TCHAR* ActionStatuses[] = {TEXT("running"), TEXT("success"), TEXT("failure")};
	constexpr const TCHAR* EndReasons[] = {TEXT("goal"), TEXT("failure"), TEXT("no_plan"), TEXT("stall"), TEXT("budget")};
	constexpr const TCHAR* Sources[] = {TEXT("spec"), TEXT("guideline")};
	constexpr const TCHAR* ReplanTriggers[] = {TEXT("NoPlan"), TEXT("PlanCompleted"), TEXT("ActionFailed"), TEXT("InfeasibleTask"), TEXT("UnjustifiedMethod"), TEXT("Requested"), TEXT("RootTasksChanged")};
	constexpr const TCHAR* ReplanScopes[] = {TEXT("Partial"), TEXT("Full")};
	constexpr const TCHAR* NotOperator = TEXT("not");
	constexpr const TCHAR* HandWritten = TEXT("handWritten");
	constexpr const TCHAR* Guideline = TEXT("guideline");
	constexpr const TCHAR* DeclaredHeuristic = TEXT("declaredHeuristic");

	template <int32 N>
	bool Contains(const TCHAR* const (&Allowed)[N], const FString& Value)
	{
		for (const TCHAR* Item : Allowed)
		{
			if (Value.Equals(Item, ESearchCase::CaseSensitive))
			{
				return true;
			}
		}
		return false;
	}

	template <int32 N>
	FString JoinAllowed(const TCHAR* const (&Allowed)[N])
	{
		FString Joined;
		for (const TCHAR* Item : Allowed)
		{
			if (!Joined.IsEmpty())
			{
				Joined += TEXT(", ");
			}
			Joined += Item;
		}
		return Joined;
	}

	bool IsLowerOrDigit(TCHAR Char)
	{
		return (Char >= TEXT('a') && Char <= TEXT('z')) || (Char >= TEXT('0') && Char <= TEXT('9'));
	}

	bool IsDigit(TCHAR Char)
	{
		return Char >= TEXT('0') && Char <= TEXT('9');
	}

	/** ^[a-z][a-z0-9_]*$ */
	bool IsTaskId(FStringView Id)
	{
		if (Id.IsEmpty() || Id[0] < TEXT('a') || Id[0] > TEXT('z'))
		{
			return false;
		}
		for (const TCHAR Char : Id)
		{
			if (!IsLowerOrDigit(Char) && Char != TEXT('_'))
			{
				return false;
			}
		}
		return true;
	}

	/** ^[a-z][a-z0-9_]*\.[a-z][a-z0-9_]*$ */
	bool IsMethodId(const FString& Id)
	{
		int32 Dot = INDEX_NONE;
		if (!Id.FindChar(TEXT('.'), Dot))
		{
			return false;
		}
		const FStringView View(Id);
		return IsTaskId(View.Left(Dot)) && IsTaskId(View.Mid(Dot + 1));
	}

	/** ^([0-9]{2}|partial-[0-9]{2})-[a-z0-9]+(-[a-z0-9]+)*$ */
	bool IsScenarioId(const FString& Id)
	{
		FStringView Rest(Id);
		if (Rest.StartsWith(TEXT("partial-"), ESearchCase::CaseSensitive))
		{
			Rest.RightChopInline(8);
		}
		if (Rest.Len() < 4 || !IsDigit(Rest[0]) || !IsDigit(Rest[1]) || Rest[2] != TEXT('-'))
		{
			return false;
		}
		Rest.RightChopInline(3);
		bool bSegmentEmpty = true;
		for (const TCHAR Char : Rest)
		{
			if (Char == TEXT('-'))
			{
				if (bSegmentEmpty)
				{
					return false;
				}
				bSegmentEmpty = true;
			}
			else if (IsLowerOrDigit(Char))
			{
				bSegmentEmpty = false;
			}
			else
			{
				return false;
			}
		}
		return !bSegmentEmpty;
	}

	bool IsNullOrWhiteSpace(const FNode* Node)
	{
		if (Node == nullptr || Node->Type != EScenarioTokenType::String)
		{
			return true;
		}
		for (const TCHAR Char : Node->Text)
		{
			if (!FChar::IsWhitespace(Char))
			{
				return false;
			}
		}
		return true;
	}

	/** Parses a JSON integer literal into int64; false when it does not fit. */
	bool TryParseInt64(const FString& Literal, int64& OutValue)
	{
		const bool bNegative = Literal.StartsWith(TEXT("-"));
		const FString Digits = bNegative ? Literal.Mid(1) : Literal;
		if (Digits.IsEmpty() || Digits.Len() > 19)
		{
			return false;
		}
		if (Digits.Len() == 19)
		{
			const TCHAR* Limit = bNegative ? TEXT("9223372036854775808") : TEXT("9223372036854775807");
			if (FCString::Strcmp(*Digits, Limit) > 0)
			{
				return false;
			}
		}
		OutValue = FCString::Strtoi64(*Literal, nullptr, 10);
		return true;
	}

	/** int.TryParse with NumberStyles.None: digits only, within int32. */
	bool TryParseChangeKey(const FString& Name, int32& OutValue)
	{
		if (Name.IsEmpty())
		{
			return false;
		}
		int64 Value = 0;
		for (const TCHAR Char : Name)
		{
			if (!IsDigit(Char))
			{
				return false;
			}
			Value = Value * 10 + (Char - TEXT('0'));
			if (Value > MAX_int32)
			{
				return false;
			}
		}
		OutValue = static_cast<int32>(Value);
		return true;
	}

	bool NeedsBrackets(const FString& Name)
	{
		for (const TCHAR Char : Name)
		{
			switch (Char)
			{
			case TEXT('.'):
			case TEXT(' '):
			case TEXT('\''):
			case TEXT('/'):
			case TEXT('"'):
			case TEXT('['):
			case TEXT(']'):
			case TEXT('('):
			case TEXT(')'):
			case TEXT('\t'):
			case TEXT('\n'):
			case TEXT('\r'):
			case TEXT('\f'):
			case TEXT('\b'):
			case TEXT('\\'):
			case 0x0085:
			case 0x2028:
			case 0x2029:
				return true;
			default:
				break;
			}
		}
		return false;
	}

	FString EscapeSingleQuoted(const FString& Name)
	{
		FString Escaped;
		for (const TCHAR Char : Name)
		{
			switch (Char)
			{
			case TEXT('\''):
				Escaped += TEXT("\\'");
				break;
			case TEXT('\\'):
				Escaped += TEXT("\\\\");
				break;
			case TEXT('\n'):
				Escaped += TEXT("\\n");
				break;
			case TEXT('\r'):
				Escaped += TEXT("\\r");
				break;
			case TEXT('\t'):
				Escaped += TEXT("\\t");
				break;
			case TEXT('\f'):
				Escaped += TEXT("\\f");
				break;
			case TEXT('\b'):
				Escaped += TEXT("\\b");
				break;
			default:
				Escaped.AppendChar(Char);
				break;
			}
		}
		return Escaped;
	}

	/** Path of a member as JToken.Path writes it. */
	FString MemberPath(const FString& Parent, const FString& Name)
	{
		if (NeedsBrackets(Name))
		{
			return Parent + TEXT("['") + EscapeSingleQuoted(Name) + TEXT("']");
		}
		return Parent.IsEmpty() ? Name : Parent + TEXT(".") + Name;
	}

	FString ItemPath(const FString& Parent, int32 Index)
	{
		return FString::Printf(TEXT("%s[%d]"), *Parent, Index);
	}

	/** "$" plus the token path, as the C# loader's PathOf. */
	FString PathOf(const FString& Path)
	{
		if (Path.IsEmpty())
		{
			return TEXT("$");
		}
		return Path.StartsWith(TEXT("[")) ? TEXT("$") + Path : TEXT("$.") + Path;
	}

	FString PathOf(const FNode& Node)
	{
		return PathOf(Node.Path);
	}

	const TCHAR* Describe(EScenarioTokenType Type)
	{
		switch (Type)
		{
		case EScenarioTokenType::Object:
			return TEXT("an object");
		case EScenarioTokenType::Array:
			return TEXT("an array");
		case EScenarioTokenType::String:
			return TEXT("a string");
		case EScenarioTokenType::Integer:
			return TEXT("an integer");
		case EScenarioTokenType::Float:
			return TEXT("a float");
		case EScenarioTokenType::Boolean:
			return TEXT("a boolean");
		default:
			return TEXT("null");
		}
	}

	bool HasFloatSyntax(const FString& Literal)
	{
		for (const TCHAR Char : Literal)
		{
			if (Char == TEXT('.') || Char == TEXT('e') || Char == TEXT('E'))
			{
				return true;
			}
		}
		return false;
	}

	/** Builds the ordered tree with the engine's pull reader, keeping number literals as text. */
	class FScenarioTreeReader
	{
	public:
		explicit FScenarioTreeReader(const FString& JsonText)
		    : Reader(TJsonReaderFactory<TCHAR>::Create(JsonText))
		{
		}

		/** Reads the whole text; on failure returns nullptr and sets ErrorPath and ErrorProblem. */
		TSharedPtr<FNode> ReadRoot()
		{
			EJsonNotation Notation = EJsonNotation::Error;
			if (!Reader->ReadNext(Notation) || Notation == EJsonNotation::Error)
			{
				return Malformed(FString());
			}
			TSharedPtr<FNode> Root = ReadValue(Notation, FString());
			if (!Root.IsValid())
			{
				return nullptr;
			}
			EJsonNotation After = EJsonNotation::Error;
			if (Reader->ReadNext(After))
			{
				ErrorPath = TEXT("$");
				ErrorProblem = TEXT("malformed JSON: content after the scenario object");
				return nullptr;
			}
			return Root;
		}

		FString ErrorPath;
		FString ErrorProblem;

	private:
		TSharedPtr<FNode> Malformed(const FString& Path)
		{
			ErrorPath = PathOf(Path);
			const FString& Message = Reader->GetErrorMessage();
			ErrorProblem = TEXT("malformed JSON: ") + (Message.IsEmpty() ? FString(TEXT("unexpected end of input")) : Message);
			return nullptr;
		}

		TSharedPtr<FNode> ReadValue(EJsonNotation Notation, const FString& Path)
		{
			TSharedRef<FNode> Node = MakeShared<FNode>();
			Node->Path = Path;
			switch (Notation)
			{
			case EJsonNotation::ObjectStart:
				Node->Type = EScenarioTokenType::Object;
				for (;;)
				{
					EJsonNotation Next = EJsonNotation::Error;
					if (!Reader->ReadNext(Next) || Next == EJsonNotation::Error)
					{
						return Malformed(Path);
					}
					if (Next == EJsonNotation::ObjectEnd)
					{
						break;
					}
					const FString Name = Reader->GetIdentifier();
					const FString ChildPath = MemberPath(Path, Name);
					if (Node->Find(Name) != nullptr)
					{
						ErrorPath = PathOf(ChildPath);
						ErrorProblem = FString::Printf(TEXT("malformed JSON: Property with the name '%s' already exists in the current JSON object."), *Name);
						return nullptr;
					}
					TSharedPtr<FNode> Child = ReadValue(Next, ChildPath);
					if (!Child.IsValid())
					{
						return nullptr;
					}
					Node->Names.Add(Name);
					Node->Children.Add(Child.ToSharedRef());
				}
				break;
			case EJsonNotation::ArrayStart:
				Node->Type = EScenarioTokenType::Array;
				for (;;)
				{
					EJsonNotation Next = EJsonNotation::Error;
					if (!Reader->ReadNext(Next) || Next == EJsonNotation::Error)
					{
						return Malformed(Path);
					}
					if (Next == EJsonNotation::ArrayEnd)
					{
						break;
					}
					TSharedPtr<FNode> Child = ReadValue(Next, ItemPath(Path, Node->Children.Num()));
					if (!Child.IsValid())
					{
						return nullptr;
					}
					Node->Children.Add(Child.ToSharedRef());
				}
				break;
			case EJsonNotation::String:
				Node->Type = EScenarioTokenType::String;
				Node->Text = Reader->GetValueAsString();
				break;
			case EJsonNotation::Number:
				Node->Text = Reader->GetValueAsNumberString();
				Node->Type = HasFloatSyntax(Node->Text) ? EScenarioTokenType::Float : EScenarioTokenType::Integer;
				break;
			case EJsonNotation::Boolean:
				Node->Type = EScenarioTokenType::Boolean;
				Node->bBool = Reader->GetValueAsBoolean();
				break;
			case EJsonNotation::Null:
				Node->Type = EScenarioTokenType::Null;
				break;
			default:
				return Malformed(Path);
			}
			return Node;
		}

		TSharedRef<TJsonReader<TCHAR>> Reader;
	};

	/** Member types of the C# expected-result classes, for the typed deserialization check. */
	enum class EExpectedMemberType : uint8
	{
		String,
		Int,
		Bool,
		Double,
		StringList,
		Object,
		ObjectList,
		ObjectListList
	};

	enum class EExpectedKind : uint8
	{
		Result,
		Decomposition,
		PlanStats,
		Cost,
		Tick,
		Violation,
		PlanReturns,
		MethodReturn,
		Replan,
		Abort
	};

	struct FExpectedMember
	{
		const TCHAR* Name;
		EExpectedMemberType Type;
		EExpectedKind Kind;
	};

	using EM = EExpectedMemberType;
	using EK = EExpectedKind;

	constexpr FExpectedMember ResultMembers[] = {
	    {TEXT("end"), EM::String, EK::Result},
	    {TEXT("ticks"), EM::Int, EK::Result},
	    {TEXT("succeeded"), EM::Bool, EK::Result},
	    {TEXT("plans"), EM::ObjectListList, EK::Decomposition},
	    {TEXT("planStats"), EM::ObjectList, EK::PlanStats},
	    {TEXT("cost"), EM::Object, EK::Cost},
	    {TEXT("ticksLog"), EM::ObjectList, EK::Tick},
	    {TEXT("returns"), EM::ObjectList, EK::PlanReturns},
	    {TEXT("replans"), EM::ObjectList, EK::Replan},
	    {TEXT("aborts"), EM::ObjectList, EK::Abort},
	};
	constexpr FExpectedMember DecompositionMembers[] = {
	    {TEXT("method"), EM::String, EK::Result},
	    {TEXT("compound"), EM::String, EK::Result},
	    {TEXT("start"), EM::Int, EK::Result},
	    {TEXT("end"), EM::Int, EK::Result},
	    {TEXT("depth"), EM::Int, EK::Result},
	    {TEXT("candidates"), EM::StringList, EK::Result},
	    {TEXT("failed"), EM::StringList, EK::Result},
	};
	constexpr FExpectedMember PlanStatsMembers[] = {
	    {TEXT("feasible"), EM::StringList, EK::Result},
	    {TEXT("tried"), EM::StringList, EK::Result},
	    {TEXT("backtracks"), EM::Int, EK::Result},
	    {TEXT("maxDepth"), EM::Int, EK::Result},
	};
	constexpr FExpectedMember CostMembers[] = {
	    {TEXT("plansBuilt"), EM::Int, EK::Result},
	    {TEXT("replans"), EM::Int, EK::Result},
	    {TEXT("feasible"), EM::Int, EK::Result},
	    {TEXT("tried"), EM::Int, EK::Result},
	    {TEXT("backtracks"), EM::Int, EK::Result},
	    {TEXT("maxDepth"), EM::Int, EK::Result},
	    {TEXT("decisions"), EM::Int, EK::Result},
	};
	constexpr FExpectedMember TickMembers[] = {
	    {TEXT("tick"), EM::Int, EK::Result},
	    {TEXT("task"), EM::String, EK::Result},
	    {TEXT("status"), EM::String, EK::Result},
	    {TEXT("replanned"), EM::Bool, EK::Result},
	    {TEXT("planned"), EM::StringList, EK::Result},
	    {TEXT("remaining"), EM::StringList, EK::Result},
	    {TEXT("violation"), EM::Object, EK::Violation},
	};
	constexpr FExpectedMember ViolationMembers[] = {
	    {TEXT("kind"), EM::String, EK::Result},
	    {TEXT("planIndex"), EM::Int, EK::Result},
	    {TEXT("replanTarget"), EM::String, EK::Result},
	    {TEXT("method"), EM::String, EK::Result},
	    {TEXT("failedConditions"), EM::StringList, EK::Result},
	};
	constexpr FExpectedMember PlanReturnsMembers[] = {
	    {TEXT("reason"), EM::String, EK::Result},
	    {TEXT("returns"), EM::ObjectList, EK::MethodReturn},
	};
	constexpr FExpectedMember MethodReturnMembers[] = {
	    {TEXT("method"), EM::String, EK::Result},
	    {TEXT("value"), EM::Double, EK::Result},
	    {TEXT("steps"), EM::Int, EK::Result},
	    {TEXT("duration"), EM::Double, EK::Result},
	    {TEXT("complete"), EM::Bool, EK::Result},
	};
	constexpr FExpectedMember ReplanMembers[] = {
	    {TEXT("tick"), EM::Int, EK::Result},
	    {TEXT("trigger"), EM::String, EK::Result},
	    {TEXT("scope"), EM::String, EK::Result},
	    {TEXT("targetCompound"), EM::String, EK::Result},
	    {TEXT("levelsClimbed"), EM::Int, EK::Result},
	    {TEXT("excludedMethods"), EM::StringList, EK::Result},
	    {TEXT("spliceStart"), EM::Int, EK::Result},
	    {TEXT("discarded"), EM::StringList, EK::Result},
	    {TEXT("inserted"), EM::Int, EK::Result},
	};
	constexpr FExpectedMember AbortMembers[] = {
	    {TEXT("tick"), EM::Int, EK::Result},
	    {TEXT("task"), EM::String, EK::Result},
	};

	TConstArrayView<FExpectedMember> MembersOf(EExpectedKind Kind)
	{
		switch (Kind)
		{
		case EK::Decomposition:
			return DecompositionMembers;
		case EK::PlanStats:
			return PlanStatsMembers;
		case EK::Cost:
			return CostMembers;
		case EK::Tick:
			return TickMembers;
		case EK::Violation:
			return ViolationMembers;
		case EK::PlanReturns:
			return PlanReturnsMembers;
		case EK::MethodReturn:
			return MethodReturnMembers;
		case EK::Replan:
			return ReplanMembers;
		case EK::Abort:
			return AbortMembers;
		default:
			return ResultMembers;
		}
	}

	const TCHAR* TypeNameOf(EExpectedKind Kind)
	{
		switch (Kind)
		{
		case EK::Decomposition:
			return TEXT("ExpectedDecomposition");
		case EK::PlanStats:
			return TEXT("ExpectedPlanStats");
		case EK::Cost:
			return TEXT("ExpectedPlanningCost");
		case EK::Tick:
			return TEXT("ExpectedTick");
		case EK::Violation:
			return TEXT("ExpectedViolation");
		case EK::PlanReturns:
			return TEXT("ExpectedPlanReturns");
		case EK::MethodReturn:
			return TEXT("ExpectedMethodReturn");
		case EK::Replan:
			return TEXT("ExpectedReplan");
		case EK::Abort:
			return TEXT("ExpectedAbort");
		default:
			return TEXT("ScenarioResult");
		}
	}

	TSharedPtr<FJsonValue> ToJsonValue(const FNode& Node)
	{
		switch (Node.Type)
		{
		case EScenarioTokenType::Object:
		{
			TSharedRef<FJsonObject> Object = MakeShared<FJsonObject>();
			for (int32 Index = 0; Index < Node.Names.Num(); ++Index)
			{
				Object->SetField(Node.Names[Index], ToJsonValue(Node.Children[Index].Get()));
			}
			return MakeShared<FJsonValueObject>(Object);
		}
		case EScenarioTokenType::Array:
		{
			TArray<TSharedPtr<FJsonValue>> Items;
			for (const TSharedRef<FNode>& Child : Node.Children)
			{
				Items.Add(ToJsonValue(Child.Get()));
			}
			return MakeShared<FJsonValueArray>(Items);
		}
		case EScenarioTokenType::String:
			return MakeShared<FJsonValueString>(Node.Text);
		case EScenarioTokenType::Integer:
		case EScenarioTokenType::Float:
			return MakeShared<FJsonValueNumberString>(Node.Text);
		case EScenarioTokenType::Boolean:
			return MakeShared<FJsonValueBoolean>(Node.bBool);
		default:
			return MakeShared<FJsonValueNull>();
		}
	}

	/** Runs the checks of docs/specs/conformance.md (Errors) in order, then builds the scenario. */
	class FFixtureParser
	{
	public:
		explicit FFixtureParser(const FString& InFileName)
		    : FileName(InFileName)
		{
		}

		TValueOrError<FHtnScenario, FHtnScenarioFormatError> Parse(const FString& JsonText)
		{
			FScenarioTreeReader TreeReader(JsonText);
			const TSharedPtr<FNode> Root = TreeReader.ReadRoot();
			if (!Root.IsValid())
			{
				Fail(TreeReader.ErrorPath, TreeReader.ErrorProblem);
				return MakeError(Error.GetValue());
			}
			FHtnScenario Scenario;
			const bool bOk = CheckRoot(*Root) && CheckTypes(*Root) && CheckId(*Root) && CheckRequires(*Root) && CheckExpectedSource(*Root) && CheckOperators(*Root) && CheckNulls(*Root) && CheckReferences(*Root) && CheckIdFormats(*Root) && CheckUniqueMethodIds(*Root) && CheckSharedIds(*Root) && CheckStrategy(*Root) && CheckChanges(*Root) && CheckLimits(*Root) && CheckEnd(*Root) && CheckReturns(*Root) && Build(*Root, Scenario);
			if (!bOk)
			{
				return MakeError(Error.GetValue());
			}
			return MakeValue(MoveTemp(Scenario));
		}

	private:
		bool Fail(const FString& JsonPath, const FString& Problem)
		{
			if (!Error.IsSet())
			{
				Error = FHtnScenarioFormatError{FileName, JsonPath, Problem};
			}
			return false;
		}

		// Check 1 (end): the well-formed text is one JSON object.
		bool CheckRoot(const FNode& Root)
		{
			if (Root.Type != EScenarioTokenType::Object)
			{
				return Fail(TEXT("$"), TEXT("the scenario must be a JSON object"));
			}
			return true;
		}

		// Check 2: required fields exist and every field has the right JSON type.
		bool CheckTypes(const FNode& Root)
		{
			const FNode* Node = nullptr;
			if (!Optional(Root, TEXT("$schema"), EScenarioTokenType::String, Node) || !Required(Root, TEXT("id"), EScenarioTokenType::String, Node) || !Required(Root, TEXT("title"), EScenarioTokenType::String, Node) || !Optional(Root, TEXT("description"), EScenarioTokenType::String, Node))
			{
				return false;
			}
			if (!Required(Root, TEXT("requires"), EScenarioTokenType::Array, Node) || !StringArray(*Node))
			{
				return false;
			}
			if (!Required(Root, TEXT("expectedSource"), EScenarioTokenType::String, Node) || !Optional(Root, TEXT("rationale"), EScenarioTokenType::String, Node) || !Optional(Root, TEXT("source"), EScenarioTokenType::String, Node) || !Optional(Root, TEXT("notes"), EScenarioTokenType::String, Node))
			{
				return false;
			}

			const FNode* Domain = nullptr;
			const FNode* Primitives = nullptr;
			if (!Required(Root, TEXT("domain"), EScenarioTokenType::Object, Domain) || !Required(*Domain, TEXT("primitives"), EScenarioTokenType::Object, Primitives))
			{
				return false;
			}
			for (const TSharedRef<FNode>& Primitive : Primitives->Children)
			{
				if (!Expect(*Primitive, EScenarioTokenType::Object) || !OptionalConditions(*Primitive, TEXT("pre")) || !OptionalConditions(*Primitive, TEXT("eff")))
				{
					return false;
				}
			}

			const FNode* Compounds = nullptr;
			if (!Required(*Domain, TEXT("compounds"), EScenarioTokenType::Object, Compounds))
			{
				return false;
			}
			for (const TSharedRef<FNode>& Compound : Compounds->Children)
			{
				if (!Expect(*Compound, EScenarioTokenType::Array))
				{
					return false;
				}
				for (const TSharedRef<FNode>& Method : Compound->Children)
				{
					if (!Expect(*Method, EScenarioTokenType::Object) || !Required(*Method, TEXT("id"), EScenarioTokenType::String, Node) || !OptionalConditions(*Method, TEXT("pre")) || !OptionalConditions(*Method, TEXT("inv")) || !Required(*Method, TEXT("subtasks"), EScenarioTokenType::Array, Node) || !StringArray(*Node))
					{
						return false;
					}
				}
			}

			if (!Required(*Domain, TEXT("roots"), EScenarioTokenType::Array, Node) || !StringArray(*Node))
			{
				return false;
			}

			const FNode* Strategy = nullptr;
			if (!Optional(Root, TEXT("strategy"), EScenarioTokenType::Object, Strategy))
			{
				return false;
			}
			if (Strategy != nullptr)
			{
				const FNode* Scores = nullptr;
				if (!Required(*Strategy, TEXT("kind"), EScenarioTokenType::String, Node) || !Optional(*Strategy, TEXT("scores"), EScenarioTokenType::Object, Scores))
				{
					return false;
				}
				for (const TSharedRef<FNode>& Score : Scores != nullptr ? Scores->Children : NoChildren)
				{
					if (!Expect(*Score, EScenarioTokenType::Object) || !Number(Score->Find(TEXT("constant"))) || !Optional(*Score, TEXT("stateKey"), EScenarioTokenType::String, Node))
					{
						return false;
					}
				}
			}

			const FNode* Planner = nullptr;
			if (!Optional(Root, TEXT("planner"), EScenarioTokenType::Object, Planner))
			{
				return false;
			}
			if (Planner != nullptr && !IntegerField(*Planner, TEXT("maxDepth"), true))
			{
				return false;
			}

			const FNode* State = nullptr;
			if (!Required(Root, TEXT("state"), EScenarioTokenType::Object, State))
			{
				return false;
			}
			for (const TSharedRef<FNode>& Fact : State->Children)
			{
				if (!Literal(*Fact))
				{
					return false;
				}
			}

			const FNode* Changes = nullptr;
			if (!Optional(Root, TEXT("changes"), EScenarioTokenType::Object, Changes))
			{
				return false;
			}
			for (const TSharedRef<FNode>& Change : Changes != nullptr ? Changes->Children : NoChildren)
			{
				if (!Expect(*Change, EScenarioTokenType::Object))
				{
					return false;
				}
				for (const TSharedRef<FNode>& Fact : Change->Children)
				{
					if (!Literal(*Fact))
					{
						return false;
					}
				}
			}

			const FNode* Scripts = nullptr;
			if (!Optional(Root, TEXT("scripts"), EScenarioTokenType::Object, Scripts))
			{
				return false;
			}
			for (const TSharedRef<FNode>& Script : Scripts != nullptr ? Scripts->Children : NoChildren)
			{
				if (!Expect(*Script, EScenarioTokenType::Array) || !StringArray(*Script))
				{
					return false;
				}
				for (const TSharedRef<FNode>& Status : Script->Children)
				{
					if (!Contains(ActionStatuses, Status->Text))
					{
						return Fail(PathOf(*Status), FString::Printf(TEXT("unknown action status '%s'; expected one of %s"), *Status->Text, *JoinAllowed(ActionStatuses)));
					}
				}
			}

			if (!Required(Root, TEXT("goal"), EScenarioTokenType::Object, Node) || !ConditionsShape(*Node) || !OptionalConditions(Root, TEXT("terminal")) || !IntegerField(Root, TEXT("maxTicks"), false) || !IntegerField(Root, TEXT("stallLimit"), false))
			{
				return false;
			}

			const FNode* ReplanMode = nullptr;
			if (!Optional(Root, TEXT("replanMode"), EScenarioTokenType::String, ReplanMode))
			{
				return false;
			}
			if (ReplanMode != nullptr && ReplanMode->Text != TEXT("full") && ReplanMode->Text != TEXT("partial"))
			{
				return Fail(PathOf(*ReplanMode), FString::Printf(TEXT("unknown replan mode '%s'; expected full or partial"), *ReplanMode->Text));
			}

			const FNode* Rewards = nullptr;
			if (!Optional(Root, TEXT("rewards"), EScenarioTokenType::Object, Rewards))
			{
				return false;
			}
			for (const TSharedRef<FNode>& Reward : Rewards != nullptr ? Rewards->Children : NoChildren)
			{
				if (!Number(&Reward.Get()))
				{
					return false;
				}
			}

			return CheckExpectedTypes(Root);
		}

		bool CheckExpectedTypes(const FNode& Root)
		{
			const FNode* Expected = nullptr;
			const FNode* Node = nullptr;
			if (!Required(Root, TEXT("expected"), EScenarioTokenType::Object, Expected) || !Required(*Expected, TEXT("end"), EScenarioTokenType::String, Node) || !IntegerField(*Expected, TEXT("ticks"), true) || !Required(*Expected, TEXT("succeeded"), EScenarioTokenType::Boolean, Node) || !Required(*Expected, TEXT("plans"), EScenarioTokenType::Array, Node) || !Required(*Expected, TEXT("planStats"), EScenarioTokenType::Array, Node) || !Required(*Expected, TEXT("cost"), EScenarioTokenType::Object, Node) || !Required(*Expected, TEXT("ticksLog"), EScenarioTokenType::Array, Node) || !Optional(*Expected, TEXT("returns"), EScenarioTokenType::Array, Node))
			{
				return false;
			}

			const FNode* Replans = nullptr;
			if (!Optional(*Expected, TEXT("replans"), EScenarioTokenType::Array, Replans))
			{
				return false;
			}
			for (const TSharedRef<FNode>& Replan : Replans != nullptr ? Replans->Children : NoChildren)
			{
				const FNode* Trigger = nullptr;
				const FNode* Scope = nullptr;
				if (!Expect(*Replan, EScenarioTokenType::Object) || !IntegerField(*Replan, TEXT("tick"), true) || !Required(*Replan, TEXT("trigger"), EScenarioTokenType::String, Trigger) || !Enumerated(*Trigger, ReplanTriggers, TEXT("replan trigger")) || !Required(*Replan, TEXT("scope"), EScenarioTokenType::String, Scope) || !Enumerated(*Scope, ReplanScopes, TEXT("replan scope")) || !IntegerField(*Replan, TEXT("levelsClimbed"), true) || !Required(*Replan, TEXT("excludedMethods"), EScenarioTokenType::Array, Node) || !StringArray(*Node) || !IntegerField(*Replan, TEXT("spliceStart"), true) || !Required(*Replan, TEXT("discarded"), EScenarioTokenType::Array, Node) || !StringArray(*Node) || !IntegerField(*Replan, TEXT("inserted"), true))
				{
					return false;
				}
			}

			const FNode* Aborts = nullptr;
			if (!Optional(*Expected, TEXT("aborts"), EScenarioTokenType::Array, Aborts))
			{
				return false;
			}
			for (const TSharedRef<FNode>& Abort : Aborts != nullptr ? Aborts->Children : NoChildren)
			{
				if (!Expect(*Abort, EScenarioTokenType::Object) || !IntegerField(*Abort, TEXT("tick"), true) || !Required(*Abort, TEXT("task"), EScenarioTokenType::String, Node))
				{
					return false;
				}
			}

			// The C# loader deserializes "expected" into its typed classes with MissingMemberHandling.Error.
			return CheckExpectedObject(*Expected, EK::Result);
		}

		bool FailExpected(const FString& Problem)
		{
			return Fail(TEXT("$.expected"), TEXT("invalid expected result: ") + Problem);
		}

		bool CheckExpectedObject(const FNode& Object, EExpectedKind Kind)
		{
			const TConstArrayView<FExpectedMember> Members = MembersOf(Kind);
			for (int32 Index = 0; Index < Object.Names.Num(); ++Index)
			{
				const FExpectedMember* Member = Members.FindByPredicate([&Object, Index](const FExpectedMember& Candidate)
				{
					return Object.Names[Index].Equals(Candidate.Name, ESearchCase::IgnoreCase);
				});
				const FNode& Child = Object.Children[Index].Get();
				if (Member == nullptr)
				{
					return FailExpected(FString::Printf(TEXT("Could not find member '%s' on object of type '%s'. Path '%s'."), *Object.Names[Index], TypeNameOf(Kind), *Child.Path));
				}
				if (!CheckExpectedMember(Child, Member->Type, Member->Kind))
				{
					return false;
				}
			}
			return true;
		}

		bool FailExpectedToken(const FNode& Node, const TCHAR* TypeName)
		{
			return FailExpected(FString::Printf(TEXT("Unexpected %s when deserializing %s. Path '%s'."), Describe(Node.Type), TypeName, *Node.Path));
		}

		bool CheckExpectedPrimitive(const FNode& Node, const TCHAR* TypeName, bool bNullable)
		{
			if (Node.Type == EScenarioTokenType::Object || Node.Type == EScenarioTokenType::Array)
			{
				return FailExpectedToken(Node, TypeName);
			}
			if (!bNullable && Node.Type == EScenarioTokenType::Null)
			{
				return FailExpected(FString::Printf(TEXT("Error converting value {null} to type '%s'. Path '%s'."), TypeName, *Node.Path));
			}
			return true;
		}

		bool CheckExpectedMember(const FNode& Node, EExpectedMemberType Type, EExpectedKind Kind)
		{
			switch (Type)
			{
			case EM::String:
				return CheckExpectedPrimitive(Node, TEXT("System.String"), true);
			case EM::Bool:
				return CheckExpectedPrimitive(Node, TEXT("System.Boolean"), false);
			case EM::Double:
				return CheckExpectedPrimitive(Node, TEXT("System.Double"), false);
			case EM::Int:
			{
				if (!CheckExpectedPrimitive(Node, TEXT("System.Int32"), false))
				{
					return false;
				}
				int64 Value = 0;
				if (Node.Type == EScenarioTokenType::Integer && (!TryParseInt64(Node.Text, Value) || Value < MIN_int32 || Value > MAX_int32))
				{
					return FailExpected(FString::Printf(TEXT("JSON integer %s is too large or small for an Int32. Path '%s'."), *Node.Text, *Node.Path));
				}
				return true;
			}
			case EM::StringList:
				if (Node.Type == EScenarioTokenType::Null)
				{
					return true;
				}
				if (Node.Type != EScenarioTokenType::Array)
				{
					return FailExpectedToken(Node, TEXT("List<String>"));
				}
				for (const TSharedRef<FNode>& Item : Node.Children)
				{
					if (!CheckExpectedPrimitive(*Item, TEXT("System.String"), true))
					{
						return false;
					}
				}
				return true;
			case EM::Object:
				if (Node.Type == EScenarioTokenType::Null)
				{
					return true;
				}
				if (Node.Type != EScenarioTokenType::Object)
				{
					return FailExpectedToken(Node, TypeNameOf(Kind));
				}
				return CheckExpectedObject(Node, Kind);
			case EM::ObjectList:
				if (Node.Type == EScenarioTokenType::Null)
				{
					return true;
				}
				if (Node.Type != EScenarioTokenType::Array)
				{
					return FailExpectedToken(Node, TEXT("List"));
				}
				for (const TSharedRef<FNode>& Item : Node.Children)
				{
					if (!CheckExpectedMember(*Item, EM::Object, Kind))
					{
						return false;
					}
				}
				return true;
			default:
				if (Node.Type == EScenarioTokenType::Null)
				{
					return true;
				}
				if (Node.Type != EScenarioTokenType::Array)
				{
					return FailExpectedToken(Node, TEXT("List"));
				}
				for (const TSharedRef<FNode>& Item : Node.Children)
				{
					if (!CheckExpectedMember(*Item, EM::ObjectList, Kind))
					{
						return false;
					}
				}
				return true;
			}
		}

		// Check 3: the ID has the NN-kebab-slug form and equals the file name.
		bool CheckId(const FNode& Root)
		{
			const FString& Id = Root.Find(TEXT("id"))->Text;
			if (!IsScenarioId(Id))
			{
				return Fail(TEXT("$.id"), FString::Printf(TEXT("scenario ID '%s' does not match NN-kebab-slug"), *Id));
			}
			const FString ExpectedId = FPaths::GetBaseFilename(FileName);
			if (!Id.Equals(ExpectedId, ESearchCase::CaseSensitive))
			{
				return Fail(TEXT("$.id"), FString::Printf(TEXT("scenario ID '%s' differs from the file name '%s'"), *Id, *ExpectedId));
			}
			return true;
		}

		// Check 4: every required feature is known.
		bool CheckRequires(const FNode& Root)
		{
			const TArray<FString> Known = FHtnConformanceFeatures::All();
			for (const TSharedRef<FNode>& Feature : Root.Find(TEXT("requires"))->Children)
			{
				if (!Known.Contains(Feature->Text))
				{
					return Fail(PathOf(*Feature), FString::Printf(TEXT("unknown feature '%s'"), *Feature->Text));
				}
			}
			return true;
		}

		// Check 5: the expected source is valid and a hand-written result has a rationale; same for source and notes.
		bool CheckExpectedSource(const FNode& Root)
		{
			const FString& ExpectedSource = Root.Find(TEXT("expectedSource"))->Text;
			if (!Contains(ExpectedSources, ExpectedSource))
			{
				return Fail(TEXT("$.expectedSource"), FString::Printf(TEXT("unknown expected source '%s'; expected one of %s"), *ExpectedSource, *JoinAllowed(ExpectedSources)));
			}
			if (ExpectedSource == HandWritten && IsNullOrWhiteSpace(Root.Find(TEXT("rationale"))))
			{
				return Fail(TEXT("$.rationale"), TEXT("a hand-written expected result needs a rationale"));
			}
			const FNode* SourceNode = Root.Find(TEXT("source"));
			const FString Origin = SourceNode != nullptr ? SourceNode->Text : FString(TEXT("spec"));
			if (!Contains(Sources, Origin))
			{
				return Fail(TEXT("$.source"), FString::Printf(TEXT("unknown source '%s'; expected one of %s"), *Origin, *JoinAllowed(Sources)));
			}
			if (Origin == Guideline && IsNullOrWhiteSpace(Root.Find(TEXT("notes"))))
			{
				return Fail(TEXT("$.notes"), TEXT("a guideline fixture needs notes deriving its expectation"));
			}
			return true;
		}

		// Check 6: every operator symbol is valid for its position.
		bool CheckOperators(const FNode& Root)
		{
			for (const FNode* Condition : AllConditions(Root))
			{
				const FNode& Operator = Condition->Children[0].Get();
				if (!Contains(ConditionOperators, Operator.Text))
				{
					return Fail(PathOf(Operator), FString::Printf(TEXT("'%s' is not a valid condition operator; expected one of %s"), *Operator.Text, *JoinAllowed(ConditionOperators)));
				}
			}
			for (const FNode* Effect : AllEffects(Root))
			{
				const FNode& Operator = Effect->Children[0].Get();
				if (!Contains(EffectOperators, Operator.Text))
				{
					return Fail(PathOf(Operator), FString::Printf(TEXT("'%s' is not a valid effect operator; expected one of %s"), *Operator.Text, *JoinAllowed(EffectOperators)));
				}
			}
			return true;
		}

		// Check 7: null appears only as the operand of "not".
		bool CheckNulls(const FNode& Root)
		{
			const TCHAR* OnlyNot = TEXT("null is only allowed as the operand of 'not'");
			for (const FNode* Condition : AllConditions(Root))
			{
				const FNode& Value = Condition->Children[1].Get();
				if (Value.Type == EScenarioTokenType::Null)
				{
					return Fail(PathOf(Value), OnlyNot);
				}
			}
			for (const FNode* Effect : AllEffects(Root))
			{
				const bool bNot = Effect->Children[0]->Text == NotOperator;
				const FNode& Value = Effect->Children[1].Get();
				if (bNot && Value.Type != EScenarioTokenType::Null)
				{
					return Fail(PathOf(Value), TEXT("the operand of 'not' must be null"));
				}
				if (!bNot && Value.Type == EScenarioTokenType::Null)
				{
					return Fail(PathOf(Value), OnlyNot);
				}
			}
			TArray<const FNode*> Facts;
			AppendChildren(Root.Find(TEXT("state")), Facts);
			if (const FNode* Changes = Root.Find(TEXT("changes")))
			{
				for (const TSharedRef<FNode>& Change : Changes->Children)
				{
					AppendChildren(&Change.Get(), Facts);
				}
			}
			for (const FNode* Fact : Facts)
			{
				if (Fact->Type == EScenarioTokenType::Null)
				{
					return Fail(PathOf(*Fact), OnlyNot);
				}
			}
			return true;
		}

		// Check 8: subtasks, roots, scripts and rewards name defined tasks.
		bool CheckReferences(const FNode& Root)
		{
			const FNode& Domain = *Root.Find(TEXT("domain"));
			const TArray<FString>& Primitives = Domain.Find(TEXT("primitives"))->Names;
			const TArray<FString>& Compounds = Domain.Find(TEXT("compounds"))->Names;
			auto RequireTask = [this, &Primitives, &Compounds](const FNode& Reference)
			{
				if (!Primitives.Contains(Reference.Text) && !Compounds.Contains(Reference.Text))
				{
					return Fail(PathOf(Reference), FString::Printf(TEXT("unknown task '%s'"), *Reference.Text));
				}
				return true;
			};
			for (const FNode* Method : AllMethods(Root))
			{
				for (const TSharedRef<FNode>& Subtask : Method->Find(TEXT("subtasks"))->Children)
				{
					if (!RequireTask(*Subtask))
					{
						return false;
					}
				}
			}
			for (const TSharedRef<FNode>& RootTask : Domain.Find(TEXT("roots"))->Children)
			{
				if (!RequireTask(*RootTask))
				{
					return false;
				}
			}
			auto RequirePrimitives = [this, &Primitives](const FNode* Owner, const TCHAR* What)
			{
				if (Owner == nullptr)
				{
					return true;
				}
				for (int32 Index = 0; Index < Owner->Names.Num(); ++Index)
				{
					if (!Primitives.Contains(Owner->Names[Index]))
					{
						return Fail(PathOf(*Owner->Children[Index]), FString::Printf(TEXT("%s for unknown primitive '%s'"), What, *Owner->Names[Index]));
					}
				}
				return true;
			};
			return RequirePrimitives(Root.Find(TEXT("scripts")), TEXT("action script")) && RequirePrimitives(Root.Find(TEXT("rewards")), TEXT("reward"));
		}

		// Check 9: task IDs and method IDs have the spec's format.
		bool CheckIdFormats(const FNode& Root)
		{
			const FNode& Domain = *Root.Find(TEXT("domain"));
			for (const TCHAR* Group : {TEXT("primitives"), TEXT("compounds")})
			{
				const FNode& Tasks = *Domain.Find(Group);
				for (int32 Index = 0; Index < Tasks.Names.Num(); ++Index)
				{
					if (!IsTaskId(Tasks.Names[Index]))
					{
						return Fail(PathOf(*Tasks.Children[Index]), FString::Printf(TEXT("task ID '%s' does not match [a-z][a-z0-9_]*"), *Tasks.Names[Index]));
					}
				}
			}
			for (const FNode* Method : AllMethods(Root))
			{
				const FNode& Id = *Method->Find(TEXT("id"));
				if (!IsMethodId(Id.Text))
				{
					return Fail(PathOf(Id), FString::Printf(TEXT("method ID '%s' does not match compound.method"), *Id.Text));
				}
			}
			return true;
		}

		// Check 10: method IDs are unique in the file.
		bool CheckUniqueMethodIds(const FNode& Root)
		{
			TSet<FString> Seen;
			for (const FNode* Method : AllMethods(Root))
			{
				const FNode& Id = *Method->Find(TEXT("id"));
				bool bAlreadySeen = false;
				Seen.Add(Id.Text, &bAlreadySeen);
				if (bAlreadySeen)
				{
					return Fail(PathOf(Id), FString::Printf(TEXT("duplicate method ID '%s'"), *Id.Text));
				}
			}
			return true;
		}

		// Check 11: a primitive and a compound do not share an ID.
		bool CheckSharedIds(const FNode& Root)
		{
			const FNode& Domain = *Root.Find(TEXT("domain"));
			const TArray<FString>& Primitives = Domain.Find(TEXT("primitives"))->Names;
			const FNode& Compounds = *Domain.Find(TEXT("compounds"));
			for (int32 Index = 0; Index < Compounds.Names.Num(); ++Index)
			{
				if (Primitives.Contains(Compounds.Names[Index]))
				{
					return Fail(PathOf(*Compounds.Children[Index]), FString::Printf(TEXT("'%s' is both a primitive and a compound"), *Compounds.Names[Index]));
				}
			}
			return true;
		}

		// Check 12: the strategy is known and every score names a method with one source.
		bool CheckStrategy(const FNode& Root)
		{
			const FNode* Strategy = Root.Find(TEXT("strategy"));
			if (Strategy == nullptr)
			{
				return true;
			}
			const FNode& Kind = *Strategy->Find(TEXT("kind"));
			if (!Contains(StrategyKinds, Kind.Text))
			{
				return Fail(PathOf(Kind), FString::Printf(TEXT("unknown strategy '%s'; expected one of %s"), *Kind.Text, *JoinAllowed(StrategyKinds)));
			}
			const FNode* Scores = Strategy->Find(TEXT("scores"));
			if (Scores != nullptr && Kind.Text != DeclaredHeuristic)
			{
				return Fail(PathOf(*Scores), FString::Printf(TEXT("scores are only allowed with %s"), DeclaredHeuristic));
			}
			if (Scores == nullptr)
			{
				return true;
			}
			TArray<FString> Methods;
			for (const FNode* Method : AllMethods(Root))
			{
				Methods.Add(Method->Find(TEXT("id"))->Text);
			}
			for (int32 Index = 0; Index < Scores->Names.Num(); ++Index)
			{
				const FNode& Score = *Scores->Children[Index];
				if (!Methods.Contains(Scores->Names[Index]))
				{
					return Fail(PathOf(Score), FString::Printf(TEXT("score for unknown method '%s'"), *Scores->Names[Index]));
				}
				const int32 SourceCount = (Score.Find(TEXT("constant")) != nullptr ? 1 : 0) + (Score.Find(TEXT("stateKey")) != nullptr ? 1 : 0);
				if (SourceCount != 1)
				{
					return Fail(PathOf(Score), TEXT("a score needs exactly one of constant and stateKey"));
				}
			}
			return true;
		}

		// Check 13: change keys are non-negative integers.
		bool CheckChanges(const FNode& Root)
		{
			const FNode* Changes = Root.Find(TEXT("changes"));
			if (Changes == nullptr)
			{
				return true;
			}
			for (int32 Index = 0; Index < Changes->Names.Num(); ++Index)
			{
				int32 Update = 0;
				if (!TryParseChangeKey(Changes->Names[Index], Update))
				{
					return Fail(PathOf(*Changes->Children[Index]), FString::Printf(TEXT("change key '%s' is not a non-negative integer"), *Changes->Names[Index]));
				}
			}
			return true;
		}

		// Check 14: the tick budget and the stall limit are positive.
		bool CheckLimits(const FNode& Root)
		{
			for (const TCHAR* Name : {TEXT("maxTicks"), TEXT("stallLimit")})
			{
				const FNode* Token = Root.Find(Name);
				int64 Value = 0;
				if (Token != nullptr && TryParseInt64(Token->Text, Value) && Value < 1)
				{
					return Fail(PathOf(*Token), FString::Printf(TEXT("%s must be at least 1"), Name));
				}
			}
			return true;
		}

		// Check 15: the expected end reason is known.
		bool CheckEnd(const FNode& Root)
		{
			const FNode& End = *Root.Find(TEXT("expected"))->Find(TEXT("end"));
			if (!Contains(EndReasons, End.Text))
			{
				return Fail(PathOf(End), FString::Printf(TEXT("unknown end '%s'; expected one of %s"), *End.Text, *JoinAllowed(EndReasons)));
			}
			return true;
		}

		// Check 16: expected returns exist if and only if rewards do.
		bool CheckReturns(const FNode& Root)
		{
			const bool bHasRewards = Root.Find(TEXT("rewards")) != nullptr;
			const bool bHasReturns = Root.Find(TEXT("expected"))->Find(TEXT("returns")) != nullptr;
			if (bHasRewards && !bHasReturns)
			{
				return Fail(TEXT("$.expected.returns"), TEXT("rewards are declared but expected.returns is missing"));
			}
			if (bHasReturns && !bHasRewards)
			{
				return Fail(TEXT("$.expected.returns"), TEXT("expected.returns needs rewards"));
			}
			bool bNeedsRewards = false;
			for (const TSharedRef<FNode>& Feature : Root.Find(TEXT("requires"))->Children)
			{
				bNeedsRewards |= Feature->Text == FHtnConformanceFeatures::Returns;
			}
			if (bNeedsRewards && !bHasRewards)
			{
				return Fail(TEXT("$.rewards"), TEXT("the 'returns' feature needs rewards"));
			}
			return true;
		}

		bool Build(const FNode& Root, FHtnScenario& Scenario)
		{
			const FNode& Domain = *Root.Find(TEXT("domain"));
			const FNode& Primitives = *Domain.Find(TEXT("primitives"));
			for (int32 Index = 0; Index < Primitives.Names.Num(); ++Index)
			{
				const FNode& Body = *Primitives.Children[Index];
				FHtnScenarioPrimitive& Primitive = Scenario.Domain.Primitives.AddDefaulted_GetRef();
				Primitive.Id = FName(*Primitives.Names[Index]);
				Primitive.Preconditions = BuildConditions(Body.Find(TEXT("pre")));
				Primitive.Effects = BuildEffects(Body.Find(TEXT("eff")));
			}
			const FNode& Compounds = *Domain.Find(TEXT("compounds"));
			for (int32 Index = 0; Index < Compounds.Names.Num(); ++Index)
			{
				FHtnScenarioCompound& Compound = Scenario.Domain.Compounds.AddDefaulted_GetRef();
				Compound.Id = FName(*Compounds.Names[Index]);
				for (const TSharedRef<FNode>& Body : Compounds.Children[Index]->Children)
				{
					FHtnScenarioMethod& Method = Compound.Methods.AddDefaulted_GetRef();
					Method.Id = FName(*Body->Find(TEXT("id"))->Text);
					Method.Preconditions = BuildConditions(Body->Find(TEXT("pre")));
					Method.Invariants = BuildConditions(Body->Find(TEXT("inv")));
					Method.Subtasks = BuildNames(*Body->Find(TEXT("subtasks")));
				}
			}
			Scenario.Domain.Roots = BuildNames(*Domain.Find(TEXT("roots")));

			if (const FNode* Changes = Root.Find(TEXT("changes")))
			{
				for (int32 Index = 0; Index < Changes->Names.Num(); ++Index)
				{
					FHtnScenarioChange& Change = Scenario.Changes.AddDefaulted_GetRef();
					TryParseChangeKey(Changes->Names[Index], Change.Update);
					Change.Facts = BuildFacts(Changes->Children[Index].Get());
				}
				Algo::StableSort(Scenario.Changes, [](const FHtnScenarioChange& A, const FHtnScenarioChange& B)
				{
					return A.Update < B.Update;
				});
			}

			if (const FNode* Scripts = Root.Find(TEXT("scripts")))
			{
				for (int32 Index = 0; Index < Scripts->Names.Num(); ++Index)
				{
					TArray<FString> Statuses;
					for (const TSharedRef<FNode>& Status : Scripts->Children[Index]->Children)
					{
						Statuses.Add(Status->Text);
					}
					Scenario.ActionScripts.Emplace(FName(*Scripts->Names[Index]), MoveTemp(Statuses));
				}
			}

			if (const FNode* Rewards = Root.Find(TEXT("rewards")))
			{
				for (int32 Index = 0; Index < Rewards->Names.Num(); ++Index)
				{
					Scenario.Rewards.Emplace(FName(*Rewards->Names[Index]), FCString::Atod(*Rewards->Children[Index]->Text));
				}
			}

			Scenario.Id = Root.Find(TEXT("id"))->Text;
			Scenario.Title = Root.Find(TEXT("title"))->Text;
			for (const TSharedRef<FNode>& Feature : Root.Find(TEXT("requires"))->Children)
			{
				Scenario.Requires.Add(Feature->Text);
			}
			Scenario.ExpectedSource = Root.Find(TEXT("expectedSource"))->Text;
			Scenario.Rationale = TextOr(Root.Find(TEXT("rationale")), FString());
			Scenario.Strategy.Kind = TEXT("depthFirst");
			if (const FNode* Strategy = Root.Find(TEXT("strategy")))
			{
				Scenario.Strategy.Kind = Strategy->Find(TEXT("kind"))->Text;
				if (const FNode* Scores = Strategy->Find(TEXT("scores")))
				{
					for (int32 Index = 0; Index < Scores->Names.Num(); ++Index)
					{
						const FNode& Body = *Scores->Children[Index];
						FHtnScenarioScore& Score = Scenario.Strategy.Scores.AddDefaulted_GetRef();
						Score.MethodId = FName(*Scores->Names[Index]);
						if (const FNode* Constant = Body.Find(TEXT("constant")))
						{
							Score.Constant = FCString::Atod(*Constant->Text);
						}
						if (const FNode* StateKey = Body.Find(TEXT("stateKey")))
						{
							Score.StateKey = FName(*StateKey->Text);
						}
					}
				}
			}
			if (const FNode* Planner = Root.Find(TEXT("planner")))
			{
				int32 MaxDepth = 0;
				if (!Int32Field(*Planner->Find(TEXT("maxDepth")), MaxDepth))
				{
					return false;
				}
				Scenario.MaxDepth = MaxDepth;
			}
			Scenario.InitialState = BuildFacts(*Root.Find(TEXT("state")));
			Scenario.Goal = BuildConditions(Root.Find(TEXT("goal")));
			Scenario.Terminal = BuildConditions(Root.Find(TEXT("terminal")));
			if (const FNode* MaxTicks = Root.Find(TEXT("maxTicks")))
			{
				if (!Int32Field(*MaxTicks, Scenario.MaxTicks))
				{
					return false;
				}
			}
			if (const FNode* StallLimit = Root.Find(TEXT("stallLimit")))
			{
				if (!Int32Field(*StallLimit, Scenario.StallLimit))
				{
					return false;
				}
			}

			const TSharedPtr<FJsonObject> Expected = ToJsonValue(*Root.Find(TEXT("expected")))->AsObject();
			for (const TCHAR* Member : {TEXT("returns"), TEXT("replans"), TEXT("aborts")})
			{
				if (!Expected->HasField(Member))
				{
					Expected->SetField(Member, MakeShared<FJsonValueNull>());
				}
			}
			Scenario.Expected = Expected;
			Scenario.ReplanMode = TextOr(Root.Find(TEXT("replanMode")), TEXT("full"));
			Scenario.Source = TextOr(Root.Find(TEXT("source")), TEXT("spec"));
			Scenario.Notes = TextOr(Root.Find(TEXT("notes")), FString());
			return true;
		}

		static FString TextOr(const FNode* Node, const FString& Default)
		{
			return Node != nullptr ? Node->Text : Default;
		}

		bool Int32Field(const FNode& Token, int32& OutValue)
		{
			int64 Value = 0;
			if (!TryParseInt64(Token.Text, Value) || Value < MIN_int32 || Value > MAX_int32)
			{
				return Fail(PathOf(Token), TEXT("integer out of range"));
			}
			OutValue = static_cast<int32>(Value);
			return true;
		}

		static FHtnScenarioValue ToValue(const FNode& Token)
		{
			FHtnScenarioValue Result;
			switch (Token.Type)
			{
			case EScenarioTokenType::Boolean:
				Result.Kind = EHtnScenarioValueKind::Bool;
				Result.BoolValue = Token.bBool;
				break;
			case EScenarioTokenType::Integer:
				Result.Kind = EHtnScenarioValueKind::Int;
				TryParseInt64(Token.Text, Result.IntValue);
				break;
			case EScenarioTokenType::Float:
				Result.Kind = EHtnScenarioValueKind::Float;
				Result.FloatValue = FCString::Atod(*Token.Text);
				break;
			default:
				Result.Kind = EHtnScenarioValueKind::String;
				Result.StringValue = Token.Text;
				break;
			}
			return Result;
		}

		static TArray<FHtnScenarioCondition> BuildConditions(const FNode* Node)
		{
			TArray<FHtnScenarioCondition> Result;
			if (Node != nullptr)
			{
				for (int32 Index = 0; Index < Node->Names.Num(); ++Index)
				{
					const FNode& Pair = *Node->Children[Index];
					Result.Add({FName(*Node->Names[Index]), Pair.Children[0]->Text, ToValue(*Pair.Children[1])});
				}
			}
			return Result;
		}

		static TArray<FHtnScenarioEffect> BuildEffects(const FNode* Node)
		{
			TArray<FHtnScenarioEffect> Result;
			if (Node != nullptr)
			{
				for (int32 Index = 0; Index < Node->Names.Num(); ++Index)
				{
					const FNode& Pair = *Node->Children[Index];
					FHtnScenarioEffect& Effect = Result.AddDefaulted_GetRef();
					Effect.Key = FName(*Node->Names[Index]);
					Effect.Operator = Pair.Children[0]->Text;
					if (Pair.Children[1]->Type != EScenarioTokenType::Null)
					{
						Effect.Value = ToValue(*Pair.Children[1]);
					}
				}
			}
			return Result;
		}

		static TArray<TPair<FName, FHtnScenarioValue>> BuildFacts(const FNode& Node)
		{
			TArray<TPair<FName, FHtnScenarioValue>> Result;
			for (int32 Index = 0; Index < Node.Names.Num(); ++Index)
			{
				Result.Emplace(FName(*Node.Names[Index]), ToValue(*Node.Children[Index]));
			}
			return Result;
		}

		static TArray<FName> BuildNames(const FNode& Array)
		{
			TArray<FName> Result;
			for (const TSharedRef<FNode>& Item : Array.Children)
			{
				Result.Add(FName(*Item->Text));
			}
			return Result;
		}

		static void AppendChildren(const FNode* Node, TArray<const FNode*>& Out)
		{
			if (Node != nullptr)
			{
				for (const TSharedRef<FNode>& Child : Node->Children)
				{
					Out.Add(&Child.Get());
				}
			}
		}

		static TArray<const FNode*> AllMethods(const FNode& Root)
		{
			TArray<const FNode*> Methods;
			for (const TSharedRef<FNode>& Compound : Root.Find(TEXT("domain"))->Find(TEXT("compounds"))->Children)
			{
				AppendChildren(&Compound.Get(), Methods);
			}
			return Methods;
		}

		/** Condition pairs in the C# order: primitive pre, method pre and inv, goal, terminal. */
		static TArray<const FNode*> AllConditions(const FNode& Root)
		{
			TArray<const FNode*> Conditions;
			for (const TSharedRef<FNode>& Primitive : Root.Find(TEXT("domain"))->Find(TEXT("primitives"))->Children)
			{
				AppendChildren(Primitive->Find(TEXT("pre")), Conditions);
			}
			for (const FNode* Method : AllMethods(Root))
			{
				AppendChildren(Method->Find(TEXT("pre")), Conditions);
				AppendChildren(Method->Find(TEXT("inv")), Conditions);
			}
			AppendChildren(Root.Find(TEXT("goal")), Conditions);
			AppendChildren(Root.Find(TEXT("terminal")), Conditions);
			return Conditions;
		}

		static TArray<const FNode*> AllEffects(const FNode& Root)
		{
			TArray<const FNode*> Effects;
			for (const TSharedRef<FNode>& Primitive : Root.Find(TEXT("domain"))->Find(TEXT("primitives"))->Children)
			{
				AppendChildren(Primitive->Find(TEXT("eff")), Effects);
			}
			return Effects;
		}

		bool Required(const FNode& Parent, const TCHAR* Name, EScenarioTokenType Type, const FNode*& OutNode)
		{
			OutNode = Parent.Find(Name);
			if (OutNode == nullptr)
			{
				return Fail(PathOf(Parent) + TEXT(".") + Name, FString::Printf(TEXT("missing required field '%s'"), Name));
			}
			return Expect(*OutNode, Type);
		}

		bool Optional(const FNode& Parent, const TCHAR* Name, EScenarioTokenType Type, const FNode*& OutNode)
		{
			OutNode = Parent.Find(Name);
			return OutNode == nullptr || Expect(*OutNode, Type);
		}

		bool OptionalConditions(const FNode& Parent, const TCHAR* Name)
		{
			const FNode* Node = nullptr;
			return Optional(Parent, Name, EScenarioTokenType::Object, Node) && (Node == nullptr || ConditionsShape(*Node));
		}

		bool Expect(const FNode& Token, EScenarioTokenType Type)
		{
			if (Token.Type != Type)
			{
				return Fail(PathOf(Token), FString::Printf(TEXT("expected %s, found %s"), Describe(Type), Describe(Token.Type)));
			}
			return true;
		}

		bool StringArray(const FNode& Array)
		{
			for (const TSharedRef<FNode>& Item : Array.Children)
			{
				if (!Expect(*Item, EScenarioTokenType::String))
				{
					return false;
				}
			}
			return true;
		}

		bool IntegerField(const FNode& Parent, const TCHAR* Name, bool bRequired)
		{
			const FNode* Token = nullptr;
			const bool bTyped = bRequired ? Required(Parent, Name, EScenarioTokenType::Integer, Token) : Optional(Parent, Name, EScenarioTokenType::Integer, Token);
			if (!bTyped)
			{
				return false;
			}
			int64 Value = 0;
			if (Token != nullptr && !TryParseInt64(Token->Text, Value))
			{
				return Fail(PathOf(*Token), TEXT("integer out of range"));
			}
			return true;
		}

		bool Number(const FNode* Token)
		{
			if (Token != nullptr && Token->Type != EScenarioTokenType::Integer && Token->Type != EScenarioTokenType::Float)
			{
				return Fail(PathOf(*Token), FString::Printf(TEXT("expected a number, found %s"), Describe(Token->Type)));
			}
			return true;
		}

		bool Literal(const FNode& Token)
		{
			int64 Value = 0;
			switch (Token.Type)
			{
			case EScenarioTokenType::Boolean:
			case EScenarioTokenType::Float:
			case EScenarioTokenType::String:
			case EScenarioTokenType::Null:
				return true;
			case EScenarioTokenType::Integer:
				return TryParseInt64(Token.Text, Value) || Fail(PathOf(Token), TEXT("integer out of range"));
			default:
				return Fail(PathOf(Token), FString::Printf(TEXT("expected a boolean, number or string, found %s"), Describe(Token.Type)));
			}
		}

		bool ConditionsShape(const FNode& Conditions)
		{
			for (const TSharedRef<FNode>& Entry : Conditions.Children)
			{
				if (!Expect(*Entry, EScenarioTokenType::Array))
				{
					return false;
				}
				if (Entry->Children.Num() != 2)
				{
					return Fail(PathOf(*Entry), TEXT("expected [operator, value]"));
				}
				if (!Expect(*Entry->Children[0], EScenarioTokenType::String) || !Literal(*Entry->Children[1]))
				{
					return false;
				}
			}
			return true;
		}

		template <int32 N>
		bool Enumerated(const FNode& Value, const TCHAR* const (&Allowed)[N], const TCHAR* What)
		{
			if (!Contains(Allowed, Value.Text))
			{
				return Fail(PathOf(Value), FString::Printf(TEXT("unknown %s '%s'; expected one of %s"), What, *Value.Text, *JoinAllowed(Allowed)));
			}
			return true;
		}

		FString FileName;
		TOptional<FHtnScenarioFormatError> Error;
		const TArray<TSharedRef<FNode>> NoChildren;
	};
} // namespace UE::HtnGraph::Private::ScenarioLoader

FString FHtnScenarioFormatError::ToString() const
{
	if (FileName.IsEmpty())
	{
		return Problem;
	}
	return FString::Printf(TEXT("%s: %s: %s"), *FileName, *JsonPath, *Problem);
}

FString FHtnScenarioLoader::GetFixturesDirectory()
{
	return FPaths::ConvertRelativePathToFull(FPaths::Combine(FPaths::ProjectDir(), TEXT("../conformance/fixtures")));
}

TValueOrError<TArray<FHtnScenario>, FHtnScenarioFormatError> FHtnScenarioLoader::LoadAll()
{
	return LoadAll(GetFixturesDirectory());
}

TValueOrError<TArray<FHtnScenario>, FHtnScenarioFormatError> FHtnScenarioLoader::LoadAll(const FString& Directory)
{
	const FString Resolved = FPaths::ConvertRelativePathToFull(Directory);
	IFileManager& FileManager = IFileManager::Get();
	if (!FileManager.DirectoryExists(*Resolved))
	{
		return MakeError(FHtnScenarioFormatError{FString(), FString(), FString::Printf(TEXT("Conformance fixtures not found at '%s'"), *Resolved)});
	}

	TArray<FString> FileNames;
	FileManager.FindFiles(FileNames, *FPaths::Combine(Resolved, TEXT("*.json")), true, false);
	Algo::StableSort(FileNames, [](const FString& A, const FString& B)
	{
		return A.Compare(B, ESearchCase::CaseSensitive) < 0;
	});

	TArray<FHtnScenario> Scenarios;
	for (const FString& FileName : FileNames)
	{
		FString Text;
		if (!FFileHelper::LoadFileToString(Text, *FPaths::Combine(Resolved, FileName)))
		{
			return MakeError(FHtnScenarioFormatError{FileName, TEXT("$"), TEXT("the file could not be read")});
		}
		TValueOrError<FHtnScenario, FHtnScenarioFormatError> Parsed = Parse(Text, FileName);
		if (Parsed.HasError())
		{
			return MakeError(Parsed.StealError());
		}
		Scenarios.Add(Parsed.StealValue());
	}
	return MakeValue(MoveTemp(Scenarios));
}

TValueOrError<FHtnScenario, FHtnScenarioFormatError> FHtnScenarioLoader::Parse(const FString& JsonText, const FString& FileName)
{
	return UE::HtnGraph::Private::ScenarioLoader::FFixtureParser(FileName).Parse(JsonText);
}
