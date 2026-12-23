using System.Collections.Generic;

namespace TwitchColonists
{
    /// <summary>A reward waiting for the player's (or, when <see cref="askedInChat"/>, the viewer's) choice.</summary>
    public class PendingChoice
    {
        public SubEvent ev;
        public List<Dictionary<RewardKind, int>> options;
        /// <summary>The viewer was asked in chat (<see cref="ChatChoices.Prompt"/>), so the buttons show their letters.</summary>
        public bool askedInChat;
        /// <summary>The player sets the amounts by hand (<see cref="TwitchRewards.NeedsManual"/>), so the viewer isn't asked.</summary>
        public bool manual;
        /// <summary>When the viewer was asked (realtime, so pausing doesn't stretch it).</summary>
        public float askedAt;
    }
}
