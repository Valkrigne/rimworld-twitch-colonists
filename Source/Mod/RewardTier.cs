using Verse;

namespace TwitchColonists
{
    /// <summary>"Every <see cref="subs"/> points given at once earn one <see cref="kind"/>." (The field keeps its old name for saved settings.)</summary>
    public class RewardTier : IExposable
    {
        public int subs = 1;
        public RewardKind kind;
        /// <summary>Most of this tier one preset option may give before the player allocates by hand; 0 = no limit.</summary>
        public int max = Unset;

        /// <summary>Only while loading settings saved before tiers had their own limit.</summary>
        internal const int Unset = -1;

        public RewardTier() { }

        public RewardTier(int subs, RewardKind kind)
        {
            this.subs = subs;
            this.kind = kind;
            max = DefaultMax(kind);
        }

        /// <summary>The limit a new tier starts with.</summary>
        public static int DefaultMax(RewardKind kind)
        {
            switch (kind)
            {
                case RewardKind.Pawn: return 10;
                case RewardKind.SupplyCrate: return 5;
                case RewardKind.Raid: return 2;
                default: return 0;
            }
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref subs, "subs", 1);
            Scribe_Values.Look(ref kind, "kind");
            Scribe_Values.Look(ref max, "max", Unset);
        }
    }
}
