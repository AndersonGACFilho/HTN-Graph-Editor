#include "Planning/HtnDeclaredHeuristicStrategy.h"

#include "Native/HtnNativeDomain.h"
#include "Planning/HtnStrategyOrdering.h"

#include <string>
#include <vector>

/** The core strategy, the key of each key score (to name a missing key), and the last error record. */
struct FHtnDeclaredHeuristicStrategy::FImpl
{
	htn::DeclaredHeuristicStrategy Strategy;
	TMap<FName, FName> ScoreKeys;
	TOptional<FHtnError> ScoreError;
	htn::ErrorInfo Error;
};

FHtnDeclaredHeuristicStrategy::FHtnDeclaredHeuristicStrategy(const TMap<FName, FHtnMethodScore>& Scores) : Impl(MakePimpl<FImpl>())
{
	using namespace UE::HtnGraph::Private;
	for (const TPair<FName, FHtnMethodScore>& Entry : Scores)
	{
		checkf(!FNativeAccess::IsUnbound(Entry.Value), TEXT("Score of method '%s' is null."), *Entry.Key.ToString());
		htn::ErrorInfo Error;
		const htn::Status Status = Impl->Strategy.add(ToUtf8(Entry.Key), FNativeAccess::Score(Entry.Value), Error);
		checkf(Status == htn::Status::Ok, TEXT("%s"), *FromUtf8(Error.message));
		const FName Key = FNativeAccess::ScoreKey(Entry.Value);
		if (!Key.IsNone())
		{
			Impl->ScoreKeys.Add(Entry.Key, Key);
		}
	}
}

FHtnDeclaredHeuristicStrategy::FHtnDeclaredHeuristicStrategy(FHtnDeclaredHeuristicStrategy&& Other) = default;
FHtnDeclaredHeuristicStrategy& FHtnDeclaredHeuristicStrategy::operator=(FHtnDeclaredHeuristicStrategy&& Other) = default;
FHtnDeclaredHeuristicStrategy::~FHtnDeclaredHeuristicStrategy() = default;

TArray<FName> FHtnDeclaredHeuristicStrategy::GetScoredMethodIds() const
{
	using namespace UE::HtnGraph::Private;
	checkf(Impl.IsValid(), TEXT("The strategy was moved from."));
	TArray<FName> Ids;
	for (const std::string& Id : Impl->Strategy.scored_method_ids())
	{
		Ids.Add(NameFromUtf8(Id));
	}
	return Ids;
}

TArray<FName> FHtnDeclaredHeuristicStrategy::FindUnknownMethodIds(const FHtnNativeDomain& Domain) const
{
	using namespace UE::HtnGraph::Private;
	checkf(Impl.IsValid(), TEXT("The strategy was moved from."));
	std::vector<std::string> Unknown;
	Impl->Strategy.find_unknown_method_ids(FNativeAccess::Native(Domain), Unknown);
	TArray<FName> Ids;
	for (const std::string& Id : Unknown)
	{
		Ids.Add(NameFromUtf8(Id));
	}
	return Ids;
}

FHtnVoidResult FHtnDeclaredHeuristicStrategy::OrderMethods(const FHtnNativeDomain& Domain, const int32 Compound, const TConstArrayView<int32> FeasibleMethods,
                                                           const int32 Depth, const FHtnNativeWorldStateView& State, TArray<int32>& OutOrdered)
{
	using namespace UE::HtnGraph::Private;
	checkf(Impl.IsValid(), TEXT("The strategy was moved from."));
	Impl->ScoreError.Reset();
	FCallContext Context{&Domain.GetKeys(), &Impl->ScoreError};
	FHtnVoidResult Result = OrderWithCore(Impl->Strategy, Domain, Compound, FeasibleMethods, Depth, State, OutOrdered, Context, Impl->Error);
	if (Result.HasError() && Result.GetError().Kind == EHtnErrorKind::MissingWorldKey && Impl->Error.element >= 0)
	{
		// A key the domain never interned has no id; the score names it.
		const FName* Key = Impl->ScoreKeys.Find(Domain.GetMethods()[Impl->Error.element].Id);
		if (Key != nullptr)
		{
			FHtnError Error = Result.StealError();
			Error.Key = *Key;
			return MakeError(MoveTemp(Error));
		}
	}
	return Result;
}

TConstArrayView<double> FHtnDeclaredHeuristicStrategy::GetLastScores() const
{
	checkf(Impl.IsValid(), TEXT("The strategy was moved from."));
	const std::span<const double> Scores = Impl->Strategy.last_scores();
	return TConstArrayView<double>(Scores.data(), static_cast<int32>(Scores.size()));
}
