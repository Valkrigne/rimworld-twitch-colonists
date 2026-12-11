using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TwitchColonists
{
    public class Dialog_ChooseReward : Window
    {
        private const float DismissHoldSeconds = 3f;

        private readonly PendingChoice pending;
        private readonly SubEvent ev;
        private readonly List<Dictionary<RewardKind, int>> options;
        private float dismissHoldStart = -1f; // realtime, so the hold works while paused

        // Manual allocation, used in place of the preset buttons when there are too many or any would be excessive.
        private const float RowHeight = 34f;
        private readonly bool manual;
        private readonly List<RewardTier> manualTiers; // the tiers that fit, cheapest first
        private readonly int[] counts;
        private readonly string[] buffers;

        public Dialog_ChooseReward(PendingChoice pending)
        {
            this.pending = pending;
            ev = pending.ev;
            options = pending.options;
            forcePause = TwitchRewardsMod.Settings.pauseOnChoice;
            absorbInputAroundWindow = forcePause;
            draggable = true;
            // A reward shouldn't be lost to a stray click or Escape: dismissing needs a 3-second hold.
            doCloseX = false;
            closeOnClickedOutside = false;
            closeOnCancel = false;
            closeOnAccept = false;

            manual = pending.manual;
            if (manual)
            {
                manualTiers = TwitchRewardsMod.Settings.tiers.Where(t => t.subs > 0 && t.subs <= ev.points)
                    .OrderBy(t => t.subs).ToList();
                counts = new int[manualTiers.Count];
                buffers = new string[manualTiers.Count];
            }
        }

        internal PendingChoice Pending => pending;
        internal SubEvent Event => ev;
        internal IReadOnlyList<Dictionary<RewardKind, int>> Choices => options;
        /// <summary>True when the presets would be too large, so the player sets the amounts.</summary>
        internal bool Manual => manual;

        /// <summary>Closes the popup and delivers <paramref name="option"/>.</summary>
        internal void Choose(Dictionary<RewardKind, int> option)
        {
            Close();
            TwitchRewards.Deliver(ev, option);
        }

        // The preset options as text buttons, one per row, with the viewer's letter when they were asked in chat.
        private const float OptionHeight = 35f, OptionGap = 6f;

        public override Vector2 InitialSize => manual
            ? new Vector2(640f, 260f + manualTiers.Count * RowHeight)
            : new Vector2(500f, 180f + options.Count * (OptionHeight + OptionGap));

        public override void DoWindowContents(Rect inRect)
        {
            float y = inRect.y;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 35f), "TwitchColonists_Twitch_ChoiceTitle".Translate(ev.name, TwitchRewards.Worth(ev)));
            y += 38f;
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f),
                (manual ? "TwitchColonists_Twitch_ChoiceManualHint" : "TwitchColonists_Twitch_ChoiceHint").Translate());
            y += 24f;
            int waiting = TwitchRewards.PendingChoiceCount;
            if (waiting > 0)
            {
                GUI.color = Color.gray;
                Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f), "TwitchColonists_Twitch_ChoicesWaiting".Translate(waiting));
                GUI.color = Color.white;
            }
            y += 30f;

            if (manual)
            {
                if (DoManualAllocation(inRect, ref y))
                    return;
            }
            else
            {
                for (int i = 0; i < options.Count; i++)
                {
                    Dictionary<RewardKind, int> option = options[i];
                    string label = TwitchRewards.Label(option);
                    if (pending.askedInChat)
                        label = ChatChoices.Letter(i) + ": " + label; // the letter the viewer was asked to reply with
                    if (Widgets.ButtonText(new Rect(inRect.x, y, inRect.width, OptionHeight), label))
                    {
                        Choose(option);
                        return;
                    }
                    y += OptionHeight + OptionGap;
                }
            }

            y += 5f;
            DoDismissButton(new Rect(inRect.x, y, inRect.width, 35f));
        }

        /// <summary>
        /// A row per fitting tier to set how many of it to give, within the event's points.
        /// True once delivered (the window is closed).
        /// </summary>
        private bool DoManualAllocation(Rect inRect, ref float y)
        {
            int left = ev.points - manualTiers.Select((t, i) => t.subs * counts[i]).Sum();
            for (int i = 0; i < manualTiers.Count; i++)
            {
                RewardTier tier = manualTiers[i];
                int most = counts[i] + left / tier.subs; // this row can take what's left, on top of what it has
                Rect row = new Rect(inRect.x, y, inRect.width, RowHeight - 4f);
                Rect controls = new Rect(row.xMax - 240f, row.y, 240f, row.height);

                float labelX = row.x;
                if (RewardIcons.For(tier.kind) is Texture2D icon)
                {
                    GUI.DrawTexture(new Rect(row.x, row.y, row.height, row.height), icon);
                    labelX += row.height + 6f;
                }
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(labelX, row.y, controls.x - labelX - 10f, row.height),
                    "TwitchColonists_Twitch_ManualRow".Translate(TwitchRewardsMod.KindLabel(tier.kind), tier.subs));
                Text.Anchor = TextAnchor.UpperLeft;

                int count = counts[i];
                if (Widgets.ButtonText(new Rect(controls.x, row.y, 45f, row.height), "TwitchColonists_Twitch_ManualMin".Translate()))
                    count = 0;
                if (Widgets.ButtonText(new Rect(controls.x + 50f, row.y, 30f, row.height), "-") && count > 0)
                    count--;
                Widgets.TextFieldNumeric(new Rect(controls.x + 85f, row.y, 70f, row.height), ref count, ref buffers[i], 0, most);
                if (Widgets.ButtonText(new Rect(controls.x + 160f, row.y, 30f, row.height), "+") && count < most)
                    count++;
                if (Widgets.ButtonText(new Rect(controls.x + 195f, row.y, 45f, row.height), "TwitchColonists_Twitch_ManualMax".Translate()))
                    count = most; // everything the points left over can buy, on top of this row's count
                if (count != counts[i])
                {
                    left -= (count - counts[i]) * tier.subs;
                    counts[i] = count;
                    buffers[i] = count.ToString();
                }
                y += RowHeight;
            }

            y += 4f;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f), "TwitchColonists_Twitch_ManualPointsLeft".Translate(left, ev.points));
            y += 28f;

            var option = new Dictionary<RewardKind, int>();
            for (int i = 0; i < manualTiers.Count; i++)
                if (counts[i] > 0)
                {
                    option.TryGetValue(manualTiers[i].kind, out int had);
                    option[manualTiers[i].kind] = had + counts[i];
                }
            string label = option.Count > 0
                ? "TwitchColonists_Twitch_ManualDeliver".Translate(TwitchRewards.Label(option)).ToString()
                : "TwitchColonists_Twitch_ManualNothing".Translate().ToString();
            bool clicked = Widgets.ButtonText(new Rect(inRect.x, y, inRect.width, 35f), label, active: option.Count > 0);
            y += 40f;
            if (clicked && option.Count > 0)
            {
                Choose(option);
                return true;
            }
            return false;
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
