using RimWorld;
using Verse;

namespace TwitchColonists
{
    /// <summary>The <see cref="RewardKind.SupplyCrate"/> reward: a trader's stock dropped in pods.</summary>
    public static class SupplyCrateReward
    {
        public static void Deliver(int count, IntVec3 cell, Map map)
        {
            for (int i = 0; i < count; i++)
                DropOne(cell, map);
        }

        /// <summary>
        /// Same generation as the vanilla debug action "Spawn thing set" -> TraderStock: the def's own debug
        /// params, so a random trader kind of any type. Everything is dropped in pods, including any
        /// slaves or animals the trader carries.
        /// </summary>
        private static void DropOne(IntVec3 cell, Map map)
        {
            ThingSetMakerDef def = ThingSetMakerDefOf.TraderStock;
            var items = def.root.Generate(def.debugParams);
            if (items.Count > 0)
                DropPodUtility.DropThingsNear(cell, map, items, forbid: false);
        }
    }
}
