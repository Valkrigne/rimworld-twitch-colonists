using RimWorld;
using Verse;

namespace TwitchColonists
{
    [DefOf]
    public static class TwitchRewardsDefOf
    {
        public static ThingDef TwitchColonists_TwitchSpawnPoint;

        static TwitchRewardsDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(TwitchRewardsDefOf));
    }
}
