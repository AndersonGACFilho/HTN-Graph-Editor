#include "HtnError.h"
#include "Misc/AutomationTest.h"

namespace UE::HtnGraph::Private::ErrorSpec
{
	FHtnVoidResult Fail()
	{
		return MakeError(FHtnError::Make(EHtnErrorKind::Overflow, TEXT("too big")));
	}

	FHtnVoidResult Propagate()
	{
		HTN_RETURN_IF_ERROR(Fail());
		return MakeValue();
	}
} // namespace UE::HtnGraph::Private::ErrorSpec

BEGIN_DEFINE_SPEC(FHtnErrorSpec, "HtnGraph.Core.Error", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnErrorSpec)

void FHtnErrorSpec::Define()
{
	using namespace UE::HtnGraph::Private::ErrorSpec;

	It(TEXT("DomainDefinition_TwoProblems_MessageListsBoth"), [this]()
	{
		const FHtnError Error = FHtnError::DomainDefinition({TEXT("first"), TEXT("second")});

		TestEqual(TEXT("Message"), Error.Message, FString(TEXT("Domain definition is invalid:\n- first\n- second")));
	});

	It(TEXT("WithPrefix_Message_PrependsPrefix"), [this]()
	{
		const FHtnError Error = FHtnError::Make(EHtnErrorKind::WorldValue, TEXT("message")).WithPrefix(TEXT("Effect 'a': "));

		TestEqual(TEXT("Message"), Error.Message, FString(TEXT("Effect 'a': message")));
	});

	It(TEXT("ReturnIfError_OnError_ReturnsSameKind"), [this]()
	{
		const FHtnVoidResult Result = Propagate();

		TestTrue(TEXT("Overflow error propagated"), Result.HasError() && Result.GetError().Kind == EHtnErrorKind::Overflow);
	});
}
