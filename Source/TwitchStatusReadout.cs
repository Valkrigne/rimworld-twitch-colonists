using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace MassColonistsWithRename
{
    /// <summary>
    /// Twitch chat status as an extra line directly under the date/season readout (bottom right).
    /// GlobalControls builds that corner bottom-up through GlobalControlsUtility helpers that each draw
    /// above curBaseY and then move it up (DoTimespeedControls, DoRealtimeClock, DoDate, ...). Running
    /// before DoDate, this draws one line at curBaseY and moves it up, so the date block and everything
    /// above it sit one line higher. Shown only while the Twitch connection is enabled in the mod settings.
    /// </summary>
    [HarmonyPatch(typeof(GlobalControlsUtility), "DoDate")]
    public static class TwitchStatusReadout
    {
        public const float LineHeight = 22f;

        // Positional (__0, __2) so this doesn't depend on the game's parameter names:
        // DoDate(float leftX, float width, ref float curBaseY).
        public static void Prefix(float __0, float __1, ref float __2)
        {
            if (TwitchRewardsMod.Settings == null || !TwitchRewardsMod.Settings.enabled)
                return;
            Draw(new Rect(__0, __2 - LineHeight, __1, LineHeight));
            __2 -= LineHeight;
        }

        private static void Draw(Rect line)
        {
            string channel = TwitchChatClient.Channel;
            bool connected = TwitchChatClient.Connected;

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleRight; // matches the right-aligned date text
            GUI.color = connected ? new Color(0.45f, 0.9f, 0.45f) : new Color(1f, 0.4f, 0.4f);
            Widgets.Label(new Rect(line.x, line.y, line.width - 7f, line.height), channel.NullOrEmpty()
                ? "MassColonists_Twitch_ReadoutNoChannel".Translate()
                : connected
                    ? "MassColonists_Twitch_ReadoutConnected".Translate(channel)
                    : "MassColonists_Twitch_ReadoutDisconnected".Translate(channel));
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            TooltipHandler.TipRegion(line, () => TwitchChatClient.Status, 0x7C6A9B1);
        }
    }
}