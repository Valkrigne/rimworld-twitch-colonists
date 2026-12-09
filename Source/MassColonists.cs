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

    public class SpawnOptions
    {
        public int count = 5;
        public string nick = "";      // base that identifies the name for numbering
        public string fullNick;       // optional longer name the nickname is built from (as much as fits); default: nick
        public bool numbered = true;
        public bool selfTend;
        public HostilityResponseMode? hostilityResponse; // null = leave the game's default
        public ColorDef favoriteColor; // null = leave the generated favorite color and apparel colors
        public PawnKindDef gearKind;   // null = keep the generated colonist gear; see ProgressionGear
        public bool gearWeapons;       // with gearKind: also generate a weapon
        public bool dropPods;          // arrive by drop pod near the center instead of appearing scattered
        public bool anyXenotype;       // random xenotype per colonist instead of only baseliners (mod setting)
        public const int MaxDropPods = 50; // larger batches always appear directly: that many pods is too slow and crowded

        public bool UseDropPods => dropPods && count <= MaxDropPods;

        public bool HasNick => !nick.NullOrEmpty();
    }

    public class Dialog_SpawnColonists : Window
    {
        private const int Max = 500;
        internal const int MaxNickLength = 16; // same limit as vanilla Dialog_NamePawn
        private const string CountField = "TwitchColonists_CountField";
        private const float LabelWidth = 110f;
        private const float RowHeight = 30f;

        private static SpawnOptions last = new SpawnOptions(); // remembered between uses this session
        private int count = last.count;
        private string countBuffer;
        private string nick = last.nick;
        private bool numbered = last.numbered;
        private bool selfTend = last.selfTend;
        private bool dropPods = last.dropPods;
        private HostilityResponseMode? hostilityResponse = last.hostilityResponse;
        private bool focused;
        private string previewNick;
        private int previewHighest;

        public Dialog_SpawnColonists()
        {
            forcePause = true;
            doCloseX = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = true;
            closeOnAccept = false; // handled in DoWindowContents so Enter confirms
        }

        public override Vector2 InitialSize => new Vector2(440f, 430f);

        private static string HostilityLabel(HostilityResponseMode? mode) =>
            mode is HostilityResponseMode m ? m.GetLabel() : "TwitchColonists_HostilityDefault".Translate().ToString();

        /// <summary>
        /// Room left for the base nickname once the number is appended, so the full nick stays within
        /// the vanilla limit. Reserves 4 digits (up to 9999) so later batches still fit.
        /// </summary>
        private int MaxBaseLength => numbered ? MaxNickLength - 4 : MaxNickLength;

        public override void DoWindowContents(Rect inRect)
        {
            bool enterPressed = Event.current.type == EventType.KeyDown &&
                                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            if (enterPressed)
                Event.current.Use();

            float y = inRect.y;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 35f), "TwitchColonists_DialogTitle".Translate());
            y += 38f;

            Text.Font = GameFont.Small;
            GUI.color = Color.gray;
            // Height measured so the hint wraps instead of being cut off (also covers longer translations).
            string hint = "TwitchColonists_DialogHint".Translate(XenotypeLabel(TwitchRewardsMod.Settings.anyXenotype));
            float hintHeight = Text.CalcHeight(hint, inRect.width);
            Widgets.Label(new Rect(inRect.x, y, inRect.width, hintHeight), hint);
            GUI.color = Color.white;
            y += hintHeight + 6f;

            // Count
            RowLabel(inRect, y, "TwitchColonists_Count".Translate());
            GUI.SetNextControlName(CountField);
            Widgets.TextFieldNumeric(FieldRect(inRect, y), ref count, ref countBuffer, 1, Max);
            if (!focused)
            {
                GUI.FocusControl(CountField);
                focused = true;
            }
            y += RowHeight + 6f;

            // Nickname
            RowLabel(inRect, y, "TwitchColonists_Nickname".Translate());
            CharacterCardUtility.DoNameInputRect(FieldRect(inRect, y), ref nick, MaxBaseLength);
            if (nick.Length > MaxBaseLength)
                nick = nick.Substring(0, MaxBaseLength);
            y += RowHeight + 6f;

            // Numbering
            string trimmed = nick.Trim();
            bool hasNick = trimmed.Length > 0;
            Widgets.CheckboxLabeled(new Rect(inRect.x, y, inRect.width, 24f), "TwitchColonists_Numbered".Translate(),
                ref numbered, disabled: !hasNick, placeCheckboxNearText: true);
            y += 28f;

            // Preview
            GUI.color = Color.gray;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f), Preview(trimmed));
            GUI.color = Color.white;
            y += 34f;

            // Fight / flee
            RowLabel(inRect, y, "TwitchColonists_Hostility".Translate());
            if (Widgets.ButtonText(FieldRect(inRect, y), HostilityLabel(hostilityResponse)))
            {
                var menu = new List<FloatMenuOption>
                {
                    new FloatMenuOption(HostilityLabel(null), () => hostilityResponse = null),
                };
                foreach (HostilityResponseMode mode in new[] { HostilityResponseMode.Attack, HostilityResponseMode.Flee, HostilityResponseMode.Ignore })
                    menu.Add(new FloatMenuOption(HostilityLabel(mode), () => hostilityResponse = mode));
                Find.WindowStack.Add(new FloatMenu(menu));
            }
            y += RowHeight + 6f;

            // Self-tend
            Widgets.CheckboxLabeled(new Rect(inRect.x, y, inRect.width, 24f), "TwitchColonists_SelfTend".Translate(),
                ref selfTend, placeCheckboxNearText: true);
            y += 28f;

            // Drop pods: off for big batches (shown unticked so the dialog matches what will happen)
            bool tooMany = count > SpawnOptions.MaxDropPods;
            bool podsShown = dropPods && !tooMany;
            Widgets.CheckboxLabeled(new Rect(inRect.x, y, inRect.width, 24f),
                "TwitchColonists_DropPods".Translate(SpawnOptions.MaxDropPods), ref podsShown, disabled: tooMany, placeCheckboxNearText: true);
            if (!tooMany)
                dropPods = podsShown;

            float buttonWidth = (inRect.width - 10f) / 2f;
            Rect buttons = new Rect(inRect.x, inRect.yMax - 35f, inRect.width, 35f);
            if (Widgets.ButtonText(new Rect(buttons.x, buttons.y, buttonWidth, buttons.height), "CancelButton".Translate()))
                Close();
            if (Widgets.ButtonText(new Rect(buttons.xMax - buttonWidth, buttons.y, buttonWidth, buttons.height), "TwitchColonists_Confirm".Translate())
                || enterPressed)
            {
                last = new SpawnOptions
                {
                    count = count,
                    nick = trimmed,
                    numbered = numbered,
                    selfTend = selfTend,
                    hostilityResponse = hostilityResponse,
                    dropPods = dropPods,
                    anyXenotype = TwitchRewardsMod.Settings.anyXenotype,
                };
                Close();
                MassColonistsDebugActions.BeginPlacement(last);
            }
        }

        private string Preview(string trimmed)
        {
            if (trimmed.Length == 0)
                return "TwitchColonists_PreviewRandom".Translate();
            if (!numbered)
                return "TwitchColonists_PreviewSame".Translate(trimmed);
            // Cached per nickname: the dialog redraws every frame and this scans every colonist.
            if (trimmed != previewNick)
            {
                previewNick = trimmed;
                previewHighest = MassColonistsDebugActions.HighestExistingNumber(trimmed);
            }
            int first = previewHighest + 1;
            return count == 1
                ? "TwitchColonists_PreviewSame".Translate(trimmed + first)
                : "TwitchColonists_PreviewRange".Translate(trimmed + first, trimmed + (first + count - 1));
        }

        /// <summary>"Only baseliners" / "Any xenotype": the mod setting's two choices, shared with the settings page.</summary>
        public static string XenotypeLabel(bool anyXenotype) =>
            (anyXenotype ? "TwitchColonists_XenotypesAny" : "TwitchColonists_XenotypesBaseliner").Translate();

        private static void RowLabel(Rect inRect, float y, string label)
        {
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(inRect.x, y, LabelWidth, RowHeight), label);
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private static Rect FieldRect(Rect inRect, float y) =>
            new Rect(inRect.x + LabelWidth + 5f, y, inRect.width - LabelWidth - 5f, RowHeight);
    }
}