using Xunit;

namespace TwitchColonists.Tests
{
    public class NicknameTests
    {
        private const string Long = "Alexandria_Smith"; // exactly the 16-character limit

        [Theory]
        [InlineData("Alice", false, 1, "Alice")]
        [InlineData("Alice", true, 1, "Alice1")]
        [InlineData("Alice", true, 23, "Alice23")]
        [InlineData(Long, false, 1, "Alexandria_Smith")]
        [InlineData("Alexandria_Smiths", false, 1, "Alexandria_Smith")]
        [InlineData(Long, true, 2, "Alexandria_Smit2")]
        [InlineData(Long, true, 10, "Alexandria_Smi10")]
        [InlineData(Long, true, 1000, "Alexandria_S1000")]
        public void NickFor_FitsTheLimitWithItsNumber(string full, bool numbered, int number, string nick) =>
            Assert.Equal(nick, MassColonistsDebugActions.NickFor(full, numbered, number));

        [Theory]
        [InlineData("Cool_Guy_99", "Cool-Guy-99")] // RimWorld's names don't allow underscores
        [InlineData("Alice", "Alice")]
        public void NickName_UnderscoresBecomeHyphens(string viewer, string nick) =>
            Assert.Equal(nick, PawnReward.NickName(viewer));

        [Theory]
        [InlineData("Alice", 1)]
        [InlineData("alice", 1)]      // case-insensitive
        [InlineData("Alice1", 1)]
        [InlineData("Alice2", 2)]
        [InlineData("ALICE10", 10)]
        [InlineData("Bob", 0)]
        [InlineData("Alic", 0)]       // shorter than the base: someone else's name
        [InlineData("Alice0", 0)]
        public void NumberOf_ShortName(string existing, int number) =>
            Assert.Equal(number, MassColonistsDebugActions.NumberOf(existing, "Alice", "Alice".Length));

        [Theory]
        [InlineData("Alexandria_Smith", 1)]
        [InlineData("Alexandria_Smit2", 2)]
        [InlineData("Alexandria_Smi10", 10)]
        [InlineData("Alexandria_S3", 3)]   // an older, shorter form
        [InlineData("Alexandria_", 0)]     // shorter than the 12-character base
        [InlineData("Alexandria_Jones", 0)]
        public void NumberOf_LongName(string existing, int number) =>
            Assert.Equal(number, MassColonistsDebugActions.NumberOf(existing, Long, 12));

        [Theory]
        [InlineData("R2D2", 1)]
        [InlineData("R2D23", 3)]  // R2D2's third colonist, not "R2D" number 23
        [InlineData("R2D210", 10)]
        public void NumberOf_NameEndingInDigits(string existing, int number) =>
            Assert.Equal(number, MassColonistsDebugActions.NumberOf(existing, "R2D2", 4));

        [Fact]
        public void NumberOf_ReadsWhatNickForWrites()
        {
            for (int n = 1; n <= 1200; n += 37)
                Assert.Equal(n, MassColonistsDebugActions.NumberOf(MassColonistsDebugActions.NickFor(Long, true, n), Long, 12));
        }
    }
}
