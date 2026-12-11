using System.Linq;
using RimWorld;
using UnityEngine;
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
            var worker = (IncidentWorker_RaidEnemy)IncidentDefOf.RaidEnemy.Worker;
            if (TryPickFaction(worker, parms, out Faction faction, out float points))
            {
                parms.faction = faction;
                parms.points = points;
            }
            // No faction found: the worker picks one itself, as for a storyteller raid.
            return worker.TryExecute(parms);
        }

        /// <summary>
        /// Any hostile faction that could raid this map, whatever the colony's raid points. The storyteller only picks
        /// factions whose cheapest raid fits the points, so a new colony (at the minimum) gets pirates every time.
        /// Here a faction whose cheapest raid costs more gets that much instead. Weighted by each faction's raid
        /// commonality at those points, so mechanoids still stay away from small colonies.
        /// </summary>
        private static bool TryPickFaction(IncidentWorker_RaidEnemy worker, IncidentParms parms, out Faction faction, out float points)
        {
            float PointsFor(Faction f) => Mathf.Max(parms.points, f.def.MinPointsToGeneratePawnGroup(PawnGroupKindDefOf.Combat));
            bool picked = Find.FactionManager.AllFactions
                .Where(f => !f.IsPlayer && !f.defeated && !f.temporary && !f.def.raidsForbidden
                    && f.HostileTo(Faction.OfPlayer)
                    && f.def.pawnGroupMakers != null && f.def.pawnGroupMakers.Any(g => g.kindDef == PawnGroupKindDefOf.Combat)
                    && worker.FactionCanBeGroupSource(f, parms, false)) // earliest raid day, arrival layer, ...
                .TryRandomElementByWeight(f => f.def.RaidCommonalityFromPoints(PointsFor(f)), out faction);
            points = picked ? PointsFor(faction) : parms.points;
            return picked;
        }
    }
}
