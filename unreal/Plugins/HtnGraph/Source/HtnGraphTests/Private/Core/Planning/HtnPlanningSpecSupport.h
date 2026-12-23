#pragma once

#include "Containers/Array.h"
#include "Containers/UnrealString.h"
#include "Core/Planning/HtnStubStrategies.h"
#include "Core/Planning/HtnTestDomains.h"
#include "Planning/HtnDepthFirstStrategy.h"
#include "Planning/HtnPlanner.h"
#include "Templates/SharedPointer.h"

namespace UE::HtnGraph::Private::PlanningTests
{
	/** Options with a depth limit known to be valid. */
	inline FHtnPlannerOptions Depth(const int32 MaxDepth)
	{
		THtnResult<FHtnPlannerOptions> Options = FHtnPlannerOptions::Make(MaxDepth);
		return Options.HasValue() ? Options.GetValue() : FHtnPlannerOptions();
	}

	/** A planner of a built domain. */
	inline FHtnPlanner MakePlanner(const FPlanDomain& Domain, TSharedRef<IHtnMethodSelectionStrategy> Strategy = MakeShared<FHtnDepthFirstStrategy>(),
	                               const FHtnPlannerOptions Options = FHtnPlannerOptions())
	{
		return FHtnPlanner(Domain.Domain.ToSharedRef(), MoveTemp(Strategy), Options);
	}

	/** The roots with these IDs. */
	inline TArray<FHtnNativeTaskRef> Roots(const FPlanDomain& Domain, const TArray<FName>& Ids)
	{
		TArray<FHtnNativeTaskRef> Result;
		for (const FName Id : Ids)
		{
			Result.Add(Domain.Task(Id));
		}
		return Result;
	}

	/** "m [s,e) depth d" (C# MethodDecomposition.ToString). */
	inline FString RecordText(const FPlanDomain& Domain, const FHtnMethodDecomposition& Record)
	{
		return FString::Printf(TEXT("%s [%d,%d) depth %d"), *Domain.Domain->GetMethods()[Record.GetMethod()].Id.ToString(), Record.GetStartIndex(),
		                       Record.GetEndIndex(), Record.GetDepth());
	}

	/** Every record's text joined with " | ". */
	inline FString RecordsText(const FPlanDomain& Domain, const TArray<FHtnMethodDecomposition>& Records)
	{
		TArray<FString> Texts;
		for (const FHtnMethodDecomposition& Record : Records)
		{
			Texts.Add(RecordText(Domain, Record));
		}
		return FString::Join(Texts, TEXT(" | "));
	}

	/** The record at depth 0, or null. */
	inline const FHtnMethodDecomposition* RootRecord(const FHtnPlanningResult& Result)
	{
		return Result.Decompositions.FindByPredicate([](const FHtnMethodDecomposition& Record)
		{
			return Record.GetDepth() == 0;
		});
	}

	/** The calls of a recording strategy: "task[ids]@depth" joined with " ". */
	inline FString CallsText(const FRecordingStrategy& Strategy)
	{
		TArray<FString> Texts;
		for (const FStrategyCall& Call : Strategy.Calls)
		{
			Texts.Add(FString::Printf(TEXT("%s[%s]@%d"), *Call.Task, *Call.Feasible, Call.Depth));
		}
		return FString::Join(Texts, TEXT(" "));
	}
} // namespace UE::HtnGraph::Private::PlanningTests
