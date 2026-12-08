using Xunit;

namespace TwitchColonists.Tests
{
    public class EventLogTests
    {
        [Fact]
        public void Event_RoundTrips()
        {
            var ev = new SubEvent { name = "Alice", count = 3, bits = 0, points = 6, anonymous = false, color = "#FF0000" };
            string data = TwitchEventLog.Encode(ev, choice: false);
            Assert.Equal(ev, TwitchEventLog.Decode(data));
            Assert.False(TwitchEventLog.IsChoice(data));
        }

        [Fact]
        public void Cheer_RoundTrips()
        {
            var ev = new SubEvent { name = "Bob", bits = 1500, points = 3, anonymous = true, color = "" };
            Assert.Equal(ev, TwitchEventLog.Decode(TwitchEventLog.Encode(ev, choice: false)));
        }

        [Fact]
        public void Choice_IsMarked()
        {
            var ev = new SubEvent { name = "Carol", count = 5, points = 5, color = "" };
            string data = TwitchEventLog.Encode(ev, choice: true);
            Assert.True(TwitchEventLog.IsChoice(data));
            Assert.Equal(ev, TwitchEventLog.Decode(data));
        }

        [Fact]
        public void Name_MayHoldSeparators() // the name is written last and takes the rest of the line
        {
            var ev = new SubEvent { name = "a;b=c;name=d", count = 1, points = 1, color = "" };
            Assert.Equal("a;b=c;name=d", TwitchEventLog.Decode(TwitchEventLog.Encode(ev, choice: false))?.name);
        }

        [Fact]
        public void Name_LosesTabsAndLineBreaks() // they would split the log line
        {
            var ev = new SubEvent { name = "a\tb\nc", count = 1, points = 1, color = "" };
            Assert.Equal("a b c", TwitchEventLog.Decode(TwitchEventLog.Encode(ev, choice: false))?.name);
        }

        [Fact]
        public void OlderLine_WithoutBits_Decodes()
        {
            SubEvent? ev = TwitchEventLog.Decode("count=2;points=2;anonymous=0;color=;name=Dave");
            Assert.Equal(new SubEvent { name = "Dave", count = 2, points = 2, color = "" }, ev);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not an event")]
        [InlineData("count=x;points=1;anonymous=0;color=;name=Eve")]
        [InlineData("count=1;points=1;anonymous=0;color=;name=")]
        [InlineData("count=1;points=1;color=;name=Eve")]
        public void Garbage_DecodesToNothing(string data) => Assert.Null(TwitchEventLog.Decode(data));
    }
}
