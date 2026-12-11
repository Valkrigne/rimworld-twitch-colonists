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
        /// <summary>Most of this tier one preset option may give before the player allocates by hand; 0 = no limit.</summary>
        public int max = Unset;

        /// <summary>Only while loading settings saved before tiers had their own limit.</summary>
        internal const int Unset = -1;

        public RewardTier() { }

        public RewardTier(int subs, RewardKind kind)
        {
            this.subs = subs;
            this.kind = kind;
            max = DefaultMax(kind);
        }

        /// <summary>The limit a new tier starts with.</summary>
        public static int DefaultMax(RewardKind kind)
        {
            switch (kind)
            {
                case RewardKind.Pawn: return 10;
                case RewardKind.SupplyCrate: return 5;
                case RewardKind.Raid: return 2;
                default: return 0;
            }
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref subs, "subs", 1);
            Scribe_Values.Look(ref kind, "kind");
            Scribe_Values.Look(ref max, "max", Unset);
        }
    }

    public class TwitchRewardsSettings : ModSettings
    {
        public bool pauseOnChoice = true;
        /// <summary>When a viewer asked in chat doesn't answer in time: pick one of the options at random, rather than show the popup.</summary>
        public bool randomIfNoChatAnswer;
        /// <summary>With a bot account in Twitch Connector, the viewer is asked to choose their reward in chat first.</summary>
        public bool chatChoices = true;
        /// <summary>How long a viewer asked in chat has to choose, in seconds. The in-game tests set it to 0.</summary>
        public int chatAnswerSeconds = DefaultChatAnswerSeconds;
        public const int DefaultChatAnswerSeconds = 120, MinChatAnswerSeconds = 10, MaxChatAnswerSeconds = 600;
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
            Scribe_Values.Look(ref pauseOnChoice, "pauseOnChoice", true);
            Scribe_Values.Look(ref randomIfNoChatAnswer, "randomIfNoChatAnswer");
            Scribe_Values.Look(ref chatChoices, "chatChoices", true);
            Scribe_Values.Look(ref chatAnswerSeconds, "chatAnswerSeconds", DefaultChatAnswerSeconds);
            if (Scribe.mode == LoadSaveMode.LoadingVars) // not while saving: the in-game tests set 0 for a moment
                chatAnswerSeconds = Mathf.Clamp(chatAnswerSeconds, MinChatAnswerSeconds, MaxChatAnswerSeconds);
            Scribe_Values.Look(ref anyXenotype, "anyXenotype");
            Scribe_Values.Look(ref fitGear, "fitGear", true);
            Scribe_Values.Look(ref armColonists, "armColonists", true);
            Scribe_Values.Look(ref gearValueFactor, "gearValueFactor", 1f);
            Scribe_Values.Look(ref pointsPerSub, "pointsPerSub", 1);
            Scribe_Values.Look(ref bitsEnabled, "bitsEnabled", true);
            Scribe_Values.Look(ref bitsPerPoint, "bitsPerPoint", 500);
            Scribe_Collections.Look(ref tiers, "tiers", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.LoadingVars && tiers != null)
            {
                // Settings saved when the limits were per reward kind: each tier takes its kind's old limit.
                Dictionary<RewardKind, int> maxPerKind = null;
                Scribe_Collections.Look(ref maxPerKind, "maxPerKind", LookMode.Value, LookMode.Value);
                foreach (RewardTier tier in tiers)
                    if (tier.max == RewardTier.Unset)
                        tier.max = maxPerKind != null
                            ? (maxPerKind.TryGetValue(tier.kind, out int max) ? max : 0)
                            : RewardTier.DefaultMax(tier.kind);
            }
        }
    }

    public class TwitchRewardsMod : Mod
    {
        public static TwitchRewardsSettings Settings;

        private List<string> subsBuffers, maxBuffers;
        private string bitsBuffer, chatAnswerBuffer;
        private string pointsPerSubBuffer;
        private Vector2 settingsScroll;
        private float settingsHeight; // measured on the previous frame

        public TwitchRewardsMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<TwitchRewardsSettings>();
            if (Settings.tiers == null) // first run, or settings saved before tiers existed
                Settings.tiers = TwitchRewardsSettings.DefaultTiers();
            TwitchFeed.Hook();
        }

        private static string NoChatAnswerLabel(bool random) =>
            (random ? "TwitchColonists_Twitch_NoChatAnswerRandom" : "TwitchColonists_Twitch_NoChatAnswerPopup").Translate();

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

            Section(list, "TwitchColonists_Twitch_SectionGeneral");
            CheckboxRow(list, "TwitchColonists_Twitch_PauseOnChoice".Translate(), ref Settings.pauseOnChoice);
            CheckboxRow(list, "TwitchColonists_Twitch_ChatChoices".Translate(), ref Settings.chatChoices,
                "TwitchColonists_Twitch_ChatChoicesTip".Translate());
            SetDisabled(!Settings.chatChoices);
            NumericRow(list, "TwitchColonists_Twitch_ChatAnswerSeconds".Translate(), ref Settings.chatAnswerSeconds, ref chatAnswerBuffer,
                TwitchRewardsSettings.MinChatAnswerSeconds, TwitchRewardsSettings.MaxChatAnswerSeconds, "TwitchColonists_Twitch_ChatAnswerSecondsTip".Translate());
            Rect noAnswer = FormRow(list, "TwitchColonists_Twitch_NoChatAnswer".Translate(), "TwitchColonists_Twitch_NoChatAnswerTip".Translate());
            if (Button(noAnswer, NoChatAnswerLabel(Settings.randomIfNoChatAnswer)))
                Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                {
                    new FloatMenuOption(NoChatAnswerLabel(false), () => Settings.randomIfNoChatAnswer = false),
                    new FloatMenuOption(NoChatAnswerLabel(true), () => Settings.randomIfNoChatAnswer = true),
                }));
            SetDisabled(false);

            Section(list, "TwitchColonists_Twitch_SectionRewards");
            NumericRow(list, "TwitchColonists_Twitch_PointsPerSub".Translate(), ref Settings.pointsPerSub, ref pointsPerSubBuffer, 1, 1000,
                "TwitchColonists_Twitch_PointsPerSubTip".Translate());
            CheckboxRow(list, "TwitchColonists_Twitch_BitsEnabled".Translate(), ref Settings.bitsEnabled,
                "TwitchColonists_Twitch_BitsEnabledTip".Translate());
            SetDisabled(!Settings.bitsEnabled);
            NumericRow(list, "TwitchColonists_Twitch_BitsPerPoint".Translate(), ref Settings.bitsPerPoint, ref bitsBuffer, 1, 1000000);
            SetDisabled(false);

            Section(list, "TwitchColonists_Twitch_SectionColonists");
            // Applies to every spawned colonist: Twitch rewards and the mass spawn dialog.
            Rect xenotypes = FormRow(list, "TwitchColonists_Xenotypes".Translate());
            if (Widgets.ButtonText(xenotypes, Dialog_SpawnColonists.XenotypeLabel(Settings.anyXenotype)))
                Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                {
                    new FloatMenuOption(Dialog_SpawnColonists.XenotypeLabel(false), () => Settings.anyXenotype = false),
                    new FloatMenuOption(Dialog_SpawnColonists.XenotypeLabel(true), () => Settings.anyXenotype = true),
                }));
            CheckboxRow(list, "TwitchColonists_Twitch_FitGear".Translate(), ref Settings.fitGear,
                "TwitchColonists_Twitch_FitGearTip".Translate());
            SetDisabled(!Settings.fitGear); // both only apply to fitted gear (it's also what hands out weapons)
            CheckboxRow(list, "TwitchColonists_Twitch_ArmColonists".Translate(), ref Settings.armColonists,
                "TwitchColonists_Twitch_ArmColonistsTip".Translate());
            Rect gearValue = FormRow(list, "TwitchColonists_Twitch_GearValue".Translate(Settings.gearValueFactor.ToStringPercent()),
                "TwitchColonists_Twitch_GearValueTip".Translate());
            // 25%..300% in 5% steps; 100% = match the colonists' gear.
            float gear = Mathf.Round(Widgets.HorizontalSlider(gearValue, Settings.gearValueFactor, MinGearValue, MaxGearValue, middleAlignment: true) * 20f) / 20f;
            if (!disabled) // the game's slider may still drag while greyed out
                Settings.gearValueFactor = gear;
            SetDisabled(false);

            Section(list, "TwitchColonists_Twitch_SectionTiers");
            GUI.color = Color.gray;
            list.Label("TwitchColonists_Twitch_TiersHeader".Translate());
            GUI.color = Color.white;

            List<RewardTier> tiers = Settings.tiers;
            if (subsBuffers == null || subsBuffers.Count != tiers.Count)
            {
                subsBuffers = tiers.Select(t => t.subs.ToString()).ToList();
                maxBuffers = tiers.Select(t => t.max.ToString()).ToList();
            }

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

                var maxLabel = new Rect(x, row.y, 70f, row.height);
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(maxLabel, "TwitchColonists_Twitch_TierMax".Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                TooltipHandler.TipRegion(maxLabel, "TwitchColonists_Twitch_TierMaxTip".Translate());
                x += 70f;
                string maxBuffer = maxBuffers[i];
                Widgets.TextFieldNumeric(new Rect(x, row.y, 70f, row.height), ref tier.max, ref maxBuffer, 0, 10000);
                maxBuffers[i] = maxBuffer;
                x += 80f;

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

            Section(list, "TwitchColonists_Twitch_SectionLog");
            if (list.ButtonText("TwitchColonists_Twitch_ViewLog".Translate()))
                Find.WindowStack.Add(new Dialog_TwitchEventLog());

            settingsHeight = list.CurHeight;
            list.End();
            Widgets.EndScrollView();
        }

        private const float MinGearValue = 0.25f, MaxGearValue = 3f;

        /// <summary>A heading that starts a group of settings.</summary>
        private static void Section(Listing_Standard list, string key)
        {
            list.Gap(12f);
            Text.Font = GameFont.Medium;
            list.Label(key.Translate());
            Text.Font = GameFont.Small;
            list.GapLine(6f);
        }

        /// <summary>
        /// The settings are a two-column form: labels on the left, every control lined up in a column at
        /// <see cref="LabelWidth"/>. A long label wraps and makes its row taller.
        /// </summary>
        private const float LabelWidth = 380f, ControlWidth = 240f, RowHeight = 30f;

        /// <summary>
        /// While set, rows are drawn greyed out and don't respond (settings that don't apply right now, such as bits per
        /// point with bits off). They stay visible so it's clear they exist. Reset it after the rows.
        /// </summary>
        private static bool disabled;

        private static void SetDisabled(bool value)
        {
            disabled = value;
            GUI.enabled = !value;
            GUI.color = value ? Color.gray : Color.white;
        }

        /// <summary>A button that's greyed out and does nothing while <see cref="disabled"/>.</summary>
        private static bool Button(Rect rect, string label) => Widgets.ButtonText(rect, label, active: !disabled) && !disabled;

        /// <summary>A form row with its label (and tooltip); returns where its control goes.</summary>
        private static Rect FormRow(Listing_Standard list, string label, string tooltip = null)
        {
            float height = Mathf.Max(RowHeight, Text.CalcHeight(label, LabelWidth - 10f));
            Rect row = list.GetRect(height);
            Rect labelRect = new Rect(row.x, row.y, LabelWidth - 10f, height);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(labelRect, label);
            Text.Anchor = TextAnchor.UpperLeft;
            if (tooltip != null)
            {
                Widgets.DrawHighlightIfMouseover(row);
                TooltipHandler.TipRegion(row, tooltip);
            }
            list.Gap(4f);
            return new Rect(row.x + LabelWidth, row.y + (height - RowHeight) / 2f, Mathf.Min(ControlWidth, row.width - LabelWidth), RowHeight);
        }

        private static void CheckboxRow(Listing_Standard list, string label, ref bool value, string tooltip = null)
        {
            Rect control = FormRow(list, label, tooltip);
            Widgets.Checkbox(control.x, control.y + (control.height - 24f) / 2f, ref value, disabled: disabled);
        }

        private static void NumericRow(Listing_Standard list, string label, ref int value, ref string buffer, int min, int max, string tooltip = null)
        {
            Rect control = FormRow(list, label, tooltip);
            Widgets.TextFieldNumeric(new Rect(control.x, control.y, 100f, control.height), ref value, ref buffer, min, max);
        }

        public static string KindLabel(RewardKind kind) => ("TwitchColonists_Twitch_Kind" + kind).Translate();
    }
}
