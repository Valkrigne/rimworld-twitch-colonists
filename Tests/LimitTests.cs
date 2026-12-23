using System.Collections.Generic;
using Xunit;

namespace TwitchColonists.Tests
{
    /// <summary>Each tier has its own limit (<see cref="RewardTier.max"/>), counted per tier, not per kind of reward.</summary>
    public class LimitTests
    {
        private static bool NeedsManual(int points, List<RewardTier> tiers)
        {
            var options = TwitchRewards.Options(points, tiers, out bool overLimit);
            return TwitchRewards.NeedsManual(options, overLimit);
        }

        private static bool OverLimit(int points, List<RewardTier> tiers)
        {
            TwitchRewards.Options(points, tiers, out bool overLimit);
            return overLimit;
        }

        [Theory]
        [InlineData(10, false)] // 10 colonists at most: the defaults' limit
        [InlineData(11, true)]
        public void OverATiersLimit_NeedsManual(int points, bool manual) =>
            Assert.Equal(manual, NeedsManual(points, new List<RewardTier> { new RewardTier(1, RewardKind.Pawn) }));

        [Fact]
        public void TenSubs_AreOfferedAsButtons() =>
            Assert.False(NeedsManual(10, TwitchRewardsSettings.DefaultTiers()));

        [Fact]
        public void AnExcessiveMix_NeedsManual() =>
            Assert.True(NeedsManual(15, TwitchRewardsSettings.DefaultTiers())); // 15 colonists

        [Fact]
        public void TooManyMixes_NeedManual_EvenWithoutLimits()
        {
            List<RewardTier> tiers = TwitchRewardsSettings.DefaultTiers();
            tiers.ForEach(t => t.max = 0);
            Assert.False(OverLimit(30, tiers)); // 7 mixes
            Assert.True(NeedsManual(30, tiers));
        }

        [Fact]
        public void ZeroLimit_MeansNoLimit() =>
            Assert.False(OverLimit(500, new List<RewardTier> { new RewardTier(1, RewardKind.Pawn) { max = 0 } }));

        [Fact]
        public void TiersOfOneKind_HaveTheirOwnLimits()
        {
            // 7 points offer 2+1, 1+4 and 0+7 raids: up to 7 raids in all, but neither tier goes over its own limit.
            var tiers = new List<RewardTier>
            {
                new RewardTier(3, RewardKind.Raid) { max = 2 },
                new RewardTier(1, RewardKind.Raid) { max = 10 },
            };
            Assert.False(OverLimit(7, tiers));
            Assert.True(OverLimit(9, tiers)); // 3 from the 3-point tier
        }
    }
}
