using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace TwitchColonists.Tests
{
    public class RewardOptionsTests
    {
        private static readonly List<RewardTier> Defaults = TwitchRewardsSettings.DefaultTiers(); // 1 → colonist, 5 → crate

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
            Assert.Equal(expected, Show(TwitchRewards.Options(points, Defaults)));

        [Fact]
        public void NoTierSmallEnough_NoOptions() =>
            Assert.Empty(TwitchRewards.Options(4, new List<RewardTier> { new RewardTier(5, RewardKind.SupplyCrate) }));

        [Fact]
        public void LeftoverPoints_ThatFitNoTier_AreDropped() =>
            Assert.Equal("1x SupplyCrate", Show(TwitchRewards.Options(7, new List<RewardTier> { new RewardTier(5, RewardKind.SupplyCrate) })));

        [Fact]
        public void TiersWithNoCost_AreIgnored() =>
            Assert.Equal("2x Pawn", Show(TwitchRewards.Options(2, new List<RewardTier>
            {
                new RewardTier(0, RewardKind.Raid),
                new RewardTier(1, RewardKind.Pawn),
            })));

        [Fact]
        public void SameOption_IsOfferedOnce() =>
            Assert.Equal("1x Raid", Show(TwitchRewards.Options(3, new List<RewardTier>
            {
                new RewardTier(3, RewardKind.Raid),
                new RewardTier(3, RewardKind.Raid),
            })));

        [Fact]
        public void ThreeTiers_OfferEveryMix() =>
            Assert.Equal("1x Raid + 1x SupplyCrate + 1x Pawn | 1x Raid + 4x Pawn | 4x SupplyCrate + 2x Pawn | 3x SupplyCrate + 5x Pawn"
                + " | 2x SupplyCrate + 8x Pawn | 1x SupplyCrate + 11x Pawn | 14x Pawn",
                Show(TwitchRewards.Options(14, new List<RewardTier>
                {
                    new RewardTier(1, RewardKind.Pawn),
                    new RewardTier(10, RewardKind.Raid),
                    new RewardTier(3, RewardKind.SupplyCrate),
                })));

        [Fact]
        public void PointsTheCheapestTierCannotUse_AreLeftOver() =>
            Assert.Equal("1x SupplyCrate | 2x Raid", Show(TwitchRewards.Options(7, new List<RewardTier>
            {
                new RewardTier(5, RewardKind.SupplyCrate),
                new RewardTier(3, RewardKind.Raid),
            })));

        [Fact]
        public void ManyMixes_StopOnePastThePresetLimit()
        {
            var options = TwitchRewards.Options(100, Defaults); // 21 mixes
            Assert.Equal(TwitchRewards.MaxPresets + 1, options.Count);
            Assert.Equal("20x SupplyCrate", Show(options.Take(1).ToList()));
        }
    }

    /// <summary>The limits are read from the mod's settings, so these swap in their own.</summary>
    [Collection("Settings")]
    public class ExcessiveTests
    {
        public ExcessiveTests() => TwitchRewardsMod.Settings = new TwitchRewardsSettings(); // 10 colonists, 5 crates, 2 raids

        [Theory]
        [InlineData(10, false)]
        [InlineData(11, true)]
        public void OverTheLimit_IsExcessive(int pawns, bool excessive) =>
            Assert.Equal(excessive, TwitchRewards.IsExcessive(new Dictionary<RewardKind, int> { { RewardKind.Pawn, pawns } }));

        [Fact]
        public void AnyKindOverItsLimit_IsExcessive() =>
            Assert.True(TwitchRewards.IsExcessive(new Dictionary<RewardKind, int> { { RewardKind.Pawn, 1 }, { RewardKind.Raid, 3 } }));

        [Fact]
        public void TenSubs_AreOfferedAsButtons() =>
            Assert.False(TwitchRewards.NeedsManual(TwitchRewards.Options(10, TwitchRewardsSettings.DefaultTiers())));

        [Fact]
        public void AnExcessiveMix_NeedsManual() =>
            Assert.True(TwitchRewards.NeedsManual(TwitchRewards.Options(15, TwitchRewardsSettings.DefaultTiers()))); // 15 colonists

        [Fact]
        public void TooManyMixes_NeedManual_EvenWithoutLimits()
        {
            TwitchRewardsMod.Settings.maxPerKind.Clear();
            var options = TwitchRewards.Options(30, TwitchRewardsSettings.DefaultTiers()); // 7 mixes
            Assert.False(options.Any(TwitchRewards.IsExcessive));
            Assert.True(TwitchRewards.NeedsManual(options));
        }

        [Fact]
        public void ZeroLimit_MeansNoLimit()
        {
            TwitchRewardsMod.Settings.maxPerKind[RewardKind.Pawn] = 0;
            Assert.False(TwitchRewards.IsExcessive(new Dictionary<RewardKind, int> { { RewardKind.Pawn, 500 } }));
        }

        [Fact]
        public void KindWithoutALimit_IsNeverExcessive()
        {
            TwitchRewardsMod.Settings.maxPerKind.Remove(RewardKind.Raid);
            Assert.Equal(0, TwitchRewardsMod.Settings.MaxFor(RewardKind.Raid));
            Assert.False(TwitchRewards.IsExcessive(new Dictionary<RewardKind, int> { { RewardKind.Raid, 99 } }));
        }
    }
}
