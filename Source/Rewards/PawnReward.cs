using RimWorld;
using UnityEngine;
using Verse;

namespace TwitchColonists
{
    /// <summary>The <see cref="RewardKind.Pawn"/> reward: colonists dropped in pods, named after the giver.</summary>
    public static class PawnReward
    {
        /// <summary>
        /// Named after the subscriber. A lone colonist whose name isn't taken gets it plain ("Alice");
        /// otherwise they're numbered after the highest existing one (Alice2, Alice3, ...), so someone
        /// subbing again later still gets a unique colonist. Anonymous gifts get no nickname, so the
        /// colonists keep their generated names.
        /// </summary>
        public static void Deliver(SubEvent ev, int count, IntVec3 cell, Map map)
        {
            TwitchRewardsSettings settings = TwitchRewardsMod.Settings;
            bool armed = settings.fitGear && settings.armColonists;
            string nick = "";
            string full = ev.anonymous ? null : NickName(ev.name);
            bool numbered = false;
            if (!ev.anonymous)
            {
                // The lookup uses a fixed base (room for a 4-digit number, like the dialog) so a long name's
                // colonists are always found; the nickname itself keeps as much of the name as fits.
                nick = Truncate(full, Dialog_SpawnColonists.MaxNickLength - 4);
                numbered = count > 1 || MassColonistsDebugActions.HighestExistingNumber(nick, full) > 0;
            }
            MassColonistsDebugActions.Spawn(new SpawnOptions
            {
                count = count,
                nick = nick,
                fullNick = full,
                numbered = numbered,
                favoriteColor = ev.anonymous ? null : MatchColor(ev.color),
                // Picked before these colonists exist, so they don't count toward the colony's gear median.
                gearKind = settings.fitGear ? ProgressionGear.PickGearKind(armed, settings.gearValueFactor) : null,
                gearWeapons = armed,
                dropPods = true,
                anyXenotype = settings.anyXenotype,
            }, cell, map);
        }

        /// <summary>
        /// A viewer's name as a nickname: underscores (allowed on Twitch, not in RimWorld's names, so the rename dialog
        /// would refuse the name) become hyphens. Chat and the event log keep the viewer's real name.
        /// </summary>
        public static string NickName(string name) => name.Replace('_', '-');

        private static string Truncate(string text, int max) => text.Length > max ? text.Substring(0, max) : text;

        /// <summary>
        /// The game color (the ones offered as favorite colors) closest to a Twitch "#RRGGBB" name color,
        /// using the "redmean" weighted RGB distance. Null when the user has no color set.
        /// </summary>
        public static ColorDef MatchColor(string hex)
        {
            if (hex.NullOrEmpty() || !ColorUtility.TryParseHtmlString(hex, out Color target))
                return null;
            ColorDef best = null;
            float bestDistance = float.MaxValue;
            foreach (ColorDef def in DefDatabase<ColorDef>.AllDefsListForReading)
            {
                if (def.colorType != ColorType.Ideo && def.colorType != ColorType.Misc)
                    continue;
                Color c = def.color;
                float meanRed = (c.r + target.r) / 2f;
                float dr = c.r - target.r, dg = c.g - target.g, db = c.b - target.b;
                float distance = (2f + meanRed) * dr * dr + 4f * dg * dg + (3f - meanRed) * db * db;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = def;
                }
            }
            return best;
        }
    }
}
