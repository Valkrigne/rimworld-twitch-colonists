using System;
using System.Collections.Generic;
using TwitchConnector;
using Xunit;

namespace TwitchColonists.Tests
{
    public class SubNoticeParserTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

        internal static ChatMessage Message(string login, string displayName = null, string color = "", params (string key, string value)[] tags)
        {
            var all = new Dictionary<string, string>();
            foreach (var (key, value) in tags)
                all[key] = value;
            return new ChatMessage { login = login, displayName = displayName ?? login, color = color, tags = all };
        }

        private static bool Parse(ChatMessage message, bool userNotice, out SubNotice notice) =>
            SubNoticeParser.TryParse(message, userNotice, Now, out notice);

        [Theory]
        [InlineData("sub")]
        [InlineData("resub")]
        [InlineData("primepaidupgrade")]
        [InlineData("giftpaidupgrade")]
        [InlineData("anongiftpaidupgrade")]
        public void OwnSubs_AreSubs(string msgId)
        {
            Assert.True(Parse(Message("alice", "Alice", "#FF0000", ("msg-id", msgId)), true, out SubNotice notice));
            Assert.Equal(SubNoticeKind.Sub, notice.kind);
            Assert.Equal("alice", notice.login);
            Assert.Equal("Alice", notice.name);
            Assert.Equal("#FF0000", notice.color);
            Assert.Equal(Now, notice.receivedUtc);
            Assert.False(notice.anonymous);
        }

        [Theory]
        [InlineData("1000", 1)]
        [InlineData("Prime", 1)]
        [InlineData("2000", 2)]
        [InlineData("3000", 5)]
        [InlineData("", 1)]
        [InlineData(null, 1)]
        public void TierMultiplier_ByPlan(string plan, int multiplier) =>
            Assert.Equal(multiplier, SubNoticeParser.TierMultiplier(plan));

        [Fact]
        public void Sub_CarriesItsTier()
        {
            Assert.True(Parse(Message("bob", tags: new[] { ("msg-id", "sub"), ("msg-param-sub-plan", "3000") }), true, out SubNotice notice));
            Assert.Equal(5, notice.tierMultiplier);
        }

        [Fact]
        public void ContinuedGift_HasNoPlan_CountsOnce()
        {
            Assert.True(Parse(Message("bob", tags: ("msg-id", "giftpaidupgrade")), true, out SubNotice notice));
            Assert.Equal(1, notice.tierMultiplier);
        }

        [Fact]
        public void SubGift_IsAGift()
        {
            Assert.True(Parse(Message("gifter", tags: ("msg-id", "subgift")), true, out SubNotice notice));
            Assert.Equal(SubNoticeKind.Gift, notice.kind);
        }

        [Fact]
        public void MysteryGift_IsABulkGiftWithItsCount()
        {
            Assert.True(Parse(Message("gifter", tags: new[] { ("msg-id", "submysterygift"), ("msg-param-mass-gift-count", "5") }), true, out SubNotice notice));
            Assert.Equal(SubNoticeKind.BulkGift, notice.kind);
            Assert.Equal(5, notice.count);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("-1")]
        [InlineData("many")]
        [InlineData(null)]
        public void MysteryGift_WithoutAUsableCount_IsIgnored(string count)
        {
            var tags = count == null
                ? new[] { ("msg-id", "submysterygift") }
                : new[] { ("msg-id", "submysterygift"), ("msg-param-mass-gift-count", count) };
            Assert.False(Parse(Message("gifter", tags: tags), true, out _));
        }

        [Fact]
        public void AnonymousGifter_IsAnonymous()
        {
            Assert.True(Parse(Message("ananonymousgifter", "AnAnonymousGifter", tags: ("msg-id", "subgift")), true, out SubNotice notice));
            Assert.True(notice.anonymous);
        }

        [Theory]
        [InlineData("raid")]
        [InlineData("announcement")]
        [InlineData("")]
        public void OtherUserNotices_AreIgnored(string msgId) =>
            Assert.False(Parse(Message("someone", tags: ("msg-id", msgId)), true, out _));

        [Fact]
        public void ChatWithBits_IsACheer()
        {
            Assert.True(Parse(Message("carol", "Carol", "#00FF00", ("bits", "300")), false, out SubNotice notice));
            Assert.Equal(SubNoticeKind.Cheer, notice.kind);
            Assert.Equal(300, notice.bits);
            Assert.False(notice.anonymous);
        }

        [Fact]
        public void AnonymousCheer_IsAnonymous()
        {
            Assert.True(Parse(Message("ananonymouscheerer", tags: ("bits", "100")), false, out SubNotice notice));
            Assert.True(notice.anonymous);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("0")]
        [InlineData("-5")]
        [InlineData("lots")]
        public void OrdinaryChat_IsIgnored(string bits)
        {
            ChatMessage message = bits == null ? Message("dave") : Message("dave", tags: ("bits", bits));
            Assert.False(Parse(message, false, out _));
        }

        [Fact]
        public void SubTagsInChat_AreNotSubs() => // a PRIVMSG is only ever a cheer
            Assert.False(Parse(Message("eve", tags: ("msg-id", "sub")), false, out _));

        [Fact]
        public void MissingDisplayName_FallsBackToLogin()
        {
            ChatMessage message = Message("frank", tags: ("msg-id", "sub"));
            message.displayName = "";
            Assert.True(Parse(message, true, out SubNotice notice));
            Assert.Equal("frank", notice.name);
        }

        [Fact]
        public void NoName_IsIgnored()
        {
            ChatMessage message = Message("", tags: ("msg-id", "sub"));
            message.displayName = "";
            Assert.False(Parse(message, true, out _));
        }

        [Fact]
        public void NoMessageOrTags_IsIgnored()
        {
            Assert.False(Parse(null, true, out _));
            Assert.False(Parse(new ChatMessage { login = "gina" }, true, out _));
        }

        [Fact]
        public void MissingColor_IsEmpty()
        {
            ChatMessage message = Message("hal", tags: ("msg-id", "sub"));
            message.color = null;
            Assert.True(Parse(message, true, out SubNotice notice));
            Assert.Equal("", notice.color);
        }
    }
}
