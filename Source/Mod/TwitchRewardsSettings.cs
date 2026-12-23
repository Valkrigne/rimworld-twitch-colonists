using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace TwitchColonists
{
    public class TwitchRewardsSettings : ModSettings
    {
        public bool pauseOnChoice = true;
        /// <summary>When a viewer asked in chat doesn't answer in time: pick one of the options at random, rather than show the popup.</summary>
        public bool randomIfNoChatAnswer;
        /// <summary>With a bot account in Twitch Connector, the viewer is asked to choose their reward in chat first.</summary>
        public bool chatChoices = true;
        /// <summary>How long a viewer asked in chat has to choose, in seconds. The in-game tests set it to 0.</summary>
        public int chatAnswerSeconds = DefaultChatAnswerSeconds;
        public const int DefaultChatAnswerSeconds = 120, MinChatAnswerSeconds = 10, MaxChatAnswerSeconds = 600;
        public bool anyXenotype;
        public bool fitGear = true;
        public bool armColonists = true;
        public float gearValueFactor = 1f;
        public int pointsPerSub = 1;
        public bool bitsEnabled = true;
        public int bitsPerPoint = 500;
        public List<RewardTier> tiers = DefaultTiers();

        public static List<RewardTier> DefaultTiers() => new List<RewardTier>
        {
            new RewardTier(1, RewardKind.Pawn),
            new RewardTier(5, RewardKind.SupplyCrate),
        };

        public override void ExposeData()
        {
            Scribe_Values.Look(ref pauseOnChoice, "pauseOnChoice", true);
            Scribe_Values.Look(ref randomIfNoChatAnswer, "randomIfNoChatAnswer");
            Scribe_Values.Look(ref chatChoices, "chatChoices", true);
            Scribe_Values.Look(ref chatAnswerSeconds, "chatAnswerSeconds", DefaultChatAnswerSeconds);
            if (Scribe.mode == LoadSaveMode.LoadingVars) // not while saving: the in-game tests set 0 for a moment
                chatAnswerSeconds = Mathf.Clamp(chatAnswerSeconds, MinChatAnswerSeconds, MaxChatAnswerSeconds);
            Scribe_Values.Look(ref anyXenotype, "anyXenotype");
            Scribe_Values.Look(ref fitGear, "fitGear", true);
            Scribe_Values.Look(ref armColonists, "armColonists", true);
            Scribe_Values.Look(ref gearValueFactor, "gearValueFactor", 1f);
            Scribe_Values.Look(ref pointsPerSub, "pointsPerSub", 1);
            Scribe_Values.Look(ref bitsEnabled, "bitsEnabled", true);
            Scribe_Values.Look(ref bitsPerPoint, "bitsPerPoint", 500);
            Scribe_Collections.Look(ref tiers, "tiers", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.LoadingVars && tiers != null)
            {
                // Settings saved when the limits were per reward kind: each tier takes its kind's old limit.
                Dictionary<RewardKind, int> maxPerKind = null;
                Scribe_Collections.Look(ref maxPerKind, "maxPerKind", LookMode.Value, LookMode.Value);
                foreach (RewardTier tier in tiers)
                    if (tier.max == RewardTier.Unset)
                        tier.max = maxPerKind != null
                            ? (maxPerKind.TryGetValue(tier.kind, out int max) ? max : 0)
                            : RewardTier.DefaultMax(tier.kind);
            }
        }
    }
}
