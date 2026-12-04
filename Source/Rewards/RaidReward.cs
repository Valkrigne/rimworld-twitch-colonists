using RimWorld;
using Verse;

namespace TwitchColonists
{
    /// <summary>The <see cref="RewardKind.Raid"/> reward: forced enemy raids, sized by the storyteller as for a big threat.</summary>
    public static class RaidReward
    {
        public static void Deliver(int count, Map map)
        {
            for (int i = 0; i < count; i++)
                TriggerOne(map);
        }

        private static bool TriggerOne(Map map)
        {
            IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, map);
            parms.forced = true;
            return IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);
        }
    }
}
