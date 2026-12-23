using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TwitchColonists
{
    /// <summary>Shows the event log, newest first: Re-trigger on each received event, Re-prompt on each reward choice.</summary>
    public class Dialog_TwitchEventLog : Window
    {
        private const int MaxEntries = 500;
        private const float TimeWidth = 140f;
        private const float ButtonWidth = 100f;

        private List<TwitchEventLog.Entry> entries;
        private List<float> heights;
        private float heightsWidth = -1f;
        private Vector2 scroll;

        public Dialog_TwitchEventLog()
        {
            doCloseX = true;
            doCloseButton = true;
            closeOnClickedOutside = true;
            draggable = true;
            Reload();
        }

        public override Vector2 InitialSize => new Vector2(860f, 620f);

        private void Reload()
        {
            entries = TwitchEventLog.ReadNewest(MaxEntries);
            heightsWidth = -1f;
        }

        public override void DoWindowContents(Rect inRect)
        {
            float y = inRect.y;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, y, inRect.width - 110f, 35f), "TwitchColonists_Twitch_LogTitle".Translate());
            Text.Font = GameFont.Small;
            if (Widgets.ButtonText(new Rect(inRect.xMax - 100f, y, 100f, 30f), "TwitchColonists_Twitch_LogRefresh".Translate()))
                Reload();
            y += 38f;

            GUI.color = Color.gray;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f), TwitchEventLog.DisplayPath);
            GUI.color = Color.white;
            y += 28f;

            // Leave room for the window's own close button.
            Rect outRect = new Rect(inRect.x, y, inRect.width, inRect.yMax - y - CloseButSize.y - 10f);
            if (entries.Count == 0)
            {
                Widgets.Label(outRect, "TwitchColonists_Twitch_LogEmpty".Translate());
                return;
            }

            float textWidth = outRect.width - 16f - TimeWidth - ButtonWidth - 10f;
            if (heightsWidth != textWidth)
            {
                heightsWidth = textWidth;
                heights = entries.Select(e => Mathf.Max(30f, Text.CalcHeight(e.text, textWidth) + 6f)).ToList();
            }
            Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, heights.Sum());

            bool canTrigger = Current.ProgramState == ProgramState.Playing && Find.AnyPlayerHomeMap != null;
            Widgets.BeginScrollView(outRect, ref scroll, viewRect);
            float rowY = 0f;
            for (int i = 0; i < entries.Count; i++)
            {
                TwitchEventLog.Entry entry = entries[i];
                Rect row = new Rect(0f, rowY, viewRect.width, heights[i]);
                rowY += heights[i];
                if (row.yMax < scroll.y || row.y > scroll.y + outRect.height)
                    continue; // off screen
                if (i % 2 == 1)
                    Widgets.DrawLightHighlight(row);

                GUI.color = Color.gray;
                Widgets.Label(new Rect(row.x + 4f, row.y + 3f, TimeWidth, row.height), entry.time);
                GUI.color = Color.white;
                Widgets.Label(new Rect(row.x + TimeWidth, row.y + 3f, textWidth, row.height), entry.text);

                if (entry.ev is SubEvent ev)
                {
                    // Received lines re-run the whole event; choice lines just show the choice popup again.
                    bool choice = entry.choice;
                    Rect button = new Rect(row.xMax - ButtonWidth, row.y + 2f, ButtonWidth, 26f);
                    string buttonLabel = (choice ? "TwitchColonists_Twitch_LogReprompt" : "TwitchColonists_Twitch_LogRetrigger").Translate();
                    if (Widgets.ButtonText(button, buttonLabel, active: canTrigger) && canTrigger)
                        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                            (choice ? "TwitchColonists_Twitch_LogRepromptConfirm" : "TwitchColonists_Twitch_LogRetriggerConfirm")
                                .Translate(ev.name, TwitchRewards.Worth(ev)),
                            () =>
                            {
                                if (choice)
                                    TwitchRewards.Reprompt(ev);
                                else
                                    TwitchRewards.Handle(ev, retriggered: true);
                                Reload();
                            }));
                    if (!canTrigger)
                        TooltipHandler.TipRegion(button, "TwitchColonists_Twitch_LogRetriggerNeedsGame".Translate());
                }
            }
            Widgets.EndScrollView();
        }
    }
}
