using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TwitchColonists
{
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
