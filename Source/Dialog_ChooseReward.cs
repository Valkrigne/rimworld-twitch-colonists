using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TwitchColonists
{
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
