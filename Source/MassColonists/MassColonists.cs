using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TwitchColonists
{
    /// <summary>
    /// Dev-mode action (Debug actions menu → Pawns). The game discovers [DebugAction]
    /// methods by reflection, so no Harmony or XML is needed.
    /// </summary>
    public static class MassColonistsDebugActions
    {
        [DebugAction("Pawns", "Mass spawn colonists...", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void SpawnColonists()
        {
            Find.WindowStack.Add(new Dialog_SpawnColonists());
        }

        /// <summary>After the options are chosen, switch to a click-on-map tool like vanilla's spawn actions.</summary>
        public static void BeginPlacement(SpawnOptions options)
        {
            DebugTools.curTool = new DebugTool("TwitchColonists_ToolLabel".Translate(options.count), () =>
            {
                Map map = Find.CurrentMap;
                IntVec3 cell = UI.MouseCell();
                if (map == null || !cell.InBounds(map))
                    return;
                Spawn(options, cell, map);
                DebugTools.curTool = null;
            });
        }

        /// <summary>How long a handed-out nickname is remembered: covers colonists still inside drop pods.</summary>
        private const float RecentNameSeconds = 120f;

        /// <summary>Highest number handed out per nickname base (lowercase), and when (realtime).</summary>
        private static readonly Dictionary<string, KeyValuePair<int, float>> recentNumbers = new Dictionary<string, KeyValuePair<int, float>>();

        /// <summary>
        /// The nickname for <paramref name="full"/>: as much of it as fits the vanilla limit, leaving room
        /// only for the number actually appended (Alexandria_Smith -> Alexandria_Smit2, ..._Smi10).
        /// </summary>
        public static string NickFor(string full, bool numbered, int number)
        {
            int max = Dialog_SpawnColonists.MaxNickLength;
            if (!numbered)
                return full.Length > max ? full.Substring(0, max) : full;
            string digits = number.ToString();
            int room = Mathf.Max(1, max - digits.Length);
            return (full.Length > room ? full.Substring(0, room) : full) + digits;
        }

        /// <summary>
        /// Highest N among player pawns nicknamed after <paramref name="nick"/>, so a later batch continues
        /// the sequence instead of producing duplicates. A plain name counts as 1, so it's followed by 2.
        /// Case-insensitive. 0 means the nickname isn't used yet. <paramref name="nick"/> is the base that
        /// identifies the name; <paramref name="full"/> (default: the base) is the longer name nicknames
        /// are built from with <see cref="NickFor"/>, so a nickname matches if it is one of those.
        /// Also counts names handed out in the last <see cref="RecentNameSeconds"/>, since colonists
        /// still falling in drop pods may not be found among the player's pawns yet.
        /// </summary>
        public static int HighestExistingNumber(string nick, string full = null)
        {
            full = full.NullOrEmpty() ? nick : full;
            int highest = 0;
            if (recentNumbers.TryGetValue(nick.ToLowerInvariant(), out KeyValuePair<int, float> recent)
                && Time.realtimeSinceStartup - recent.Value < RecentNameSeconds)
                highest = recent.Key;
            foreach (Pawn p in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_OfPlayerFaction)
            {
                if (!(p.Name is NameTriple n) || !n.NickSet)
                    continue;
                int num = NumberOf(n.Nick, full, nick.Length);
                if (num > highest)
                    highest = num;
            }
            return highest;
        }

        /// <summary>
        /// The number an existing nickname has in <paramref name="full"/>'s sequence (plain = 1), or 0 if it
        /// isn't one. Exact <see cref="NickFor"/> forms first; if several readings fit (a name ending in
        /// digits), the highest wins, which can skip a number but never repeats one. Otherwise any shorter
        /// form still counts (e.g. from older builds): a stem of at least <paramref name="baseLength"/>
        /// characters of the full name, then optional digits.
        /// </summary>
        internal static int NumberOf(string existing, string full, int baseLength)
        {
            int digitsStart = existing.Length;
            while (digitsStart > 0 && char.IsDigit(existing[digitsStart - 1]))
                digitsStart--;

            int best = 0;
            if (string.Equals(existing, NickFor(full, false, 1), System.StringComparison.OrdinalIgnoreCase))
                best = 1;
            for (int i = digitsStart; i < existing.Length; i++)
            {
                string digits = existing.Substring(i);
                if (digits[0] != '0' && digits.Length <= 9 && int.TryParse(digits, out int number) &&
                    string.Equals(existing, NickFor(full, true, number), System.StringComparison.OrdinalIgnoreCase))
                    best = Mathf.Max(best, number);
            }
            if (best > 0)
                return best;

            for (int i = existing.Length; i >= digitsStart; i--)
            {
                string stem = existing.Substring(0, i);
                if (stem.Length >= Mathf.Min(baseLength, full.Length) && stem.Length <= full.Length &&
                    full.StartsWith(stem, System.StringComparison.OrdinalIgnoreCase))
                    return i == existing.Length ? 1 : int.TryParse(existing.Substring(i), out int number) ? number : 0;
            }
            return 0;
        }

        public static void Spawn(SpawnOptions options, IntVec3 center, Map map)
        {
            var spawned = new List<Pawn>();
            int failed = 0;
            // Widen the scatter radius as the group grows so they don't all stack on one cell.
            int radius = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(options.count)) + 2, 3, 30);
            // Recomputed at spawn time in case colonists changed since the dialog closed.
            int next = options.HasNick && options.numbered ? HighestExistingNumber(options.nick, options.fullNick) + 1 : 0;

            for (int i = 0; i < options.count; i++)
            {
                if (options.UseDropPods)
                {
                    // DropThingsNear (below) finds each pod's landing cell itself.
                    spawned.Add(Generate(options, ref next));
                    continue;
                }

                if (!CellFinder.TryFindRandomCellNear(center, map, radius,
                        c => c.Standable(map) && !c.Fogged(map) && map.reachability.CanReach(center, c, PathEndMode.OnCell, TraverseMode.PassDoors),
                        out IntVec3 cell))
                {
                    cell = CellFinder.StandableCellNear(center, map, radius + 10);
                }

                if (!cell.IsValid)
                {
                    failed++;
                    continue;
                }

                Pawn pawn = Generate(options, ref next);
                GenSpawn.Spawn(pawn, cell, map);
                ApplyPlayerSettings(pawn, options);
                spawned.Add(pawn);
            }

            if (options.UseDropPods && spawned.Count > 0)
            {
                // One pod per colonist, landing near the center. Player settings are applied now; they
                // only exist once the pawn has its player components, so the null check covers that.
                foreach (Pawn pawn in spawned)
                    ApplyPlayerSettings(pawn, options);
                DropPodUtility.DropThingsNear(center, map, spawned.Cast<Thing>(), forbid: false);
            }

            if (spawned.Count > 0)
                Messages.Message("TwitchColonists_Spawned".Translate(spawned.Count),
                    options.UseDropPods ? new LookTargets(center, map) : new LookTargets(spawned),
                    MessageTypeDefOf.PositiveEvent, historical: false);
            if (failed > 0)
                Messages.Message("TwitchColonists_NoRoom".Translate(failed), MessageTypeDefOf.RejectInput, historical: false);
        }

        /// <summary>
        /// Weights for "any xenotype": baseliners are common, highmates and sanguophages rare, everything
        /// else (including modded xenotypes) in between. With Biotech's 11 xenotypes and Odyssey's Starjack that's
        /// roughly 35% baseliner, 7% each ordinary one, 1.4% each rare one. Without Biotech only Baseliner exists.
        /// </summary>
        private const float BaselinerWeight = 5f, RareWeight = 0.2f, DefaultWeight = 1f;
        private static readonly HashSet<string> RareXenotypes = new HashSet<string> { "Highmate", "Sanguophage" };

        private static XenotypeDef RandomXenotype() =>
            DefDatabase<XenotypeDef>.AllDefsListForReading.RandomElementByWeight(x =>
                x == XenotypeDefOf.Baseliner ? BaselinerWeight : RareXenotypes.Contains(x.defName) ? RareWeight : DefaultWeight);

        /// <summary>A new, unspawned colonist with the options' nickname, gear and color applied.</summary>
        private static Pawn Generate(SpawnOptions options, ref int next)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                PawnKindDefOf.Colonist,
                Faction.OfPlayer,
                PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn: true,
                forcedXenotype: options.anyXenotype ? RandomXenotype() : XenotypeDefOf.Baseliner));

            if (options.HasNick && pawn.Name is NameTriple name)
            {
                int number = options.numbered ? next++ : 1; // a plain name counts as 1
                string nick = NickFor(options.fullNick.NullOrEmpty() ? options.nick : options.fullNick, options.numbered, number);
                pawn.Name = new NameTriple(name.First, nick, name.Last);
                RememberNumber(options.nick, number);
            }

            // Before the color, so the new gear gets dyed too.
            if (options.gearKind != null)
                ProgressionGear.Regear(pawn, options.gearKind, options.gearWeapons);

            if (options.favoriteColor != null)
                ApplyFavoriteColor(pawn, options.favoriteColor);
            return pawn;
        }

        /// <summary>For the in-game tests: forgets nicknames handed out recently, so each scenario numbers from what exists.</summary>
        internal static void ForgetRecentNames() => recentNumbers.Clear();

        private static void RememberNumber(string nick, int number)
        {
            string key = nick.ToLowerInvariant();
            float now = Time.realtimeSinceStartup;
            if (recentNumbers.TryGetValue(key, out KeyValuePair<int, float> recent) && now - recent.Value < RecentNameSeconds)
                number = Mathf.Max(number, recent.Key);
            recentNumbers[key] = new KeyValuePair<int, float>(number, now);
        }

        /// <summary>
        /// Sets the favorite color (an Ideology feature, so only when it's active) and dyes the worn
        /// apparel that can be dyed. Done before spawning; graphics are marked dirty to be safe.
        /// </summary>
        private static void ApplyFavoriteColor(Pawn pawn, ColorDef color)
        {
            if (ModsConfig.IdeologyActive && pawn.story != null)
                pawn.story.favoriteColor = color;
            if (pawn.apparel != null)
                foreach (Apparel apparel in pawn.apparel.WornApparel)
                    apparel.TryGetComp<CompColorable>()?.SetColor(color.color);
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
        }

        /// <summary>
        /// Applied after spawning, or before the drop pods launch (a no-op if playerSettings doesn't exist
        /// yet). Follows vanilla's rules: the
        /// self-tend toggle only exists for pawns who can doctor, and pawns incapable of violence
        /// can't be set to Attack.
        /// </summary>
        private static void ApplyPlayerSettings(Pawn pawn, SpawnOptions options)
        {
            Pawn_PlayerSettings settings = pawn.playerSettings;
            if (settings == null)
                return;

            if (options.selfTend && !pawn.WorkTypeIsDisabled(WorkTypeDefOf.Doctor))
                settings.selfTend = true;

            if (options.hostilityResponse is HostilityResponseMode mode)
            {
                if (mode == HostilityResponseMode.Attack && pawn.WorkTagIsDisabled(WorkTags.Violent))
                    mode = HostilityResponseMode.Flee;
                settings.hostilityResponse = mode;
            }
        }
    }
}