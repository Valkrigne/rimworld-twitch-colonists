using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace TwitchColonists
{
    /// <summary>
    /// Gear for Twitch colonists that fits the colony: research sets the ceiling (tribal, industrial or
    /// spacer gear), and within it the gear aims at what the existing colonists wear and wield. Colony
    /// wealth isn't used, since these colonies tend to be hugely wealthy.
    ///
    /// The gear comes from vanilla's own generators with a borrowed vanilla combat kind as the "gear
    /// profile" (its apparel/weapon budgets, tags and quality). The pawn stays a Colonist (backstory,
    /// skills and its saved kind are untouched), so removing the mod stays safe.
    /// </summary>
    public static class ProgressionGear
    {
        private static readonly string[] Tribal =
        {
            "Tribal_Warrior", "Tribal_Archer", "Tribal_Hunter", "Tribal_HeavyArcher",
            "Tribal_Berserker", "Tribal_ChiefMelee", "Tribal_ChiefRanged",
        };

        private static readonly string[] Industrial =
        {
            "Villager", "Town_Guard", "Mercenary_Gunner", "Mercenary_Slasher",
            "Mercenary_Sniper", "Mercenary_Heavy", "Mercenary_Elite",
        };

        // Royalty only; missing kinds are skipped.
        private static readonly string[] Spacer = Industrial.Concat(new[]
        {
            "Empire_Fighter_Trooper", "Empire_Fighter_Janissary", "Empire_Fighter_Cataphract",
        }).ToArray();

        /// <summary>
        /// The gear kind for the next reward, or null to keep the colonist's own generated gear.
        /// <paramref name="valueFactor"/> scales the target (the colonists' median gear value): below 1
        /// aims for cheaper gear, above 1 for better. Research still caps how advanced it can get.
        /// </summary>
        public static PawnKindDef PickGearKind(bool weapons, float valueFactor = 1f)
        {
            List<PawnKindDef> ladder = Ladder(ResearchCeiling());
            if (ladder.Count == 0)
                return null;
            float target = MedianColonistGearValue(weapons) * valueFactor;
            return ladder.MinBy(kind => Math.Abs(Budget(kind, weapons) - target));
        }

        /// <summary>
        /// Replaces the unspawned pawn's apparel and weapon with gear generated for <paramref name="gearKind"/>.
        /// Vanilla handles apparel tags, quality, gender/ideology rules, and gives no weapon to pawns
        /// incapable of violence.
        /// </summary>
        public static void Regear(Pawn pawn, PawnKindDef gearKind, bool weapons)
        {
            pawn.apparel?.DestroyAll();
            pawn.equipment?.DestroyAllEquipment();

            var request = new PawnGenerationRequest(gearKind, Faction.OfPlayer, PawnGenerationContext.NonPlayer);
            PawnKindDef ownKind = pawn.kindDef;
            pawn.kindDef = gearKind; // the generators read the budgets and tags from the pawn's kind
            try
            {
                PawnApparelGenerator.GenerateStartingApparelFor(pawn, request);
                if (weapons)
                    PawnWeaponGenerator.TryGenerateWeaponFor(pawn, request);
            }
            finally
            {
                pawn.kindDef = ownKind;
            }
        }

        /// <summary>The colony's tech level by research: the highest level with a finished project, at least the faction's own.</summary>
        private static TechLevel ResearchCeiling()
        {
            TechLevel ceiling = Faction.OfPlayer.def.techLevel;
            foreach (ResearchProjectDef project in DefDatabase<ResearchProjectDef>.AllDefsListForReading)
                if (project.IsFinished && project.techLevel > ceiling)
                    ceiling = project.techLevel;
            return ceiling;
        }

        private static List<PawnKindDef> Ladder(TechLevel ceiling)
        {
            string[] names = ceiling <= TechLevel.Medieval ? Tribal : ceiling == TechLevel.Industrial ? Industrial : Spacer;
            return names.Select(name => DefDatabase<PawnKindDef>.GetNamedSilentFail(name)).Where(kind => kind != null).ToList();
        }

        private static float Budget(PawnKindDef kind, bool weapons) =>
            kind.apparelMoney.Average + (weapons ? kind.weaponMoney.Average : 0f);

        /// <summary>Median value of what free colonists wear (and wield, if weapons count); 0 with none.</summary>
        private static float MedianColonistGearValue(bool weapons)
        {
            List<float> values = PawnsFinder.AllMaps_FreeColonistsSpawned.Select(pawn =>
            {
                float value = pawn.apparel?.WornApparel.Sum(apparel => apparel.MarketValue) ?? 0f;
                if (weapons)
                    value += pawn.equipment?.Primary?.MarketValue ?? 0f;
                return value;
            }).OrderBy(value => value).ToList();
            if (values.Count == 0)
                return 0f;
            int mid = values.Count / 2;
            return values.Count % 2 == 1 ? values[mid] : (values[mid - 1] + values[mid]) / 2f;
        }
    }
}