// The generator of the random strategy reproduces .NET's seeded System.Random. The expected values
// are the bits of `new System.Random(seed).NextDouble()`, printed by a C# program on .NET 10
// (dotnet 10.0.114, Linux x64); the Unity parity tests compare the same generator with Unity's Mono
// System.Random (StrategyParityTests).
#include <bit>
#include <cstdint>
#include <limits>
#include <vector>

#include "htn/strategies.hpp"
#include "test_framework.hpp"

using htn::SystemRandom;

namespace {

std::vector<uint64_t> first_draws(int32_t seed, int count = 5) {
    SystemRandom random(seed);
    std::vector<uint64_t> out;
    for (int i = 0; i < count; ++i) {
        out.push_back(std::bit_cast<uint64_t>(random.next_double()));
    }
    return out;
}

uint64_t draw_number(int32_t seed, int number) {
    SystemRandom random(seed);
    double value = 0.0;
    for (int i = 0; i < number; ++i) {
        value = random.next_double();
    }
    return std::bit_cast<uint64_t>(value);
}

}  // namespace

HTN_TEST(NextDouble_Seed0_MatchesSystemRandom) {
    HTN_CHECK(first_draws(0)
              == (std::vector<uint64_t>{0x3FE73D6286AE7AC5, 0x3FEA278783344F0F, 0x3FE893A451B12749, 0x3FE1DC74DBE3B8EA,
                                        0x3FCA5F4B5D34BE97}));
}

HTN_TEST(NextDouble_Seed1_MatchesSystemRandom) {
    HTN_CHECK(first_draws(1)
              == (std::vector<uint64_t>{0x3FCFD45F463FA8BF, 0x3FBC59B7A038B36F, 0x3FDDE380C33BC702, 0x3FE8B0FB20B161F6,
                                        0x3FE50A65102A14CA}));
}

HTN_TEST(NextDouble_Seed42_MatchesSystemRandom) {
    HTN_CHECK(first_draws(42)
              == (std::vector<uint64_t>{0x3FE56120CFAAC242, 0x3FC2094017241280, 0x3FC010FBBA2021F7, 0x3FE0BA7C25A174F8,
                                        0x3FC58F40AE2B1E81}));
}

HTN_TEST(NextDouble_SeedIntMax_MatchesSystemRandom) {
    // The table's first entry is negative here, so the seeding relies on C#'s wrapping int arithmetic.
    HTN_CHECK(first_draws(std::numeric_limits<int32_t>::max())
              == (std::vector<uint64_t>{0x3FE73D6286AE7AC5, 0x3FEA278783344F0F, 0x3FE893A453312749, 0x3FE1DC74DBE3B8EA,
                                        0x3FCA5F4B5D34BE97}));
}

HTN_TEST(NextDouble_SeedIntMin_MatchesSystemRandom) {
    // System.Random takes int.MaxValue for int.MinValue, whose absolute value does not exist.
    HTN_CHECK(first_draws(std::numeric_limits<int32_t>::min()) == first_draws(std::numeric_limits<int32_t>::max()));
}

HTN_TEST(NextDouble_NegativeSeed_EqualsItsAbsoluteValue) { HTN_CHECK(first_draws(-42) == first_draws(42)); }

HTN_TEST(NextDouble_Seed7_MatchesSystemRandom) {
    HTN_CHECK(first_draws(7)
              == (std::vector<uint64_t>{0x3FD886AF25B10D5E, 0x3FEBE15398F7C2A7, 0x3FE52668C12A4CD2, 0x3FAAC20BD8358418,
                                        0x3FD773A4CAAEE74A}));
}

HTN_TEST(NextDouble_Seed42TenThousandthDraw_MatchesSystemRandom) {
    HTN_CHECK(draw_number(42, 10000) == 0x3FDCE669E339CCD4);
}

HTN_TEST(NextDouble_SeedIntMinTenThousandthDraw_MatchesSystemRandom) {
    HTN_CHECK(draw_number(std::numeric_limits<int32_t>::min(), 10000) == 0x3FCEC1D3C33D83A8);
}

HTN_TEST(NextDouble_ManyDraws_StayInTheUnitInterval) {
    SystemRandom random(123);
    bool inside = true;
    for (int i = 0; i < 100000; ++i) {
        const double value = random.next_double();
        inside = inside && value >= 0.0 && value < 1.0;
    }

    HTN_CHECK(inside);
}
