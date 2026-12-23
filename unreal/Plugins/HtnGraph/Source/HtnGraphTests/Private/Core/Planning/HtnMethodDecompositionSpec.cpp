#include "Misc/AutomationTest.h"
#include "Planning/HtnMethodDecomposition.h"

namespace UE::HtnGraph::Private::MethodDecompositionSpec
{
	// Methods and the compound are indices: First is 0, Second is 1 of compound 0.
	constexpr int32 Task = 0;
	constexpr int32 First = 0;
	constexpr int32 Second = 1;

	FHtnMethodDecomposition Record(const int32 FailedCount)
	{
		return FHtnMethodDecomposition(Second, Task, 3, 5, 1, {First, Second}, FailedCount);
	}
} // namespace UE::HtnGraph::Private::MethodDecompositionSpec

BEGIN_DEFINE_SPEC(FHtnMethodDecompositionSpec, "HtnGraph.Core.MethodDecomposition", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnMethodDecompositionSpec)

void FHtnMethodDecompositionSpec::Define()
{
	using namespace UE::HtnGraph::Private::MethodDecompositionSpec;

	It(TEXT("Rebased_NewSpan_KeepsMethodAndCandidates"), [this]()
	{
		const FHtnMethodDecomposition Expected(Second, Task, 0, 2, 1, {First, Second}, 1, true);
		TestTrue(TEXT("Rebased"), Record(1).Rebased(0, 2, true) == Expected);
	});

	It(TEXT("Equals_SameFields_ReturnsTrue"), [this]()
	{
		TestTrue(TEXT("Equal"), Record(1) == Record(1));
	});

	It(TEXT("Equals_DifferentFailedList_ReturnsFalse"), [this]()
	{
		TestFalse(TEXT("Equal"), Record(1) == Record(0));
	});

	It(TEXT("IsEmpty_StartEqualsEnd_ReturnsTrue"), [this]()
	{
		TestTrue(TEXT("Empty"), FHtnMethodDecomposition(Second, Task, 2, 2, 0, {Second}, 0).IsEmpty());
	});

	It(TEXT("GetFailed_IsThePrefixOfTheCandidates"), [this]()
	{
		const FHtnMethodDecomposition Value = Record(1);
		TestTrue(TEXT("Failed"), Value.GetFailed().Num() == 1 && Value.GetFailed()[0] == First && Value.GetCandidates().Num() == 2 && !Value.IsOpened());
	});
}
