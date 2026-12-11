using System.Collections.Generic;
using TwitchConnector;
using Xunit;

namespace TwitchColonists.Tests
{
    public class ChatChoicesTests
    {
        private const string Bot = "testbot";

        private static ChatMessage Chat(string login, string text, string replyTo = null) => new ChatMessage
        {
            login = login,
            displayName = login,
            text = text,
            tags = replyTo == null
                ? new Dictionary<string, string>()
                : new Dictionary<string, string> { ["reply-parent-user-login"] = replyTo },
        };

        private static int Answer(ChatMessage message, int options = 3) =>
            ChatChoices.TryReadAnswer(message, "kim", Bot, options, out int index) ? index : -1;

        [Fact]
        public void Letters_NameTheOptionsInOrder() =>
            Assert.Equal("A: 2x supply crate, B: 10x colonist", ChatChoices.Lettered(new[] { "2x supply crate", "10x colonist" }));

        [Theory]
        [InlineData("@testbot b", 1)]
        [InlineData("@TestBot   C ", 2)]
        [InlineData("a @testbot", 0)]
        [InlineData("@testbot, a", 0)]
        public void MentioningTheBot_WithALetter_Answers(string text, int expected) =>
            Assert.Equal(expected, Answer(Chat("kim", text)));

        [Fact]
        public void ReplyingToTheBot_Answers() =>
            Assert.Equal(1, Answer(Chat("Kim", "@testbot B", replyTo: "testbot")));

        [Fact]
        public void AReplyWithoutTheMention_StillAnswers() =>
            Assert.Equal(0, Answer(Chat("kim", "a", replyTo: "TestBot")));

        [Theory]
        [InlineData("a")]                   // not to the bot
        [InlineData("@someoneelse a")]       // to someone else
        [InlineData("@testbot a please")]    // more than a letter
        [InlineData("@testbot ab")]
        [InlineData("@testbot d")]           // no fourth option
        [InlineData("@testbot 1")]
        [InlineData("@testbot")]
        [InlineData("testbot a")]            // the name without @ isn't a mention
        public void AnythingElse_IsNotAnAnswer(string text) =>
            Assert.Equal(-1, Answer(Chat("kim", text)));

        [Fact]
        public void AReplyToSomeoneElse_IsNotAnAnswer() =>
            Assert.Equal(-1, Answer(Chat("kim", "@lee a", replyTo: "lee")));

        [Fact]
        public void OnlyTheViewerAsked_CanAnswer() =>
            Assert.Equal(-1, Answer(Chat("lee", "@testbot a")));

        [Fact]
        public void WithoutABotLogin_NothingIsAnAnswer() =>
            Assert.False(ChatChoices.TryReadAnswer(Chat("kim", "@testbot a"), "kim", null, 3, out _));
    }
}
