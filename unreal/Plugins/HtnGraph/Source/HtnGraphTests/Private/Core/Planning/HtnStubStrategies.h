#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "Containers/UnrealString.h"
#include "HtnError.h"
#include "Native/HtnNativeDomain.h"
#include "Planning/HtnMethodSelectionStrategy.h"
#include "Templates/Function.h"

namespace UE::HtnGraph::Private::PlanningTests
{
	/** Returns the feasible methods in reverse order (C# ReverseStrategy). */
	class FReverseStrategy final : public IHtnMethodSelectionStrategy
	{
	public:
		virtual FHtnVoidResult OrderMethods(const FHtnNativeDomain&, int32, const TConstArrayView<int32> FeasibleMethods, int32, const FHtnNativeWorldStateView&,
		                                    TArray<int32>& OutOrdered) override
		{
			OutOrdered.Reset();
			for (int32 Index = FeasibleMethods.Num() - 1; Index >= 0; --Index)
			{
				OutOrdered.Add(FeasibleMethods[Index]);
			}
			return MakeValue();
		}

		virtual FString GetDebugName() const override { return TEXT("ReverseStrategy"); }
	};

	/** Drops the first feasible method (C# DropFirstStrategy). */
	class FDropFirstStrategy final : public IHtnMethodSelectionStrategy
	{
	public:
		virtual FHtnVoidResult OrderMethods(const FHtnNativeDomain&, int32, const TConstArrayView<int32> FeasibleMethods, int32, const FHtnNativeWorldStateView&,
		                                    TArray<int32>& OutOrdered) override
		{
			OutOrdered.Reset();
			for (int32 Index = 1; Index < FeasibleMethods.Num(); ++Index)
			{
				OutOrdered.Add(FeasibleMethods[Index]);
			}
			return MakeValue();
		}

		virtual FString GetDebugName() const override { return TEXT("DropFirstStrategy"); }
	};

	/** Repeats the first feasible method in place of the second (C# DuplicateFirstStrategy); keeps the default name. */
	class FDuplicateFirstStrategy final : public IHtnMethodSelectionStrategy
	{
	public:
		virtual FHtnVoidResult OrderMethods(const FHtnNativeDomain&, int32, const TConstArrayView<int32> FeasibleMethods, int32, const FHtnNativeWorldStateView&,
		                                    TArray<int32>& OutOrdered) override
		{
			OutOrdered = TArray<int32>(FeasibleMethods.GetData(), FeasibleMethods.Num());
			if (OutOrdered.Num() > 1)
			{
				OutOrdered[1] = OutOrdered[0];
			}
			return MakeValue();
		}
	};

	/** Fails every call with an error (the counterpart of a strategy that throws). */
	class FFailingStrategy final : public IHtnMethodSelectionStrategy
	{
	public:
		virtual FHtnVoidResult OrderMethods(const FHtnNativeDomain&, int32, TConstArrayView<int32>, int32, const FHtnNativeWorldStateView&, TArray<int32>& OutOrdered) override
		{
			OutOrdered.Reset();
			return MakeError(FHtnError::Make(EHtnErrorKind::InvalidOperation, TEXT("strategy failed")));
		}
	};

	/** One call a recording strategy received. */
	struct FStrategyCall
	{
		FString Task;
		FString Feasible;
		int32 Depth = 0;
	};

	/** Records every call and keeps port order (C# RecordingStrategy). */
	class FRecordingStrategy final : public IHtnMethodSelectionStrategy
	{
	public:
		TArray<FStrategyCall> Calls;

		virtual FHtnVoidResult OrderMethods(const FHtnNativeDomain& Domain, const int32 Compound, const TConstArrayView<int32> FeasibleMethods, const int32 Depth,
		                                    const FHtnNativeWorldStateView&, TArray<int32>& OutOrdered) override
		{
			TArray<FString> Ids;
			for (const int32 Method : FeasibleMethods)
			{
				Ids.Add(Domain.GetMethods()[Method].Id.ToString());
			}
			Calls.Add({Domain.GetCompounds()[Compound].Id.ToString(), FString::Join(Ids, TEXT(", ")), Depth});
			OutOrdered = TArray<int32>(FeasibleMethods.GetData(), FeasibleMethods.Num());
			return MakeValue();
		}
	};
} // namespace UE::HtnGraph::Private::PlanningTests
