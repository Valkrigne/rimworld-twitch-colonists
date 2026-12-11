using System;
using System.Collections.Generic;
using Xunit;

namespace TwitchColonists.Tests
{
    public class GiftGrouperTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);
        private static readonly TimeSpan Quiet = GiftGrouper.QuietTime;

        private readonly GiftGrouper grouper = new GiftGrouper();
        private readonly List<SubEvent> events = new List<SubEvent>();

        private static SubNotice Notice(SubNoticeKind kind, string login, DateTime at, int count = 0, int bits = 0,
            int tier = 1, string color = "", bool anonymous = false) =>
            new SubNotice { kind = kind, login = login, name = login.ToUpperInvariant(), count = count, bits = bits,
                tierMultiplier = tier, color = color, anonymous = anonymous, receivedUtc = at };

        private void Add(SubNotice notice) => grouper.Add(notice, events);

        private void Gifts(string login, int count, DateTime at, int tier = 1)
        {
            for (int i = 0; i < count; i++)
                Add(Notice(SubNoticeKind.Gift, login, at, tier: tier));
        }

        // ---- Own subs ----

        [Fact]
        public void Sub_IsRewardedAtOnce()
        {
            Add(Notice(SubNoticeKind.Sub, "alice", T0, color: "#123456"));
            SubEvent ev = Assert.Single(events);
            Assert.Equal("ALICE", ev.name);
            Assert.Equal(1, ev.count);
            Assert.Equal(1, ev.points);
            Assert.Equal("#123456", ev.color);
        }

        [Theory]
        [InlineData(1, 1, 1)]
        [InlineData(2, 1, 2)]
        [InlineData(5, 1, 5)]
        [InlineData(1, 3, 3)]
        [InlineData(5, 2, 10)]
        [InlineData(2, 0, 2)] // points per sub is at least 1
        public void SubPoints_AreTierTimesPointsPerSub(int tier, int pointsPerSub, int points)
        {
            grouper.pointsPerSub = pointsPerSub;
            Add(Notice(SubNoticeKind.Sub, "alice", T0, tier: tier));
            Assert.Equal(points, Assert.Single(events).points);
        }

        [Fact]
        public void Events_CarryTheViewersLogin_SoTheyCanBeAskedInChat()
        {
            Add(Notice(SubNoticeKind.Sub, "alice", T0));
            Add(Notice(SubNoticeKind.Cheer, "bob", T0, bits: 500));
            Gifts("carol", 2, T0);
            grouper.Flush(T0 + Quiet, events);
            Assert.Equal(new[] { "alice", "bob", "carol" }, events.ConvertAll(e => e.login));
        }

        // ---- Cheers ----

        [Fact]
        public void SmallCheers_AreBankedUntilAPoint()
        {
            Add(Notice(SubNoticeKind.Cheer, "bob", T0, bits: 300));
            Assert.Empty(events);
            Assert.Equal(300, grouper.BankedBits("bob"));

            Add(Notice(SubNoticeKind.Cheer, "bob", T0, bits: 300));
            SubEvent ev = Assert.Single(events);
            Assert.Equal(1, ev.points);
            Assert.Equal(500, ev.bits);
            Assert.Equal(0, ev.count);
            Assert.Equal(100, grouper.BankedBits("bob"));
        }

        [Fact]
        public void BigCheer_GivesSeveralPoints_AndBanksTheRest()
        {
            Add(Notice(SubNoticeKind.Cheer, "bob", T0, bits: 2600));
            SubEvent ev = Assert.Single(events);
            Assert.Equal(5, ev.points);
            Assert.Equal(2500, ev.bits);
            Assert.Equal(100, grouper.BankedBits("bob"));
        }

        [Fact]
        public void Banks_ArePerCheerer_IgnoringCase()
        {
            Add(Notice(SubNoticeKind.Cheer, "bob", T0, bits: 300));
            Add(Notice(SubNoticeKind.Cheer, "carol", T0, bits: 300));
            Assert.Empty(events);
            Assert.Equal(300, grouper.BankedBits("BOB"));
            Assert.Equal(0, grouper.BankedBits("dave"));
            Assert.Equal(0, grouper.BankedBits(null));
        }

        [Fact]
        public void BitsPerPoint_SetsTheRate()
        {
            grouper.bitsPerPoint = 100;
            Add(Notice(SubNoticeKind.Cheer, "bob", T0, bits: 250));
            Assert.Equal(2, Assert.Single(events).points);
            Assert.Equal(50, grouper.BankedBits("bob"));
        }

        [Fact]
        public void Clear_EmptiesBanksAndOpenBursts()
        {
            Add(Notice(SubNoticeKind.Cheer, "bob", T0, bits: 300));
            Gifts("gifter", 2, T0);
            grouper.Clear();
            grouper.Flush(T0 + Quiet, events);
            Assert.Empty(events);
            Assert.Equal(0, grouper.BankedBits("bob"));
        }

        // ---- Gift bursts ----

        [Fact]
        public void Gifts_WaitUntilTheGifterIsQuiet()
        {
            Add(Notice(SubNoticeKind.BulkGift, "gifter", T0, count: 3));
            Gifts("gifter", 3, T0);
            grouper.Flush(T0 + Quiet - TimeSpan.FromSeconds(1), events);
            Assert.Empty(events);
            grouper.Flush(T0 + Quiet, events);
            SubEvent ev = Assert.Single(events);
            Assert.Equal(3, ev.count);
            Assert.Equal(3, ev.points);
        }

        [Fact]
        public void EachGift_RestartsTheQuietTime()
        {
            Gifts("gifter", 1, T0);
            Gifts("gifter", 1, T0 + TimeSpan.FromSeconds(4));
            grouper.Flush(T0 + Quiet, events);
            Assert.Empty(events);
            grouper.Flush(T0 + TimeSpan.FromSeconds(4) + Quiet, events);
            Assert.Equal(2, Assert.Single(events).count);
        }

        [Fact]
        public void AnnouncementLast_CountsOnce()
        {
            Gifts("gifter", 3, T0);
            Add(Notice(SubNoticeKind.BulkGift, "gifter", T0, count: 3));
            grouper.Flush(T0 + Quiet, events);
            Assert.Equal(3, Assert.Single(events).count);
        }

        [Fact]
        public void MissingAnnouncement_CountsTheGifts()
        {
            Gifts("gifter", 4, T0);
            grouper.Flush(T0 + Quiet, events);
            Assert.Equal(4, Assert.Single(events).count);
        }

        [Fact]
        public void MissingGifts_CountTheAnnouncement()
        {
            Add(Notice(SubNoticeKind.BulkGift, "gifter", T0, count: 10));
            Gifts("gifter", 2, T0);
            grouper.Flush(T0 + Quiet, events);
            SubEvent ev = Assert.Single(events);
            Assert.Equal(10, ev.count);
            Assert.Equal(10, ev.points);
        }

        [Fact]
        public void GiftTier_MultipliesThePoints()
        {
            Add(Notice(SubNoticeKind.BulkGift, "gifter", T0, count: 3, tier: 2));
            Gifts("gifter", 3, T0, tier: 2);
            grouper.Flush(T0 + Quiet, events);
            SubEvent ev = Assert.Single(events);
            Assert.Equal(3, ev.count);
            Assert.Equal(6, ev.points);
        }

        [Fact]
        public void Gifters_AreGroupedSeparately()
        {
            Gifts("one", 2, T0);
            Gifts("two", 3, T0);
            grouper.Flush(T0 + Quiet, events);
            Assert.Equal(2, events.Count);
            Assert.Contains(events, e => e.name == "ONE" && e.count == 2);
            Assert.Contains(events, e => e.name == "TWO" && e.count == 3);
        }

        [Fact]
        public void TwoGiftersAtOnce_Interleaved_AreTwoRewards()
        {
            Add(Notice(SubNoticeKind.BulkGift, "rex", T0, count: 6));
            Add(Notice(SubNoticeKind.BulkGift, "sam", T0, count: 6));
            for (int i = 0; i < 6; i++)
            {
                Add(Notice(SubNoticeKind.Gift, "rex", T0));
                Add(Notice(SubNoticeKind.Gift, "sam", T0));
            }
            Assert.Empty(events);
            grouper.Flush(T0 + Quiet, events);
            Assert.Equal(2, events.Count);
            Assert.Contains(events, e => e.name == "REX" && e.count == 6 && e.points == 6);
            Assert.Contains(events, e => e.name == "SAM" && e.count == 6 && e.points == 6);
        }

        [Fact]
        public void BacklogGift_AfterQuietTime_StartsANewBurst()
        {
            Gifts("gifter", 1, T0);
            Gifts("gifter", 1, T0 + Quiet); // queued while nothing flushed, e.g. at the main menu
            Assert.Equal(1, Assert.Single(events).count);
            grouper.Flush(T0 + Quiet + Quiet, events);
            Assert.Equal(2, events.Count);
        }

        [Fact]
        public void Burst_KeepsTheGiftersColor()
        {
            Add(Notice(SubNoticeKind.BulkGift, "gifter", T0, count: 2, color: "#ABCDEF"));
            Add(Notice(SubNoticeKind.Gift, "gifter", T0)); // no color on this one
            grouper.Flush(T0 + Quiet, events);
            Assert.Equal("#ABCDEF", Assert.Single(events).color);
        }

        [Fact]
        public void AnonymousGifts_StayAnonymous()
        {
            Add(Notice(SubNoticeKind.BulkGift, "ananonymousgifter", T0, count: 2, anonymous: true));
            grouper.Flush(T0 + Quiet, events);
            Assert.True(Assert.Single(events).anonymous);
        }
    }
}
