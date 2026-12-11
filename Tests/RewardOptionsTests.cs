using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace TwitchColonists.Tests
{
    public class RewardOptionsTests
    {
        private static readonly List<RewardTier> Defaults = TwitchRewardsSettings.DefaultTiers(); // 1 → colonist, 5 → crate

        internal static List<Dictionary<RewardKind, int>> Options(int points, List<RewardTier> tiers) =>
            TwitchRewards.Options(points, tiers, out _);

        private static string Show(List<Dictionary<RewardKind, int>> options) =>
            string.Join(" | ", options.Select(o => string.Join(" + ", o.Select(p => p.Value + "x " + p.Key))));

        [Theory]
        [InlineData(0, "")]
        [InlineData(1, "1x Pawn")]
        [InlineData(3, "3x Pawn")]
        [InlineData(5, "1x SupplyCrate | 5x Pawn")]
        [InlineData(7, "1x SupplyCrate + 2x Pawn | 7x Pawn")]
        [InlineData(10, "2x SupplyCrate | 1x SupplyCrate + 5x Pawn | 10x Pawn")]
        [InlineData(12, "2x SupplyCrate + 2x Pawn | 1x SupplyCrate + 7x Pawn | 12x Pawn")]
        [InlineData(15, "3x SupplyCrate | 2x SupplyCrate + 5x Pawn | 1x SupplyCrate + 10x Pawn | 15x Pawn")]
        public void DefaultTiers(int points, string expected) =>
            Assert.Equal(expected, Show(Options(points, Defaults)));

        [Fact]
        public void NoTierSmallEnough_NoOptions() =>
            Assert.Empty(Options(4, new List<RewardTier> { new RewardTier(5, RewardKind.SupplyCrate) }));

        [Fact]
        public void LeftoverPoints_ThatFitNoTier_AreDropped() =>
            Assert.Equal("1x SupplyCrate", Show(Options(7, new List<RewardTier> { new RewardTier(5, RewardKind.SupplyCrate) })));

        [Fact]
        public void TiersWithNoCost_AreIgnored() =>
            Assert.Equal("2x Pawn", Show(Options(2, new List<RewardTier>
            {
                new RewardTier(0, RewardKind.Raid),
                new RewardTier(1, RewardKind.Pawn),
            })));

        [Fact]
        public void SameOption_IsOfferedOnce() =>
            Assert.Equal("1x Raid", Show(Options(3, new List<RewardTier>
            {
                new RewardTier(3, RewardKind.Raid),
                new RewardTier(3, RewardKind.Raid),
            })));

        [Fact]
        public void ThreeTiers_OfferEveryMix() =>
            Assert.Equal("1x Raid + 1x SupplyCrate + 1x Pawn | 1x Raid + 4x Pawn | 4x SupplyCrate + 2x Pawn | 3x SupplyCrate + 5x Pawn"
                + " | 2x SupplyCrate + 8x Pawn | 1x SupplyCrate + 11x Pawn | 14x Pawn",
                Show(Options(14, new List<RewardTier>
                {
                    new RewardTier(1, RewardKind.Pawn),
                    new RewardTier(10, RewardKind.Raid),
                    new RewardTier(3, RewardKind.SupplyCrate),
                })));

        [Fact]
        public void PointsTheCheapestTierCannotUse_AreLeftOver() =>
            Assert.Equal("1x SupplyCrate | 2x Raid", Show(Options(7, new List<RewardTier>
            {
                new RewardTier(5, RewardKind.SupplyCrate),
                new RewardTier(3, RewardKind.Raid),
            })));

        [Fact]
        public void ManyMixes_StopOnePastThePresetLimit()
        {
            var options = Options(100, Defaults); // 21 mixes
            Assert.Equal(TwitchRewards.MaxPresets + 1, options.Count);
            Assert.Equal("20x SupplyCrate", Show(options.Take(1).ToList()));
        }
    }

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
