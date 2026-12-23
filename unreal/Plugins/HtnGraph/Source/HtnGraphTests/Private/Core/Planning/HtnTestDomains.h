#pragma once

#include "Containers/Array.h"
#include "Containers/ArrayView.h"
#include "Containers/UnrealString.h"
#include "HtnError.h"
#include "Native/HtnNativeCompoundBuilder.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeDomainBuilder.h"
#include "Native/HtnNativeMethod.h"
#include "Native/HtnNativeMethodBuilder.h"
#include "Native/HtnNativeWorldState.h"
#include "Native/HtnNativeWorldStateView.h"
#include "Planning/HtnMethodSelectionStrategy.h"
#include "Templates/SharedPointer.h"
#include "Templates/UniquePtr.h"
#include "UObject/NameTypes.h"
#include "World/HtnWorldValue.h"

namespace UE::HtnGraph::Private::PlanningTests
{
	/**
	 * Small domains for the strategy specs (the C# TestDomains): one compound with its methods, a state of the
	 * domain, and the compound's methods in port order.
	 */
	struct FStrategyDomain
	{
		TSharedPtr<const FHtnNativeDomain> Domain;
		TUniquePtr<FHtnNativeWorldState> State;
		int32 Compound = INDEX_NONE;
		TArray<int32> Methods;
		/** Why the domain did not build; empty when it did. */
		FString Error;

		/** One compound "pick" with methods pick.m0 ... pick.m(Count-1), each calling primitive step<i>; Keys are interned. */
		static FStrategyDomain Pick(const int32 Count, const TArray<FName>& Keys = {})
		{
			FHtnNativeDomainBuilder Builder(TEXT("Test"), TEXT("test"));
			for (const FName Key : Keys)
			{
				Builder.Key(Key);
			}
			FHtnNativeCompoundBuilder Pick = Builder.Compound(TEXT("Pick"), TEXT("pick"));
			for (int32 Index = 0; Index < Count; ++Index)
			{
				Pick.Method(FString::Printf(TEXT("M%d"), Index), FName(*FString::Printf(TEXT("pick.m%d"), Index)))
				    .Action(FString::Printf(TEXT("Step %d"), Index), FName(*FString::Printf(TEXT("step%d"), Index)));
			}
			return Finish(Builder, TEXT("pick"));
		}

		/** One compound whose methods "<Compound>.<Name>" have no subtasks (C# conformance case 9). */
		static FStrategyDomain Named(const TCHAR* CompoundId, const TArray<FString>& Names, const TArray<FName>& Keys = {})
		{
			FHtnNativeDomainBuilder Builder(TEXT("Test"), TEXT("test"));
			for (const FName Key : Keys)
			{
				Builder.Key(Key);
			}
			FHtnNativeCompoundBuilder Declared = Builder.Compound(CompoundId, FName(CompoundId));
			for (const FString& Name : Names)
			{
				Declared.Method(Name, FName(*(FString(CompoundId) + TEXT(".") + Name)));
			}
			return Finish(Builder, CompoundId);
		}

		bool IsValid() const { return Domain.IsValid(); }

		/** Orders Input (every method by default) with Strategy: the method IDs joined with ", ", or the error text. */
		FString OrderText(IHtnMethodSelectionStrategy& Strategy, const TArray<int32>* Input = nullptr, const int32 Depth = 0) const
		{
			TArray<int32> Ordered;
			const FHtnVoidResult Result = Strategy.OrderMethods(*Domain, Compound, Input != nullptr ? *Input : Methods, Depth, State->GetView(), Ordered);
			if (Result.HasError())
			{
				return Result.GetError().ToString();
			}
			TArray<FString> Ids;
			for (const int32 Method : Ordered)
			{
				Ids.Add(Domain->GetMethods()[Method].Id.ToString());
			}
			return FString::Join(Ids, TEXT(", "));
		}

		/** "a | b | c": the orders of several calls. */
		static FString JoinOrders(const TArray<FString>& Orders) { return FString::Join(Orders, TEXT(" | ")); }

		/** Values as "0.9, 0.1, 0.5" (shortest round-trip text). */
		static FString Values(const TConstArrayView<double> Values)
		{
			TArray<FString> Texts;
			for (const double Value : Values)
			{
				Texts.Add(FString::Printf(TEXT("%.17g"), Value));
			}
			return FString::Join(Texts, TEXT(", "));
		}

		/** Indices as "0, 1, 2". */
		static FString Indices(const TConstArrayView<int32> Indices)
		{
			TArray<FString> Texts;
			for (const int32 Index : Indices)
			{
				Texts.Add(FString::FromInt(Index));
			}
			return FString::Join(Texts, TEXT(", "));
		}

	private:
		static FStrategyDomain Finish(FHtnNativeDomainBuilder& Builder, const TCHAR* CompoundId)
		{
			FStrategyDomain Result;
			THtnResult<TSharedRef<const FHtnNativeDomain>> Built = Builder.Build();
			if (Built.HasError())
			{
				Result.Error = Built.GetError().ToString();
				return Result;
			}
			Result.Domain = Built.StealValue();
			Result.State = MakeUnique<FHtnNativeWorldState>(Result.Domain.ToSharedRef());
			Result.Compound = Result.Domain->FindCompound(FName(CompoundId));
			for (const FHtnNativeMethod& Method : Result.Domain->GetMethods())
			{
				if (Method.Compound == Result.Compound)
				{
					Result.Methods.Add(Method.Index);
				}
			}
			return Result;
		}
	};
} // namespace UE::HtnGraph::Private::PlanningTests
