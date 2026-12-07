using System.Collections.Generic;
using System.Linq;
using TwitchConnector;
using UnityEngine;
using Verse;

namespace TwitchColonists
{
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
        public bool pauseOnChoice = true;
        public bool anyXenotype;
        public bool fitGear = true;
        public bool armColonists = true;
        public float gearValueFactor = 1f;
        public int pointsPerSub = 1;
        public bool bitsEnabled = true;
        public int bitsPerPoint = 500;
        public List<RewardTier> tiers = DefaultTiers();
        /// <summary>Most of a kind one preset option may give before the player allocates by hand; 0 = no limit.</summary>
        public Dictionary<RewardKind, int> maxPerKind = DefaultMaxPerKind();

        public static List<RewardTier> DefaultTiers() => new List<RewardTier>
        {
            new RewardTier(1, RewardKind.Pawn),
            new RewardTier(5, RewardKind.SupplyCrate),
        };

        public static Dictionary<RewardKind, int> DefaultMaxPerKind() => new Dictionary<RewardKind, int>
        {
            { RewardKind.Pawn, 10 },
            { RewardKind.SupplyCrate, 5 },
            { RewardKind.Raid, 2 },
        };

        public int MaxFor(RewardKind kind) => maxPerKind.TryGetValue(kind, out int max) ? max : 0;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref pauseOnChoice, "pauseOnChoice", true);
            Scribe_Values.Look(ref anyXenotype, "anyXenotype");
            Scribe_Values.Look(ref fitGear, "fitGear", true);
            Scribe_Values.Look(ref armColonists, "armColonists", true);
            Scribe_Values.Look(ref gearValueFactor, "gearValueFactor", 1f);
            Scribe_Values.Look(ref pointsPerSub, "pointsPerSub", 1);
            Scribe_Values.Look(ref bitsEnabled, "bitsEnabled", true);
            Scribe_Values.Look(ref bitsPerPoint, "bitsPerPoint", 500);
            Scribe_Collections.Look(ref tiers, "tiers", LookMode.Deep);
            Scribe_Collections.Look(ref maxPerKind, "maxPerKind", LookMode.Value, LookMode.Value);
        }
    }

    public class TwitchRewardsMod : Mod
    {
        public static TwitchRewardsSettings Settings;

        private List<string> subsBuffers;
        private string bitsBuffer;
        private string pointsPerSubBuffer;
        private readonly Dictionary<RewardKind, string> maxBuffers = new Dictionary<RewardKind, string>();
        private Vector2 settingsScroll;
        private float settingsHeight; // measured on the previous frame

        public TwitchRewardsMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<TwitchRewardsSettings>();
            if (Settings.tiers == null) // first run, or settings saved before tiers existed
                Settings.tiers = TwitchRewardsSettings.DefaultTiers();
            if (Settings.maxPerKind == null) // settings saved before the limits existed
                Settings.maxPerKind = TwitchRewardsSettings.DefaultMaxPerKind();
            TwitchFeed.Hook();
        }

        public override string SettingsCategory() => "TwitchColonists_Twitch_SettingsCategory".Translate();

        public override void DoSettingsWindowContents(Rect inRect)
        {
            // Scroll: enough reward tiers overflow the window.
            var viewRect = new Rect(0f, 0f, inRect.width - 16f, Mathf.Max(settingsHeight, inRect.height));
            Widgets.BeginScrollView(inRect, ref settingsScroll, viewRect);
            var list = new Listing_Standard { maxOneColumn = true }; // never wrap into a second column
            list.Begin(viewRect);

            // The channel and connection are Twitch Connector's settings.
            list.Label("TwitchColonists_Twitch_Status".Translate(TwitchChat.Status));
            GUI.color = Color.gray;
            list.Label("TwitchColonists_Twitch_ConnectionHint".Translate());
            GUI.color = Color.white;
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
                    foreach (RewardKind kind in TwitchRewards.Kinds)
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

            list.GapLine();
            list.Label("TwitchColonists_Twitch_MaxHeader".Translate());
            foreach (RewardKind kind in TwitchRewards.Kinds)
            {
                int max = Settings.MaxFor(kind);
                maxBuffers.TryGetValue(kind, out string buffer);
                NumericRow(list, KindLabel(kind), ref max, ref buffer, 0, 10000);
                maxBuffers[kind] = buffer;
                Settings.maxPerKind[kind] = max;
            }

            settingsHeight = list.CurHeight;
            list.End();
            Widgets.EndScrollView();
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

        public static string KindLabel(RewardKind kind) => ("TwitchColonists_Twitch_Kind" + kind).Translate();
    }
}
