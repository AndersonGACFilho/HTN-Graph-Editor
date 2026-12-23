#include "Planning/HtnMethodScore.h"

#include "Native/HtnNativeAccess.h"
#include "Native/HtnNativeWorldStateView.h"

#include <memory>
#include <string>

namespace UE::HtnGraph::Private
{
	namespace
	{
		/** A score written as a TFunction; its error goes to the call context and the core sees a failure. */
		class FScoreFunctionLogic final : public htn::ScoreLogic
		{
		public:
			explicit FScoreFunctionLogic(FHtnMethodScoreFunction InFunction) : Function(MoveTemp(InFunction)) {}

			int32_t score(const htn::WorldState& State, void* Context, double& Out) const override
			{
				const FCallContext* Call = static_cast<const FCallContext*>(Context);
				if (Call == nullptr || Call->Keys == nullptr)
				{
					return -1;
				}
				THtnResult<double> Result = Function(FNativeAccess::MakeView(State, *Call->Keys));
				if (Result.HasError())
				{
					if (Call->Error != nullptr && !Call->Error->IsSet())
					{
						Call->Error->Emplace(Result.StealError());
					}
					return -1;
				}
				Out = Result.GetValue();
				return 0;
			}

		private:
			FHtnMethodScoreFunction Function;
		};
	} // namespace

	htn::MethodScore FNativeAccess::Score(const FHtnMethodScore& Score)
	{
		switch (Score.Kind)
		{
		case FHtnMethodScore::EKind::Constant:
			return htn::MethodScore::constant(Score.Value);
		case FHtnMethodScore::EKind::Key:
		{
			htn::MethodScore Core;
			htn::ErrorInfo Error;
			const htn::Status Status = htn::MethodScore::from_key(ToUtf8(Score.Key), Core, Error);
			checkf(Status == htn::Status::Ok, TEXT("A score key must not be blank."));
			return Core;
		}
		case FHtnMethodScore::EKind::Function:
			break;
		}
		checkf(static_cast<bool>(Score.Function), TEXT("The score function is not bound."));
		return htn::MethodScore::from_logic(std::make_shared<const FScoreFunctionLogic>(Score.Function));
	}
} // namespace UE::HtnGraph::Private

FHtnMethodScore::FHtnMethodScore(FHtnMethodScoreFunction InFunction) : Kind(EKind::Function), Function(MoveTemp(InFunction)) {}

THtnResult<double> FHtnMethodScore::Evaluate(const FHtnNativeWorldStateView& State) const
{
	using namespace UE::HtnGraph::Private;
	if (Kind == EKind::Function)
	{
		checkf(static_cast<bool>(Function), TEXT("The score function is not bound."));
		return Function(State);
	}
	const htn::MethodScore Core = FNativeAccess::Score(*this);
	double Score = 0.0;
	htn::ErrorInfo Error;
	if (Core.evaluate(FNativeAccess::Native(State), nullptr, Score, Error) != htn::Status::Ok)
	{
		FHtnError Result = ToHtnError(Error, nullptr, &FNativeAccess::Keys(State));
		if (Result.Kind == EHtnErrorKind::MissingWorldKey)
		{
			Result.Key = Key;
		}
		return MakeError(MoveTemp(Result));
	}
	return MakeValue(Score);
}

FHtnMethodScore FHtnMethodScores::Constant(const double Value)
{
	FHtnMethodScore Score;
	Score.Kind = FHtnMethodScore::EKind::Constant;
	Score.Value = Value;
	return Score;
}

FHtnMethodScore FHtnMethodScores::FromKey(const FName Key)
{
	checkf(!Key.IsNone(), TEXT("FHtnMethodScores::FromKey requires a key."));
	FHtnMethodScore Score;
	Score.Kind = FHtnMethodScore::EKind::Key;
	Score.Key = Key;
	return Score;
}
