#include "Core/Execution/HtnTestPlans.h"
#include "Execution/HtnExecutablePlan.h"
#include "Misc/AutomationTest.h"
#include "Native/HtnNativeDomain.h"
#include "Planning/HtnDepthFirstStrategy.h"
#include "Planning/HtnPlanner.h"
#include "Planning/HtnPlanningResult.h"

namespace UE::HtnGraph::Private::ExecutablePlanSpec
{
	using namespace UE::HtnGraph::Private::ExecutionTests;

	/** Plan [walk, strike], records approach.walk [0,1), ensure_armed.already_armed [1,1), strike_target.strike [1,2) (case 7). */
	FExecutionCase CaseSeven()
	{
		return FExecutionCase::Make({{TEXT("walk")}, {TEXT("strike")}},
		                            {{TEXT("approach"), TEXT("walk"), 0, 1, 0}, {TEXT("ensure_armed"), TEXT("already_armed"), 1, 1, 0}, {TEXT("strike_target"), TEXT("strike"), 1, 2, 0}});
	}

	/** Plan [walk_north, walk_south], records check_area.sweep [0,2) depth 1, patrol.night_shift [0,2) depth 0 (case 10). */
	FExecutionCase CaseTen()
	{
		return FExecutionCase::Make({{TEXT("walk_north")}, {TEXT("walk_south")}}, {{TEXT("check_area"), TEXT("sweep"), 0, 2, 1}, {TEXT("patrol"), TEXT("night_shift"), 0, 2, 0}});
	}

	/** The remaining record of a method, or a record of nothing. */
	FHtnMethodDecomposition Find(const FExecutionCase& Case, const FHtnExecutablePlan& Plan, const TCHAR* MethodId)
	{
		for (const FHtnMethodDecomposition& Record : Plan.GetRemainingDecompositions())
		{
			if (Case.MethodId(Record.GetMethod()) == MethodId)
			{
				return Record;
			}
		}
		return FHtnMethodDecomposition(INDEX_NONE, INDEX_NONE, 0, 0, 0, {}, 0);
	}

	/** The methods of the remaining records, joined with ", ". */
	FString Methods(const FExecutionCase& Case, const FHtnExecutablePlan& Plan)
	{
		TArray<FString> Ids;
		for (const FHtnMethodDecomposition& Record : Plan.GetRemainingDecompositions())
		{
			Ids.Add(Case.MethodId(Record.GetMethod()));
		}
		return FString::Join(Ids, TEXT(", "));
	}
} // namespace UE::HtnGraph::Private::ExecutablePlanSpec

BEGIN_DEFINE_SPEC(FHtnExecutablePlanSpec, "HtnGraph.Core.ExecutablePlan", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)
END_DEFINE_SPEC(FHtnExecutablePlanSpec)

void FHtnExecutablePlanSpec::Define()
{
	using namespace UE::HtnGraph::Private::ExecutablePlanSpec;
	using namespace UE::HtnGraph::Private::ExecutionTests;

	It(TEXT("Empty_IsComplete_ReturnsTrue"), [this]()
	{
		TestTrue(TEXT("Complete"), FHtnExecutablePlan().IsComplete());
	});

	It(TEXT("Empty_Current_IsNull"), [this]()
	{
		TestEqual(TEXT("Current"), FHtnExecutablePlan().GetCurrent(), INDEX_NONE);
	});

	It(TEXT("Make_NewPlan_CursorIsZero"), [this]()
	{
		TestEqual(TEXT("Cursor"), CaseSeven().Plan().GetExecutedCount(), 0);
	});

	It(TEXT("Make_NewPlan_CurrentNotStarted"), [this]()
	{
		const FExecutionCase Case = CaseSeven();
		TestTrue(TEXT("Not started"), Case.IsValid() && !Case.Plan().IsCurrentStarted());
	});

	It(TEXT("Make_SpanBeyondTasks_ReturnsInvalidArgumentError"), [this]()
	{
		const FExecutionCase Case = CaseSeven();
		const THtnResult<FHtnExecutablePlan> Plan = Case.IsValid() ? FHtnExecutablePlan::Make(Case.Domain.ToSharedRef(), {Case.Tasks[0]}, {Case.Records[2]})
		                                                           : THtnResult<FHtnExecutablePlan>(MakeError(FHtnError::Make(EHtnErrorKind::InvalidOperation, Case.Error)));
		TestEqual(TEXT("Error"), Plan.HasError() ? Plan.GetError().ToString() : FString(TEXT("no error")),
		          FString(TEXT("InvalidArgument: Decomposition of method 'strike_target.strike' spans [1,2) outside a plan of 1 tasks.")));
	});

	It(TEXT("Advance_MovesCursorByOne"), [this]()
	{
		TestEqual(TEXT("Cursor"), CaseSeven().Plan().Advance().GetExecutedCount(), 1);
	});

	It(TEXT("Advance_ResetsCurrentStarted"), [this]()
	{
		TestFalse(TEXT("Started"), CaseSeven().Plan().StartCurrent().Advance().IsCurrentStarted());
	});

	It(TEXT("Advance_LeavesReceiverUnchanged"), [this]()
	{
		const FHtnExecutablePlan Plan = CaseSeven().Plan();
		static_cast<void>(Plan.Advance());
		TestEqual(TEXT("Cursor"), Plan.GetExecutedCount(), 0);
	});

	It(TEXT("StartCurrent_SetsCurrentStarted"), [this]()
	{
		TestTrue(TEXT("Started"), CaseSeven().Plan().StartCurrent().IsCurrentStarted());
	});

	It(TEXT("RemainingTasks_AfterAdvance_StartsAtCursor"), [this]()
	{
		const FExecutionCase Case = CaseSeven();
		const FHtnExecutablePlan Plan = Case.Plan().Advance();
		TestTrue(TEXT("Remaining"), Case.IsValid() && Plan.GetRemainingTasks().Num() == 1 && Plan.GetRemainingTasks()[0] == Case.Tasks[1]);
	});

	It(TEXT("RemainingDecompositions_SpanBeforeCursor_IsDropped"), [this]()
	{
		const FExecutionCase Case = CaseSeven();
		TestEqual(TEXT("Methods"), Case.IsValid() ? Methods(Case, Case.Plan().Advance()) : Case.Error, FString(TEXT("ensure_armed.already_armed, strike_target.strike")));
	});

	It(TEXT("RemainingDecompositions_EmptySpanAtCursor_IsKept"), [this]()
	{
		const FExecutionCase Case = CaseSeven();
		TestEqual(TEXT("Record"), Case.IsValid() ? Case.RecordText(Find(Case, Case.Plan().Advance(), TEXT("ensure_armed.already_armed"))) : Case.Error,
		          FString(TEXT("ensure_armed.already_armed [0,0) depth 0 closed")));
	});

	It(TEXT("RemainingDecompositions_EmptySpanAtCursor_IsNotOpened"), [this]()
	{
		const FExecutionCase Case = CaseSeven();
		TestTrue(TEXT("Not opened"), Case.IsValid() && !Find(Case, Case.Plan().Advance().StartCurrent(), TEXT("ensure_armed.already_armed")).IsOpened());
	});

	It(TEXT("RemainingDecompositions_EmptySpanBeforeCursor_IsDropped"), [this]()
	{
		const FExecutionCase Case = CaseSeven();
		TestTrue(TEXT("Empty"), Case.IsValid() && Case.Plan().Advance().Advance().GetRemainingDecompositions().IsEmpty());
	});

	It(TEXT("RemainingDecompositions_SpanStartingAtStartedCursor_IsOpened"), [this]()
	{
		const FExecutionCase Case = CaseSeven();
		TestTrue(TEXT("Opened"), Case.IsValid() && Find(Case, Case.Plan().StartCurrent(), TEXT("approach.walk")).IsOpened());
	});

	It(TEXT("RemainingDecompositions_SpanStartingAtUnstartedCursor_IsNotOpened"), [this]()
	{
		const FExecutionCase Case = CaseSeven();
		TestTrue(TEXT("Not opened"), Case.IsValid() && !Find(Case, Case.Plan(), TEXT("approach.walk")).IsOpened());
	});

	It(TEXT("RemainingDecompositions_SpanStartedBeforeCursor_IsOpened"), [this]()
	{
		const FExecutionCase Case = CaseTen();
		const TArray<FHtnMethodDecomposition> Records = Case.Plan().Advance().GetRemainingDecompositions();
		TestTrue(TEXT("Opened"), Case.IsValid() && !Records.IsEmpty() && !Records.ContainsByPredicate([](const FHtnMethodDecomposition& Record)
		{
			return !Record.IsOpened();
		}));
	});

	It(TEXT("RemainingDecompositions_SpanStartingAfterCursor_IsNotOpened"), [this]()
	{
		const FExecutionCase Case = CaseSeven();
		TestTrue(TEXT("Not opened"), Case.IsValid() && !Find(Case, Case.Plan().StartCurrent(), TEXT("strike_target.strike")).IsOpened());
	});

	It(TEXT("RemainingDecompositions_NestedSpans_RebasedToZero"), [this]()
	{
		const FExecutionCase Case = CaseTen();
		TestEqual(TEXT("Records"), Case.IsValid() ? Case.RecordsText(Case.Plan().Advance().GetRemainingDecompositions()) : Case.Error,
		          FString(TEXT("check_area.sweep [0,1) depth 1 opened; patrol.night_shift [0,1) depth 0 opened")));
	});

	It(TEXT("RemainingDecompositions_NestedSpans_BothOpened"), [this]()
	{
		const FExecutionCase Case = CaseTen();
		const TArray<FHtnMethodDecomposition> Records = Case.Plan().Advance().GetRemainingDecompositions();
		const int32 Opened = Records.FilterByPredicate([](const FHtnMethodDecomposition& Record)
		{
			return Record.IsOpened();
		}).Num();
		TestEqual(TEXT("Opened"), Opened, 2);
	});

	It(TEXT("RemainingDecompositions_KeepsPlannerOrder"), [this]()
	{
		const FExecutionCase Case = CaseTen();
		TestEqual(TEXT("Methods"), Case.IsValid() ? Methods(Case, Case.Plan()) : Case.Error, FString(TEXT("check_area.sweep, patrol.night_shift")));
	});

	It(TEXT("FromResult_MovesTasksAndRecords"), [this]()
	{
		const FExecutionCase Case = PlannedCaseTen();
		FHtnPlanningResult Result(Case.Domain.ToSharedRef(), FHtnNativeWorldState(Case.Domain.ToSharedRef()));
		Result.Tasks = Case.Tasks;
		Result.Decompositions = Case.Records;
		const FHtnMethodDecomposition* RecordData = Result.Decompositions.GetData();
		const FHtnExecutablePlan Plan = FHtnExecutablePlan::FromResult(MoveTemp(Result));
		const TArray<int32> Tasks(Plan.GetTasks().GetData(), Plan.GetTasks().Num());
		const TArray<FHtnMethodDecomposition> Records(Plan.GetDecompositions().GetData(), Plan.GetDecompositions().Num());
		TestTrue(TEXT("Moved"), Case.IsValid() && Plan.GetDecompositions().GetData() == RecordData && Tasks == Case.Tasks && Records == Case.Records);
	});

	It(TEXT("RemainingDecompositions_CaseSevenWalkThrough_HoldsAtEveryCursorState"), [this]()
	{
		const FExecutionCase Case = CaseSeven();
		const FHtnExecutablePlan Zero = Case.Plan();
		const FHtnExecutablePlan One = Zero.StartCurrent().Advance();
		const FHtnExecutablePlan Two = One.StartCurrent().Advance();
		const TArray<FString> States = {Case.RecordsText(Zero.GetRemainingDecompositions()), Case.RecordsText(Zero.StartCurrent().GetRemainingDecompositions()),
		                                Case.RecordsText(One.GetRemainingDecompositions()), Case.RecordsText(One.StartCurrent().GetRemainingDecompositions()),
		                                Case.RecordsText(Two.GetRemainingDecompositions()) + (Two.IsComplete() ? TEXT("complete") : TEXT("incomplete"))};
		TestEqual(TEXT("States"), FString::Join(States, TEXT(" | ")),
		          FString(TEXT("approach.walk [0,1) depth 0 closed; ensure_armed.already_armed [1,1) depth 0 closed; strike_target.strike [1,2) depth 0 closed | ")
		                      TEXT("approach.walk [0,1) depth 0 opened; ensure_armed.already_armed [1,1) depth 0 closed; strike_target.strike [1,2) depth 0 closed | ")
		                          TEXT("ensure_armed.already_armed [0,0) depth 0 closed; strike_target.strike [0,1) depth 0 closed | ")
		                              TEXT("ensure_armed.already_armed [0,0) depth 0 closed; strike_target.strike [0,1) depth 0 opened | complete")));
	});

	It(TEXT("Advance_LargePlan_SharesTaskArray"), [this]()
	{
		const FExecutionCase Case = CaseSeven();
		TArray<int32> Tasks;
		Tasks.Init(Case.IsValid() ? Case.Tasks[0] : 0, 10000);
		const THtnResult<FHtnExecutablePlan> Made = Case.IsValid() ? FHtnExecutablePlan::Make(Case.Domain.ToSharedRef(), MoveTemp(Tasks), {})
		                                                           : THtnResult<FHtnExecutablePlan>(MakeError(FHtnError::Make(EHtnErrorKind::InvalidOperation, Case.Error)));
		const FHtnExecutablePlan Plan = Made.HasValue() ? Made.GetValue() : FHtnExecutablePlan();
		const FHtnExecutablePlan Next = Plan.Advance();
		TestTrue(TEXT("Shared"), Next.GetTasks().GetData() == Plan.GetTasks().GetData() && Next.GetRemainingTasks().GetData() == Plan.GetTasks().GetData() + 1);
	});

	It(TEXT("GetDomain_NonEmptyPlan_KeepsDomainAlive"), [this]()
	{
		FHtnExecutablePlan Plan;
		TWeakPtr<const FHtnNativeDomain> Weak;
		{
			const FExecutionCase Case = CaseSeven();
			Weak = Case.Domain;
			Plan = Case.Plan();
		}
		TestTrue(TEXT("Alive"), Weak.IsValid() && Plan.GetDomain() == Weak.Pin() && Plan.GetDomain()->GetPrimitives()[Plan.GetCurrent()].Id == FName(TEXT("walk")));
	});

	It(TEXT("DefaultConstructed_IsComplete"), [this]()
	{
		const FHtnExecutablePlan Plan;
		TestTrue(TEXT("Empty"), Plan.IsComplete() && !Plan.GetDomain().IsValid() && Plan.GetTasks().IsEmpty() && Plan.GetRemainingDecompositions().IsEmpty());
	});
}
