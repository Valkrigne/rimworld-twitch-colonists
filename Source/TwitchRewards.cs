using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;

namespace MassColonistsWithRename
{
    public enum RewardKind
    {
        Pawn,
        SupplyCrate,
    }

    /// <summary>"Every <see cref="subs"/> subs given at once earn one <see cref="kind"/>."</summary>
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
            Scribe_Collections.Look(ref tiers, "tiers", LookMode.Deep);
        }
    }

    public class TwitchRewardsMod : Mod
    {
        public static TwitchRewardsSettings Settings;

        private List<string> subsBuffers;

        public TwitchRewardsMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<TwitchRewardsSettings>();
            if (Settings.tiers == null) // first run, or settings saved before tiers existed
                Settings.tiers = TwitchRewardsSettings.DefaultTiers();
            ApplyConnection();
        }

        public override string SettingsCategory() => "MassColonists_Twitch_SettingsCategory".Translate();

        public override void WriteSettings()
        {
            base.WriteSettings();
            ApplyConnection();
        }

        private static void ApplyConnection()
        {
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

            list.CheckboxLabeled("MassColonists_Twitch_Enabled".Translate(), ref Settings.enabled);
            Settings.channel = list.TextEntryLabeled("MassColonists_Twitch_Channel".Translate(), Settings.channel);
            list.Label("MassColonists_Twitch_Status".Translate(TwitchChatClient.Status));
            if (list.ButtonText("MassColonists_Twitch_Reconnect".Translate()))
                ApplyConnection();
            list.CheckboxLabeled("MassColonists_Twitch_PauseOnChoice".Translate(), ref Settings.pauseOnChoice);

            list.GapLine();
            list.Label("MassColonists_Twitch_TiersHeader".Translate());

            List<RewardTier> tiers = Settings.tiers;
            if (subsBuffers == null || subsBuffers.Count != tiers.Count)
                subsBuffers = tiers.Select(t => t.subs.ToString()).ToList();

            for (int i = 0; i < tiers.Count; i++)
            {
                RewardTier tier = tiers[i];
                Rect row = list.GetRect(30f);
                float x = row.x;

                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(x, row.y, 60f, row.height), "MassColonists_Twitch_Subs".Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                x += 60f;

                string buffer = subsBuffers[i];
                Widgets.TextFieldNumeric(new Rect(x, row.y, 70f, row.height), ref tier.subs, ref buffer, 1, 10000);
                subsBuffers[i] = buffer;
                x += 80f;

                if (Widgets.ButtonText(new Rect(x, row.y, 260f, row.height), KindLabel(tier.kind)))
                {
                    var menu = new List<FloatMenuOption>();
                    foreach (RewardKind kind in new[] { RewardKind.Pawn, RewardKind.SupplyCrate })
                        menu.Add(new FloatMenuOption(KindLabel(kind), () => tier.kind = kind));
                    Find.WindowStack.Add(new FloatMenu(menu));
                }
                x += 270f;

                if (Widgets.ButtonText(new Rect(x, row.y, 90f, row.height), "MassColonists_Twitch_RemoveTier".Translate()))
                {
                    tiers.RemoveAt(i);
                    subsBuffers = null;
                    break;
                }
                list.Gap(4f);
            }

            if (list.ButtonText("MassColonists_Twitch_AddTier".Translate()))
            {
                int next = tiers.Count == 0 ? 1 : tiers.Max(t => t.subs) * 2;
                tiers.Add(new RewardTier(next, RewardKind.SupplyCrate));
                subsBuffers = null;
            }

            list.End();
        }

        private static string KindLabel(RewardKind kind) => ("MassColonists_Twitch_Kind" + kind).Translate();
    }

    [DefOf]
    public static class TwitchRewardsDefOf
    {
        public static ThingDef MassColonists_TwitchSpawnPoint;

        static TwitchRewardsDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(TwitchRewardsDefOf));
    }

    /// <summary>Hands queued Twitch events to the game on the main thread. Created by the game via reflection.</summary>
    public class TwitchRewardsComponent : GameComponent
    {
        public TwitchRewardsComponent(Game game) { }

        public override void GameComponentUpdate()
        {
            // Wait for a colony to deliver to; events received meanwhile stay queued.
            if (Find.AnyPlayerHomeMap == null)
                return;
            TwitchRewards.ProcessNotices();
        }
    }

    public static class TwitchRewards
    {
        private static readonly GiftGrouper grouper = new GiftGrouper();
        private static readonly List<SubEvent> ready = new List<SubEvent>();

        /// <summary>Groups received notices into sub events and handles those that are ready.</summary>
        public static void ProcessNotices()
        {
            while (TwitchChatClient.Notices.TryDequeue(out SubNotice notice))
                grouper.Add(notice, ready);
            grouper.Flush(System.DateTime.UtcNow, ready);
            foreach (SubEvent ev in ready)
                Handle(ev);
            ready.Clear();
        }

        public static void Handle(SubEvent ev)
        {
            List<Dictionary<RewardKind, int>> options = Options(ev.count, TwitchRewardsMod.Settings.tiers);
            if (options.Count == 1)
                Deliver(ev, options[0]);
            else if (options.Count > 1)
                Find.WindowStack.Add(new Dialog_ChooseReward(ev, options));
            // No tier is small enough for this many subs: nothing to give.
        }

        /// <summary>
        /// One option per tier that fits: as many of that tier as possible, the remainder filled greedily
        /// with smaller tiers. With tiers 1 → pawn and 5 → crate, 7 subs offer "1 crate + 2 pawns" or "7 pawns".
        /// </summary>
        public static List<Dictionary<RewardKind, int>> Options(int subs, List<RewardTier> tiers)
        {
            List<RewardTier> sorted = tiers.Where(t => t.subs > 0).OrderByDescending(t => t.subs).ToList();
            var options = new List<Dictionary<RewardKind, int>>();
            for (int i = 0; i < sorted.Count; i++)
            {
                if (sorted[i].subs > subs)
                    continue;
                var parts = new Dictionary<RewardKind, int>();
                int left = subs;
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
            string.Join(" + ", option.Select(p => ("MassColonists_Twitch_Option" + p.Key).Translate(p.Value).ToString()));

        public static void Deliver(SubEvent ev, Dictionary<RewardKind, int> option)
        {
            string name = ev.name;
            if (!TryFindTarget(out Map map, out IntVec3 cell))
            {
                Messages.Message("MassColonists_Twitch_NoMap".Translate(name), MessageTypeDefOf.RejectInput, historical: false);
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
                }
            }
            Messages.Message("MassColonists_Twitch_Delivered".Translate(name, Label(option)),
                new LookTargets(cell, map), MessageTypeDefOf.PositiveEvent);
        }

        /// <summary>Spawn point on the current map, else on any colony map; else the colony's trade drop spot.</summary>
        private static bool TryFindTarget(out Map map, out IntVec3 cell)
        {
            ThingDef def = TwitchRewardsDefOf.MassColonists_TwitchSpawnPoint;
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
            Messages.Message("MassColonists_Twitch_NoSpawnPoint".Translate(), MessageTypeDefOf.CautionInput, historical: false);
            return true;
        }

        /// <summary>
        /// Named after the subscriber; numbered (Name1, Name2, ...) when more than one, like the dialog.
        /// Anonymous gifts get no nickname, so the colonists keep their generated names.
        /// </summary>
        private static void SpawnPawns(SubEvent ev, int count, IntVec3 cell, Map map)
        {
            bool numbered = count > 1;
            int maxLength = numbered ? Dialog_SpawnColonists.MaxNickLength - 4 : Dialog_SpawnColonists.MaxNickLength;
            string nick = ev.anonymous ? "" : ev.name.Length > maxLength ? ev.name.Substring(0, maxLength) : ev.name;
            MassColonistsDebugActions.Spawn(new SpawnOptions
            {
                count = count, nick = nick, numbered = numbered,
                favoriteColor = ev.anonymous ? null : MatchColor(ev.color),
            }, cell, map);
        }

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
        /// Like the vanilla "spawn trader stock" debug action: a random orbital trader's stock, dropped in
        /// pods. Items only; generated slaves and animals are discarded.
        /// </summary>
        private static void DropSupplyCrate(IntVec3 cell, Map map)
        {
            List<TraderKindDef> traders = DefDatabase<TraderKindDef>.AllDefsListForReading.Where(t => t.orbital).ToList();
            if (traders.Count == 0)
                return;
            var parms = default(ThingSetMakerParams);
            parms.traderDef = traders.RandomElement();
            parms.tile = map.Tile;

            var items = new List<Thing>();
            foreach (Thing thing in ThingSetMakerDefOf.TraderStock.root.Generate(parms))
            {
                if (thing is Pawn pawn)
                    Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Discard);
                else
                    items.Add(thing);
            }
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
                new FloatMenuOption("1 gift sub", () => Simulate(SubNoticeKind.Gift, 1)),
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

        private static void SimulateBulk(int subs, bool announcementFirst)
        {
            if (announcementFirst)
                Simulate(SubNoticeKind.BulkGift, subs);
            for (int i = 0; i < subs; i++)
                Simulate(SubNoticeKind.Gift, 0);
            if (!announcementFirst)
                Simulate(SubNoticeKind.BulkGift, subs);
        }

        private static void Simulate(SubNoticeKind kind, int count, bool anonymous = false) =>
            TwitchChatClient.Notices.Enqueue(new SubNotice
            {
                kind = kind, count = count, anonymous = anonymous, receivedUtc = System.DateTime.UtcNow,
                login = anonymous ? "ananonymousgifter" : "testgifter",
                color = anonymous ? "" : "#9146FF",
                name = anonymous ? "AnAnonymousGifter" : "TestGifter",
            });
    }

    public class Dialog_ChooseReward : Window
    {
        private readonly SubEvent ev;
        private readonly List<Dictionary<RewardKind, int>> options;

        public Dialog_ChooseReward(SubEvent ev, List<Dictionary<RewardKind, int>> options)
        {
            this.ev = ev;
            this.options = options;
            forcePause = TwitchRewardsMod.Settings.pauseOnChoice;
            absorbInputAroundWindow = forcePause;
            draggable = true;
            // A reward shouldn't be lost to a stray click or Escape.
            doCloseX = false;
            closeOnClickedOutside = false;
            closeOnCancel = false;
            closeOnAccept = false;
        }

        public override Vector2 InitialSize => new Vector2(420f, 110f + options.Count * 40f);

        public override void DoWindowContents(Rect inRect)
        {
            float y = inRect.y;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 35f), "MassColonists_Twitch_ChoiceTitle".Translate(ev.name, ev.count));
            y += 38f;
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f), "MassColonists_Twitch_ChoiceHint".Translate());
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
        }
    }
}
