using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TwitchColonists
{
    /// <summary>
    /// A small panel listing the viewers who are choosing their reward in chat (<see cref="TwitchRewards.AwaitingChat"/>):
    /// each with the time they have left and their options as icon tiles (<see cref="RewardIcons"/>, count before icon), lettered as in chat.
    /// Opens while any are waiting (<see cref="ShowIfNeeded"/>) and closes itself when none are.
    /// Doesn't pause or take input from the game; it can be dragged.
    /// </summary>
    public class Window_AwaitingChat : Window
    {
        private const float Width = 330f, TitleHeight = 26f, HeaderHeight = 22f, ViewerGap = 8f;
        private const int TilesPerRow = 3;
        private const float TileHeight = 34f, TileGap = 4f, IconSize = 24f;
        /// <summary>Tiles are filled like the mood shown on the colonist bar (#3B4E5A), with white text and icons.</summary>
        private static readonly Color TileFill = new Color32(0x3B, 0x4E, 0x5A, 0xFF), TileBorder = new Color(0.85f, 0.95f, 0.95f);

        public Window_AwaitingChat()
        {
            layer = WindowLayer.GameUI;
            preventCameraMotion = false;
            absorbInputAroundWindow = false;
            closeOnClickedOutside = false;
            closeOnCancel = false;
            closeOnAccept = false;
            focusWhenOpened = false;
            doCloseX = false;
            draggable = true;
            drawShadow = false;
        }

        public static void ShowIfNeeded()
        {
            if (TwitchRewards.AwaitingChat.Count > 0 && !Find.WindowStack.IsOpen<Window_AwaitingChat>())
                Find.WindowStack.Add(new Window_AwaitingChat());
        }

        protected override float Margin => 8f;

        public override Vector2 InitialSize => new Vector2(Width, Height(TwitchRewards.AwaitingChat));

        private static int TileRows(PendingChoice choice) => (choice.options.Count + TilesPerRow - 1) / TilesPerRow;

        private static float ViewerHeight(PendingChoice choice) => HeaderHeight + TileRows(choice) * (TileHeight + TileGap) + ViewerGap;

        private static float Height(IReadOnlyList<PendingChoice> waiting) =>
            TitleHeight + waiting.Sum(ViewerHeight) + 16f;

        protected override void SetInitialSizeAndPosition() =>
            windowRect = new Rect(UI.screenWidth - Width - 10f, 120f, InitialSize.x, InitialSize.y);

        public override void DoWindowContents(Rect inRect)
        {
            var waiting = TwitchRewards.AwaitingChat;
            if (waiting.Count == 0)
            {
                Close(doCloseSound: false);
                return;
            }
            windowRect.height = Height(waiting); // grows and shrinks with the list

            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, TitleHeight), "TwitchColonists_Twitch_AwaitingChatTitle".Translate());
            float y = inRect.y + TitleHeight;
            float now = Time.realtimeSinceStartup;
            foreach (PendingChoice choice in waiting)
            {
                int left = Mathf.Max(0, Mathf.CeilToInt(TwitchRewards.ChatAnswerSeconds - (now - choice.askedAt)));
                var header = new Rect(inRect.x, y, inRect.width, HeaderHeight);
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(header.x, header.y, header.width - 45f, header.height), $"{choice.ev.name} ({TwitchRewards.Worth(choice.ev)})");
                Text.Anchor = TextAnchor.MiddleRight;
                Widgets.Label(header, $"{left / 60}:{left % 60:00}");
                Text.Anchor = TextAnchor.UpperLeft;
                TooltipHandler.TipRegion(header, "TwitchColonists_Twitch_AwaitingChatTip".Translate(choice.ev.name,
                    ChatChoices.Lettered(choice.options.Select(TwitchRewards.Label))));
                y += HeaderHeight;
                DrawOptions(choice, inRect.x, y, inRect.width);
                y += TileRows(choice) * (TileHeight + TileGap) + ViewerGap;
            }
            Text.Font = GameFont.Small;
        }

        /// <summary>The options as tiles, a few to a row, each with the letter the viewer replies with; the full text is in the tooltip.</summary>
        private static void DrawOptions(PendingChoice choice, float x, float y, float width)
        {
            float tileWidth = (width - (TilesPerRow - 1) * TileGap) / TilesPerRow;
            for (int i = 0; i < choice.options.Count; i++)
            {
                int column = i % TilesPerRow, row = i / TilesPerRow;
                var tile = new Rect(x + column * (tileWidth + TileGap), y + row * (TileHeight + TileGap), tileWidth, TileHeight);
                Widgets.DrawBoxSolid(tile, TileFill);
                GUI.color = TileBorder;
                Widgets.DrawBox(tile);
                GUI.color = Color.white;
                RewardIcons.DrawOption(new Rect(tile.x + 10f, tile.y, tile.width - 10f, tile.height), choice.options[i], IconSize);
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(tile.x + 3f, tile.y + 1f, 14f, 16f), ChatChoices.Letter(i));
                TooltipHandler.TipRegion(tile, ChatChoices.Letter(i) + ": " + TwitchRewards.Label(choice.options[i]));
            }
        }
    }
}
