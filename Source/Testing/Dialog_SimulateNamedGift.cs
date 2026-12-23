using System.Linq;
using UnityEngine;
using Verse;

namespace TwitchColonists
{
    /// <summary>Dev mode: a gift of 1, 5, 10 or 50 Tier 1 subs from the Twitch name typed in, through the real grouping.</summary>
    public class Dialog_SimulateNamedGift : Window
    {
        private static readonly int[] Counts = { 1, 5, 10, 50 };
        private const string FieldName = "TwitchColonistsSimulateName";
        private static string name = "TestGifter"; // kept between uses
        private bool focused;

        public Dialog_SimulateNamedGift()
        {
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
        }

        public override Vector2 InitialSize => new Vector2(360f, 170f);

        /// <summary>Twitch names: 1 to 25 letters, digits or underscores.</summary>
        private static bool Valid(string text) =>
            text.Length > 0 && text.Length <= 25 && text.All(c => c < 128 && (char.IsLetterOrDigit(c) || c == '_'));

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 24f), "Twitch name of the gifter:");
            GUI.SetNextControlName(FieldName);
            name = Widgets.TextField(new Rect(inRect.x, inRect.y + 26f, inRect.width, 30f), name).Trim();
            if (!focused)
            {
                GUI.FocusControl(FieldName);
                focused = true;
            }
            bool valid = Valid(name);
            if (!valid)
            {
                GUI.color = ColorLibrary.RedReadable;
                Widgets.Label(new Rect(inRect.x, inRect.y + 58f, inRect.width, 24f), "Letters, digits and _ only, at most 25.");
                GUI.color = Color.white;
            }
            float width = (inRect.width - 10f * (Counts.Length - 1)) / Counts.Length;
            for (int i = 0; i < Counts.Length; i++)
            {
                int subs = Counts[i];
                var button = new Rect(inRect.x + i * (width + 10f), inRect.yMax - 35f, width, 35f);
                if (Widgets.ButtonText(button, subs == 1 ? "1 sub" : subs + " subs", active: valid) && valid)
                {
                    TwitchRewardsDebugActions.SimulateBulk(subs, announcementFirst: true, name: name);
                    Close();
                }
            }
        }
    }
}
