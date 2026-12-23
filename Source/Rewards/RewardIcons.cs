using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace TwitchColonists
{
    /// <summary>
    /// An icon per <see cref="RewardKind"/>, from the game's own textures: for the manual allocation rows of
    /// <see cref="Dialog_ChooseReward"/> and the option tiles of <see cref="Window_AwaitingChat"/>. Null if a texture
    /// is missing; callers fall back to text.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class RewardIcons
    {
        private static readonly Dictionary<RewardKind, Texture2D> icons = new Dictionary<RewardKind, Texture2D>
        {
            { RewardKind.Pawn, ContentFinder<Texture2D>.Get("UI/Commands/ForColonists", reportFailure: false) },
            { RewardKind.SupplyCrate, DefDatabase<ThingDef>.GetNamedSilentFail("TransportPod")?.uiIcon }, // dropped in by pod
            { RewardKind.Raid, ContentFinder<Texture2D>.Get("UI/Commands/AttackSettlement", reportFailure: false) },
        };

        public static Texture2D For(RewardKind kind) =>
            icons.TryGetValue(kind, out Texture2D icon) ? icon : null;

        /// <summary>
        /// Draws an option as icons, each after its count ("2 pod 5 colonist"), centered in <paramref name="rect"/>,
        /// for the coloured tiles of <see cref="Window_AwaitingChat"/>. A kind without an icon is drawn as its text label.
        /// </summary>
        public static void DrawOption(Rect rect, Dictionary<RewardKind, int> option, float iconSize)
        {
            Text.Font = GameFont.Small;
            float width = 0f;
            foreach (KeyValuePair<RewardKind, int> part in option)
                width += PartWidth(part, iconSize);
            float x = rect.x + (rect.width - width) / 2f;
            float y = rect.y + (rect.height - iconSize) / 2f;
            foreach (KeyValuePair<RewardKind, int> part in option)
            {
                Texture2D icon = For(part.Key);
                var partRect = new Rect(x, y, PartWidth(part, iconSize), iconSize);
                if (icon != null)
                {
                    float countWidth = Text.CalcSize(part.Value.ToString()).x;
                    Text.Anchor = TextAnchor.MiddleLeft;
                    Widgets.Label(new Rect(partRect.x, partRect.y, countWidth + 2f, iconSize), part.Value.ToString());
                    GUI.DrawTexture(new Rect(partRect.x + countWidth + 2f, partRect.y, iconSize, iconSize), icon);
                }
                else
                {
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Widgets.Label(partRect, Label(part));
                }
                Text.Anchor = TextAnchor.UpperLeft;
                x += partRect.width;
            }
        }

        private static float PartWidth(KeyValuePair<RewardKind, int> part, float iconSize) =>
            For(part.Key) == null ? Text.CalcSize(Label(part)).x + 8f : Text.CalcSize(part.Value.ToString()).x + 2f + iconSize + 8f;

        private static string Label(KeyValuePair<RewardKind, int> part) =>
            ("TwitchColonists_Twitch_Option" + part.Key).Translate(part.Value);
    }
}
