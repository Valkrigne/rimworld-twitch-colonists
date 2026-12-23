namespace TwitchColonists
{
    /// <summary>One reward-worthy event: who to credit, how many subs (or bits) arrived together and what they're worth.</summary>
    public struct SubEvent
    {
        public string name;
        public string login; // the viewer's Twitch login, for asking them in chat; empty if unknown (e.g. from the event log)
        public int count;  // subs
        public int bits;   // bits cheered (a cheer event has no subs)
        public int points; // reward value: subs x tier multiplier x GiftGrouper.pointsPerSub, or bits / GiftGrouper.bitsPerPoint
        public bool anonymous;
        public string color; // chat name color as "#RRGGBB", or empty if the user never set one
    }
}
