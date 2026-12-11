using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using TwitchConnector;
using UnityEngine;
using Verse;

namespace TwitchColonists
{
    /// <summary>Dev-mode actions that feed fake Twitch notices through the real pipeline.</summary>
    public static class TwitchRewardsDebugActions
    {
        /// <summary>Feeds fake notices through the same grouping as real chat, including out-of-order gifts.</summary>
        [DebugAction("Pawns", "Simulate Twitch subs...", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void SimulateSubs()
        {
            var menu = new List<FloatMenuOption>
            {
                new FloatMenuOption("Gift subs from a named viewer...", () => Find.WindowStack.Add(new Dialog_SimulateNamedGift())),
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
            foreach (int subs in new[] { 100, 500, 1000 })
                menu.Add(new FloatMenuOption(subs + " gift subs", () => SimulateBulk(subs, announcementFirst: true)));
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
            string color = anonymous ? "" : "#9146FF";
            var message = new ChatMessage
            {
                login = anonymous ? "ananonymouscheerer" : "testgifter",
                displayName = anonymous ? "AnAnonymousCheerer" : "TestGifter",
                text = "Cheer" + bits + " test",
                color = color,
                tags = new Dictionary<string, string> { { "bits", bits.ToString() }, { "color", color } },
            };
            if (SubNoticeParser.TryParse(message, userNotice: false, System.DateTime.UtcNow, out SubNotice notice))
                TwitchFeed.Notices.Enqueue(notice);
            else
                Messages.Message("Simulated cheer of " + bits + " bits was not recognized.", MessageTypeDefOf.NeutralEvent, historical: false);
        }

        internal static void SimulateBulk(int subs, bool announcementFirst, string plan = "1000", string name = "TestGifter")
        {
            if (announcementFirst)
                Simulate(SubNoticeKind.BulkGift, subs, plan: plan, name: name);
            for (int i = 0; i < subs; i++)
                Simulate(SubNoticeKind.Gift, 0, plan: plan, name: name);
            if (!announcementFirst)
                Simulate(SubNoticeKind.BulkGift, subs, plan: plan, name: name);
        }

        /// <summary>The login is the name in lower case, as Twitch has it, so that viewer can answer a chat choice.</summary>
        private static void Simulate(SubNoticeKind kind, int count, bool anonymous = false, string plan = "1000", string name = "TestGifter") =>
            TwitchFeed.Notices.Enqueue(new SubNotice
            {
                kind = kind, count = count, anonymous = anonymous, receivedUtc = System.DateTime.UtcNow,
                tierMultiplier = SubNoticeParser.TierMultiplier(plan),
                login = anonymous ? "ananonymousgifter" : name.ToLowerInvariant(),
                color = anonymous ? "" : "#9146FF",
                name = anonymous ? "AnAnonymousGifter" : name,
            });
    }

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
