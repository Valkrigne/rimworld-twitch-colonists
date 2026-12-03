using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;

namespace TwitchColonists
{
    public enum RewardKind
    {
        Pawn,
        SupplyCrate,
        Raid,
    }

    /// <summary>"Every <see cref="subs"/> points given at once earn one <see cref="kind"/>." (The field keeps its old name for saved settings.)</summary>
    public class RewardTier : IExposable
    {
        public int subs = 1;
        public RewardKind kind;

        public RewardTier() { }

        public RewardTier(int subs, RewardKind kind)
        {
            this.subs = subs;
            this.kind = kind;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref subs, "subs", 1);
            Scribe_Values.Look(ref kind, "kind");
        }
    }

    public class TwitchRewardsSettings : ModSettings
    {
        public bool enabled;
        public string channel = "";
        public bool pauseOnChoice = true;
        public bool anyXenotype;
        public bool fitGear = true;
        public bool armColonists = true;
        public float gearValueFactor = 1f;
        public int pointsPerSub = 1;
        public bool bitsEnabled = true;
        public int bitsPerPoint = 500;
        public List<RewardTier> tiers = DefaultTiers();

        public static List<RewardTier> DefaultTiers() => new List<RewardTier>
        {
            new RewardTier(1, RewardKind.Pawn),
            new RewardTier(5, RewardKind.SupplyCrate),
        };

        public override void ExposeData()
        {
            Scribe_Values.Look(ref enabled, "enabled");
            Scribe_Values.Look(ref channel, "channel", "");
            Scribe_Values.Look(ref pauseOnChoice, "pauseOnChoice", true);
            Scribe_Values.Look(ref anyXenotype, "anyXenotype");
            Scribe_Values.Look(ref fitGear, "fitGear", true);
            Scribe_Values.Look(ref armColonists, "armColonists", true);
            Scribe_Values.Look(ref gearValueFactor, "gearValueFactor", 1f);
            Scribe_Values.Look(ref pointsPerSub, "pointsPerSub", 1);
            Scribe_Values.Look(ref bitsEnabled, "bitsEnabled", true);
            Scribe_Values.Look(ref bitsPerPoint, "bitsPerPoint", 500);
            Scribe_Collections.Look(ref tiers, "tiers", LookMode.Deep);
        }
    }

    public class TwitchRewardsMod : Mod
    {
        public static TwitchRewardsSettings Settings;

        private List<string> subsBuffers;
        private string bitsBuffer;
        private string pointsPerSubBuffer;

        public TwitchRewardsMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<TwitchRewardsSettings>();
            if (Settings.tiers == null) // first run, or settings saved before tiers existed
                Settings.tiers = TwitchRewardsSettings.DefaultTiers();
            ApplyConnection();
            new HarmonyLib.Harmony("valkrigne.twitchcolonists").PatchAll(); // TwitchStatusReadout
        }

        public override string SettingsCategory() => "TwitchColonists_Twitch_SettingsCategory".Translate();

        public override void WriteSettings()
        {
            base.WriteSettings();
            // Called whenever the settings window closes: only restart if the connection settings
            // changed, so closing it doesn't drop the chat for a few seconds (and miss subs).
            if (Settings.enabled != appliedEnabled || TwitchChatClient.NormalizeChannel(Settings.channel) != appliedChannel)
                ApplyConnection();
        }

        // What the running connection was started with.
        private static bool appliedEnabled;
        private static string appliedChannel;

        private static void ApplyConnection()
        {
            appliedEnabled = Settings.enabled;
            appliedChannel = TwitchChatClient.NormalizeChannel(Settings.channel);
            if (Settings.enabled)
                TwitchChatClient.Start(Settings.channel);
            else
            {
                TwitchChatClient.Stop();
                TwitchChatClient.Status = "Disabled";
            }
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var list = new Listing_Standard();
            list.Begin(inRect);

            list.CheckboxLabeled("TwitchColonists_Twitch_Enabled".Translate(), ref Settings.enabled);
            Settings.channel = list.TextEntryLabeled("TwitchColonists_Twitch_Channel".Translate(), Settings.channel);
            list.Label("TwitchColonists_Twitch_Status".Translate(TwitchChatClient.Status));
            if (list.ButtonText("TwitchColonists_Twitch_Reconnect".Translate()))
                ApplyConnection();
            if (list.ButtonText("TwitchColonists_Twitch_ViewLog".Translate()))
                Find.WindowStack.Add(new Dialog_TwitchEventLog());
            list.CheckboxLabeled("TwitchColonists_Twitch_PauseOnChoice".Translate(), ref Settings.pauseOnChoice);
            // Applies to every spawned colonist: Twitch rewards and the mass spawn dialog.
            Rect xenoRow = list.GetRect(30f);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(xenoRow.x, xenoRow.y, 200f, xenoRow.height), "TwitchColonists_Xenotypes".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
            if (Widgets.ButtonText(new Rect(xenoRow.x + 210f, xenoRow.y, 200f, xenoRow.height), Dialog_SpawnColonists.XenotypeLabel(Settings.anyXenotype)))
                Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                {
                    new FloatMenuOption(Dialog_SpawnColonists.XenotypeLabel(false), () => Settings.anyXenotype = false),
                    new FloatMenuOption(Dialog_SpawnColonists.XenotypeLabel(true), () => Settings.anyXenotype = true),
                }));
            list.Gap(4f);

            list.CheckboxLabeled("TwitchColonists_Twitch_FitGear".Translate(), ref Settings.fitGear,
                "TwitchColonists_Twitch_FitGearTip".Translate());
            if (Settings.fitGear) // both only apply to fitted gear (it's also what hands out weapons)
            {
                list.CheckboxLabeled("TwitchColonists_Twitch_ArmColonists".Translate(), ref Settings.armColonists,
                    "TwitchColonists_Twitch_ArmColonistsTip".Translate());
                Rect gearLabel = list.Label("TwitchColonists_Twitch_GearValue".Translate(Settings.gearValueFactor.ToStringPercent()));
                TooltipHandler.TipRegion(gearLabel, "TwitchColonists_Twitch_GearValueTip".Translate());
                // 25%..300% in 5% steps; 100% = match the colonists' gear.
                Settings.gearValueFactor = Mathf.Round(list.Slider(Settings.gearValueFactor, MinGearValue, MaxGearValue) * 20f) / 20f;
            }

            NumericRow(list, "TwitchColonists_Twitch_PointsPerSub".Translate(), ref Settings.pointsPerSub, ref pointsPerSubBuffer, 1, 1000,
                "TwitchColonists_Twitch_PointsPerSubTip".Translate());
            list.CheckboxLabeled("TwitchColonists_Twitch_BitsEnabled".Translate(), ref Settings.bitsEnabled,
                "TwitchColonists_Twitch_BitsEnabledTip".Translate());
            if (Settings.bitsEnabled)
                NumericRow(list, "TwitchColonists_Twitch_BitsPerPoint".Translate(), ref Settings.bitsPerPoint, ref bitsBuffer, 1, 1000000);

            list.GapLine();
            list.Label("TwitchColonists_Twitch_TiersHeader".Translate());

            List<RewardTier> tiers = Settings.tiers;
            if (subsBuffers == null || subsBuffers.Count != tiers.Count)
                subsBuffers = tiers.Select(t => t.subs.ToString()).ToList();

            for (int i = 0; i < tiers.Count; i++)
            {
                RewardTier tier = tiers[i];
                Rect row = list.GetRect(30f);
                float x = row.x;

                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(x, row.y, 60f, row.height), "TwitchColonists_Twitch_Subs".Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                x += 60f;

                string buffer = subsBuffers[i];
                Widgets.TextFieldNumeric(new Rect(x, row.y, 70f, row.height), ref tier.subs, ref buffer, 1, 10000);
                subsBuffers[i] = buffer;
                x += 80f;

                if (Widgets.ButtonText(new Rect(x, row.y, 260f, row.height), KindLabel(tier.kind)))
                {
                    var menu = new List<FloatMenuOption>();
                    foreach (RewardKind kind in new[] { RewardKind.Pawn, RewardKind.SupplyCrate, RewardKind.Raid })
                        menu.Add(new FloatMenuOption(KindLabel(kind), () => tier.kind = kind));
                    Find.WindowStack.Add(new FloatMenu(menu));
                }
                x += 270f;

                if (Widgets.ButtonText(new Rect(x, row.y, 90f, row.height), "TwitchColonists_Twitch_RemoveTier".Translate()))
                {
                    tiers.RemoveAt(i);
                    subsBuffers = null;
                    break;
                }
                list.Gap(4f);
            }

            if (list.ButtonText("TwitchColonists_Twitch_AddTier".Translate()))
            {
                int next = tiers.Count == 0 ? 1 : tiers.Max(t => t.subs) * 2;
                tiers.Add(new RewardTier(next, RewardKind.SupplyCrate));
                subsBuffers = null;
            }

            list.End();
        }

        private const float MinGearValue = 0.25f, MaxGearValue = 3f;

        private static void NumericRow(Listing_Standard list, string label, ref int value, ref string buffer, int min, int max, string tooltip = null)
        {
            Rect row = list.GetRect(30f);
            Rect labelRect = new Rect(row.x, row.y, 200f, row.height);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(labelRect, label);
            Text.Anchor = TextAnchor.UpperLeft;
            if (tooltip != null)
                TooltipHandler.TipRegion(labelRect, tooltip);
            Widgets.TextFieldNumeric(new Rect(row.x + 210f, row.y, 100f, row.height), ref value, ref buffer, min, max);
            list.Gap(4f);
        }

        private static string KindLabel(RewardKind kind) => ("TwitchColonists_Twitch_Kind" + kind).Translate();
    }

    [DefOf]
    public static class TwitchRewardsDefOf
    {
        public static ThingDef TwitchColonists_TwitchSpawnPoint;

        static TwitchRewardsDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(TwitchRewardsDefOf));
    }

    /// <summary>Hands queued Twitch events to the game on the main thread. Created by the game via reflection.</summary>
    public class TwitchRewardsComponent : GameComponent
    {
        public TwitchRewardsComponent(Game game)
        {
            TwitchRewards.ClearPendingChoices();
        }

        public override void GameComponentUpdate()
        {
            // Wait for a colony to deliver to; events received meanwhile stay queued.
            if (Find.AnyPlayerHomeMap == null)
                return;
            TwitchRewards.ProcessNotices();
            TwitchRewards.CheckConnection();
            TwitchRewards.ShowNextChoice(); // once the open choice is answered, the next one appears
        }
    }

    public static class TwitchRewards
    {
        private static readonly GiftGrouper grouper = new GiftGrouper();
        private static readonly List<SubEvent> ready = new List<SubEvent>();

        private static int seenDrops, seenConnects;
        private static bool warnedDrop;

        /// <summary>Red letter when an established chat connection drops; a message once it's back.</summary>
        public static void CheckConnection()
        {
            int drops = TwitchChatClient.Drops, connects = TwitchChatClient.Connects;
            if (drops != seenDrops)
            {
                seenDrops = drops;
                seenConnects = connects; // only a join after this drop counts as "back"
                warnedDrop = true;
                string label = "TwitchColonists_Twitch_DroppedLabel".Translate();
                string text = "TwitchColonists_Twitch_DroppedText".Translate(TwitchChatClient.NormalizeChannel(TwitchRewardsMod.Settings.channel));
                TwitchEventLog.Write(label + ": " + text);
                Find.LetterStack.ReceiveLetter(label, text, LetterDefOf.ThreatBig);
            }
            else if (connects != seenConnects)
            {
                seenConnects = connects;
                if (warnedDrop)
                {
                    warnedDrop = false;
                    Notify("TwitchColonists_Twitch_Reconnected".Translate(), MessageTypeDefOf.PositiveEvent, historical: false);
                }
            }
        }

        /// <summary>Logs a message to the event log and shows it in game.</summary>
        public static void Notify(string text, MessageTypeDef type, LookTargets targets = null, bool historical = true)
        {
            TwitchEventLog.Write(text);
            if (targets != null)
                Messages.Message(text, targets, type, historical);
            else
                Messages.Message(text, type, historical);
        }

        /// <summary>Groups received notices into sub events and handles those that are ready.</summary>
        public static void ProcessNotices()
        {
            grouper.bitsPerPoint = TwitchRewardsMod.Settings.bitsPerPoint;
            grouper.pointsPerSub = TwitchRewardsMod.Settings.pointsPerSub;
            while (TwitchChatClient.Notices.TryDequeue(out SubNotice notice))
            {
                if (notice.kind == SubNoticeKind.Cheer && !TwitchRewardsMod.Settings.bitsEnabled)
                    continue; // bits switched off: not rewarded, not banked
                grouper.Add(notice, ready);
                // Every cheer is logged with what's banked afterwards, including ones too small to reward yet.
                if (notice.kind == SubNoticeKind.Cheer)
                    TwitchEventLog.Write("TwitchColonists_Twitch_LogCheer".Translate(notice.name, notice.bits,
                        grouper.BankedBits(notice.login), grouper.bitsPerPoint));
            }
            grouper.Flush(System.DateTime.UtcNow, ready);
            foreach (SubEvent ev in ready)
                Handle(ev);
            ready.Clear();
        }

        /// <summary>
        /// Rewards waiting for the player's choice. Only one choice popup is shown at a time (RimWorld
        /// replaces an open window of the same type), so later ones wait here until it's answered.
        /// </summary>
        private static readonly Queue<KeyValuePair<SubEvent, List<Dictionary<RewardKind, int>>>> pendingChoices =
            new Queue<KeyValuePair<SubEvent, List<Dictionary<RewardKind, int>>>>();

        public static int PendingChoiceCount => pendingChoices.Count;

        /// <summary>Opens the next waiting choice, unless one is already on screen.</summary>
        public static void ShowNextChoice()
        {
            if (pendingChoices.Count == 0 || Find.WindowStack.IsOpen<Dialog_ChooseReward>())
                return;
            var next = pendingChoices.Dequeue();
            Find.WindowStack.Add(new Dialog_ChooseReward(next.Key, next.Value));
        }

        /// <summary>A new or loaded game starts with no waiting choices (they belonged to the previous game).</summary>
        public static void ClearPendingChoices() => pendingChoices.Clear();

        public static void Handle(SubEvent ev, bool retriggered = false)
        {
            // The one line per event that carries its data, so the log window can re-trigger it.
            var logTxt = "TwitchColonists_Twitch_LogReceived".Translate(ev.name, Worth(ev));
            if (retriggered)
            {
                logTxt += " " + "TwitchColonists_Twitch_LogRetriggered".Translate();
            }
            TwitchEventLog.Write(logTxt, ev);
            List<Dictionary<RewardKind, int>> options = Options(ev.points, TwitchRewardsMod.Settings.tiers);
            if (options.Count == 1)
                Deliver(ev, options[0]);
            else if (options.Count > 1)
                QueueChoice(ev, options, reprompted: false);
            // No tier is small enough for this many points: nothing to give.
        }

        /// <summary>
        /// Shows the reward choice for an event again (from the event log), with the options the current
        /// tiers give. Unlike Handle it doesn't log a new "received" line; it always asks, even if only one
        /// option fits now.
        /// </summary>
        public static void Reprompt(SubEvent ev)
        {
            List<Dictionary<RewardKind, int>> options = Options(ev.points, TwitchRewardsMod.Settings.tiers);
            if (options.Count == 0)
            {
                Notify("TwitchColonists_Twitch_RepromptNoOptions".Translate(ev.name, Worth(ev)), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }
            QueueChoice(ev, options, reprompted: true);
        }

        /// <summary>Logs the choice (re-promptable from the log) and queues its popup.</summary>
        private static void QueueChoice(SubEvent ev, List<Dictionary<RewardKind, int>> options, bool reprompted)
        {
            string text = "TwitchColonists_Twitch_ChoiceTitle".Translate(ev.name, Worth(ev)) + " Options: " + string.Join(" | ", options.Select(Label));
            if (reprompted)
                text += " " + "TwitchColonists_Twitch_LogReprompted".Translate();
            TwitchEventLog.Write(text, ev, choice: true);
            pendingChoices.Enqueue(new KeyValuePair<SubEvent, List<Dictionary<RewardKind, int>>>(ev, options));
            ShowNextChoice();
        }

        /// <summary>
        /// One option per tier that fits: as many of that tier as possible, the remainder filled greedily
        /// with smaller tiers. With tiers 1 → pawn and 5 → crate, 7 points offer "1 crate + 2 pawns" or "7 pawns".
        /// Tier thresholds (<see cref="RewardTier.subs"/>) are in points; the field keeps its name for saved settings.
        /// </summary>
        public static List<Dictionary<RewardKind, int>> Options(int points, List<RewardTier> tiers)
        {
            List<RewardTier> sorted = tiers.Where(t => t.subs > 0).OrderByDescending(t => t.subs).ToList();
            var options = new List<Dictionary<RewardKind, int>>();
            for (int i = 0; i < sorted.Count; i++)
            {
                if (sorted[i].subs > points)
                    continue;
                var parts = new Dictionary<RewardKind, int>();
                int left = points;
                for (int j = i; j < sorted.Count; j++)
                {
                    int amount = left / sorted[j].subs;
                    if (amount == 0)
                        continue;
                    parts.TryGetValue(sorted[j].kind, out int had);
                    parts[sorted[j].kind] = had + amount;
                    left -= amount * sorted[j].subs;
                }
                if (!options.Any(o => o.Count == parts.Count && !o.Except(parts).Any()))
                    options.Add(parts);
            }
            return options;
        }

        public static string Label(Dictionary<RewardKind, int> option) =>
            string.Join(" + ", option.Select(p => ("TwitchColonists_Twitch_Option" + p.Key).Translate(p.Value).ToString()));

        /// <summary>"3 subs, worth 15 points".</summary>
        public static string Worth(SubEvent ev) =>
            ev.bits > 0
                ? (ev.points == 1 ? "TwitchColonists_Twitch_WorthBitsOnePoint" : "TwitchColonists_Twitch_WorthBits").Translate(ev.bits, ev.points)
                : (ev.points == 1 ? "TwitchColonists_Twitch_WorthOnePoint" : ev.count == 1 ? "TwitchColonists_Twitch_WorthOne" : "TwitchColonists_Twitch_Worth")
                    .Translate(ev.count, ev.points);

        public static void Deliver(SubEvent ev, Dictionary<RewardKind, int> option)
        {
            string name = ev.name;
            if (!TryFindTarget(out Map map, out IntVec3 cell))
            {
                Notify("TwitchColonists_Twitch_NoMap".Translate(name), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            foreach (KeyValuePair<RewardKind, int> part in option)
            {
                switch (part.Key)
                {
                    case RewardKind.Pawn:
                        SpawnPawns(ev, part.Value, cell, map);
                        break;
                    case RewardKind.SupplyCrate:
                        for (int i = 0; i < part.Value; i++)
                            DropSupplyCrate(cell, map);
                        break;
                    case RewardKind.Raid:
                        for (int i = 0; i < part.Value; i++)
                            SpawnRaid(ev, map);
                        break;
                }
            }
            Notify("TwitchColonists_Twitch_Delivered".Translate(name, Worth(ev), Label(option)),
                MessageTypeDefOf.PositiveEvent, new LookTargets(cell, map));
        }

        /// <summary>Spawn point on the current map, else on any colony map; else the colony's trade drop spot.</summary>
        private static bool TryFindTarget(out Map map, out IntVec3 cell)
        {
            ThingDef def = TwitchRewardsDefOf.TwitchColonists_TwitchSpawnPoint;
            Map current = Find.CurrentMap;
            Thing spot = current?.listerThings.ThingsOfDef(def).FirstOrDefault();
            if (spot == null)
                spot = Find.Maps.Where(m => m.IsPlayerHome)
                    .Select(m => m.listerThings.ThingsOfDef(def).FirstOrDefault())
                    .FirstOrDefault(t => t != null);
            if (spot != null)
            {
                map = spot.Map;
                cell = spot.Position;
                return true;
            }

            map = current != null && current.IsPlayerHome ? current : Find.AnyPlayerHomeMap;
            if (map == null)
            {
                cell = IntVec3.Invalid;
                return false;
            }
            cell = DropCellFinder.TradeDropSpot(map);
            Notify("TwitchColonists_Twitch_NoSpawnPoint".Translate(), MessageTypeDefOf.CautionInput, historical: false);
            return true;
        }

        private static bool SpawnRaid(SubEvent ev, Map map)
        {
            IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, map);

            parms.forced = true;

            return IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);
        }

        /// <summary>
        /// Named after the subscriber. A lone colonist whose name isn't taken gets it plain ("Alice");
        /// otherwise they're numbered after the highest existing one (Alice2, Alice3, ...), so someone
        /// subbing again later still gets a unique colonist. Anonymous gifts get no nickname, so the
        /// colonists keep their generated names.
        /// </summary>
        private static void SpawnPawns(SubEvent ev, int count, IntVec3 cell, Map map)
        {
            TwitchRewardsSettings settings = TwitchRewardsMod.Settings;
            bool armed = settings.fitGear && settings.armColonists;
            string nick = "";
            bool numbered = false;
            if (!ev.anonymous)
            {
                // The lookup uses a fixed base (room for a 4-digit number, like the dialog) so a long name's
                // colonists are always found; the nickname itself keeps as much of the name as fits.
                nick = Truncate(ev.name, Dialog_SpawnColonists.MaxNickLength - 4);
                numbered = count > 1 || MassColonistsDebugActions.HighestExistingNumber(nick, ev.name) > 0;
            }
            MassColonistsDebugActions.Spawn(new SpawnOptions
            {
                count = count,
                nick = nick,
                fullNick = ev.anonymous ? null : ev.name,
                numbered = numbered,
                favoriteColor = ev.anonymous ? null : MatchColor(ev.color),
                // Picked before these colonists exist, so they don't count toward the colony's gear median.
                gearKind = settings.fitGear ? ProgressionGear.PickGearKind(armed, settings.gearValueFactor) : null,
                gearWeapons = armed,
                dropPods = true,
                anyXenotype = settings.anyXenotype,
            }, cell, map);
        }

        private static string Truncate(string text, int max) => text.Length > max ? text.Substring(0, max) : text;

        /// <summary>
        /// The game color (the ones offered as favorite colors) closest to a Twitch "#RRGGBB" name color,
        /// using the "redmean" weighted RGB distance. Null when the user has no color set.
        /// </summary>
        public static ColorDef MatchColor(string hex)
        {
            if (hex.NullOrEmpty() || !ColorUtility.TryParseHtmlString(hex, out Color target))
                return null;
            ColorDef best = null;
            float bestDistance = float.MaxValue;
            foreach (ColorDef def in DefDatabase<ColorDef>.AllDefsListForReading)
            {
                if (def.colorType != ColorType.Ideo && def.colorType != ColorType.Misc)
                    continue;
                Color c = def.color;
                float meanRed = (c.r + target.r) / 2f;
                float dr = c.r - target.r, dg = c.g - target.g, db = c.b - target.b;
                float distance = (2f + meanRed) * dr * dr + 4f * dg * dg + (3f - meanRed) * db * db;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = def;
                }
            }
            return best;
        }

        /// <summary>
        /// Same generation as the vanilla debug action "Spawn thing set" -> TraderStock: the def's own debug
        /// params, so a random trader kind of any type. Everything is dropped in pods, including any
        /// slaves or animals the trader carries.
        /// </summary>
        private static void DropSupplyCrate(IntVec3 cell, Map map)
        {
            ThingSetMakerDef def = ThingSetMakerDefOf.TraderStock;
            var items = def.root.Generate(def.debugParams);
            if (items.Count > 0)
                DropPodUtility.DropThingsNear(cell, map, items, forbid: false);
        }

        /// <summary>Feeds fake notices through the same grouping as real chat, including out-of-order gifts.</summary>
        [DebugAction("Pawns", "Simulate Twitch subs...", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void SimulateSubs()
        {
            var menu = new List<FloatMenuOption>
            {
                new FloatMenuOption("1 sub", () => Simulate(SubNoticeKind.Sub, 1)),
                new FloatMenuOption("1 Tier 2 sub", () => Simulate(SubNoticeKind.Sub, 1, plan: "2000")),
                new FloatMenuOption("1 Tier 3 sub", () => Simulate(SubNoticeKind.Sub, 1, plan: "3000")),
                new FloatMenuOption("1 gift sub", () => Simulate(SubNoticeKind.Gift, 1)),
                new FloatMenuOption("3 Tier 2 gift subs", () => SimulateBulk(3, announcementFirst: true, plan: "2000")),
                new FloatMenuOption("Cheer 300 bits (banked; twice makes a point)", () => SimulateCheer(300)),
                new FloatMenuOption("Cheer 500 bits", () => SimulateCheer(500)),
                new FloatMenuOption("Cheer 2600 bits", () => SimulateCheer(2600)),
                new FloatMenuOption("Anonymous cheer 1000 bits", () => SimulateCheer(1000, anonymous: true)),
            };
            foreach (int subs in new[] { 5, 7, 10 })
            {
                menu.Add(new FloatMenuOption(subs + " gift subs, announcement first", () => SimulateBulk(subs, announcementFirst: true)));
                menu.Add(new FloatMenuOption(subs + " gift subs, announcement last", () => SimulateBulk(subs, announcementFirst: false)));
            }
            menu.Add(new FloatMenuOption("5 gift subs, no announcement",
                () => { for (int i = 0; i < 5; i++) Simulate(SubNoticeKind.Gift, 0); }));
            menu.Add(new FloatMenuOption("5 anonymous gift subs", () =>
            {
                Simulate(SubNoticeKind.BulkGift, 5, anonymous: true);
                for (int i = 0; i < 5; i++)
                    Simulate(SubNoticeKind.Gift, 0, anonymous: true);
            }));
            Find.WindowStack.Add(new FloatMenu(menu));
        }

        /// <summary>Through the real parser (as a chat message with a bits tag), then banked like a real cheer.</summary>
        private static void SimulateCheer(int bits, bool anonymous = false)
        {
            string login = anonymous ? "ananonymouscheerer" : "testgifter";
            string line = "@bits=" + bits + ";color=" + (anonymous ? "" : "#9146FF") + ";display-name=" + (anonymous ? "AnAnonymousCheerer" : "TestGifter") +
                          " :" + login + "!" + login + "@" + login + ".tmi.twitch.tv PRIVMSG #test :Cheer" + bits + " test";
            if (SubNoticeParser.TryParse(line, System.DateTime.UtcNow, out SubNotice notice))
                TwitchChatClient.Notices.Enqueue(notice);
            else
                Messages.Message("Simulated cheer of " + bits + " bits was not recognized.", MessageTypeDefOf.NeutralEvent, historical: false);
        }

        private static void SimulateBulk(int subs, bool announcementFirst, string plan = "1000")
        {
            if (announcementFirst)
                Simulate(SubNoticeKind.BulkGift, subs, plan: plan);
            for (int i = 0; i < subs; i++)
                Simulate(SubNoticeKind.Gift, 0, plan: plan);
            if (!announcementFirst)
                Simulate(SubNoticeKind.BulkGift, subs, plan: plan);
        }

        private static void Simulate(SubNoticeKind kind, int count, bool anonymous = false, string plan = "1000") =>
            TwitchChatClient.Notices.Enqueue(new SubNotice
            {
                kind = kind, count = count, anonymous = anonymous, receivedUtc = System.DateTime.UtcNow,
                tierMultiplier = SubNoticeParser.TierMultiplier(plan),
                login = anonymous ? "ananonymousgifter" : "testgifter",
                color = anonymous ? "" : "#9146FF",
                name = anonymous ? "AnAnonymousGifter" : "TestGifter",
            });
    }

    public class Dialog_ChooseReward : Window
    {
        private const float DismissHoldSeconds = 3f;

        private readonly SubEvent ev;
        private readonly List<Dictionary<RewardKind, int>> options;
        private float dismissHoldStart = -1f; // realtime, so the hold works while paused

        public Dialog_ChooseReward(SubEvent ev, List<Dictionary<RewardKind, int>> options)
        {
            this.ev = ev;
            this.options = options;
            forcePause = TwitchRewardsMod.Settings.pauseOnChoice;
            absorbInputAroundWindow = forcePause;
            draggable = true;
            // A reward shouldn't be lost to a stray click or Escape: dismissing needs a 3-second hold.
            doCloseX = false;
            closeOnClickedOutside = false;
            closeOnCancel = false;
            closeOnAccept = false;
        }

        public override Vector2 InitialSize => new Vector2(420f, 180f + options.Count * 40f);

        public override void DoWindowContents(Rect inRect)
        {
            float y = inRect.y;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 35f), "TwitchColonists_Twitch_ChoiceTitle".Translate(ev.name, TwitchRewards.Worth(ev)));
            y += 38f;
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f), "TwitchColonists_Twitch_ChoiceHint".Translate());
            y += 24f;
            int waiting = TwitchRewards.PendingChoiceCount;
            if (waiting > 0)
            {
                GUI.color = Color.gray;
                Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f), "TwitchColonists_Twitch_ChoicesWaiting".Translate(waiting));
                GUI.color = Color.white;
            }
            y += 30f;

            foreach (Dictionary<RewardKind, int> option in options)
            {
                if (Widgets.ButtonText(new Rect(inRect.x, y, inRect.width, 35f), TwitchRewards.Label(option)))
                {
                    Close();
                    TwitchRewards.Deliver(ev, option);
                    return;
                }
                y += 40f;
            }

            y += 5f;
            DoDismissButton(new Rect(inRect.x, y, inRect.width, 35f));
        }

        /// <summary>Dismisses without a reward once held for <see cref="DismissHoldSeconds"/>; releasing or moving off resets it.</summary>
        private void DoDismissButton(Rect rect)
        {
            bool holding = Mouse.IsOver(rect) && Input.GetMouseButton(0);
            if (!holding)
                dismissHoldStart = -1f;
            else if (dismissHoldStart < 0f)
                dismissHoldStart = Time.realtimeSinceStartup;

            float held = dismissHoldStart < 0f ? 0f : Time.realtimeSinceStartup - dismissHoldStart;
            string label = held > 0f
                ? "TwitchColonists_Twitch_Dismissing".Translate((DismissHoldSeconds - held).ToString("0.0"))
                : "TwitchColonists_Twitch_Dismiss".Translate();
            Widgets.ButtonText(rect, label); // drawn for looks; the hold below does the work
            if (held > 0f)
                Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(held / DismissHoldSeconds), rect.height),
                    new Color(1f, 0.3f, 0.3f, 0.35f));

            if (held >= DismissHoldSeconds)
            {
                Close();
                TwitchRewards.Notify("TwitchColonists_Twitch_Dismissed".Translate(ev.name, TwitchRewards.Worth(ev)),
                    MessageTypeDefOf.NeutralEvent, historical: false);
            }
        }
    }
}