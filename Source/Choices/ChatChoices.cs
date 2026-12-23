using System;
using System.Collections.Generic;
using System.Linq;
using TwitchConnector;
using Verse;

namespace TwitchColonists
{
    /// <summary>
    /// Letting the viewer choose their own reward in chat, when Twitch Connector has a bot account: the bot names the
    /// options by letter (<see cref="Prompt"/>), and the viewer replies to the bot, or mentions it, with one letter
    /// (<see cref="TryReadAnswer"/>). <see cref="TwitchRewards.AnswerFromChat"/> applies the answer.
    /// </summary>
    public static class ChatChoices
    {
        /// <summary>The letter of option <paramref name="index"/>: A, B, C, ...</summary>
        public static string Letter(int index) => ((char)('A' + index)).ToString();

        /// <summary>"A: 2x supply crate, B: 10x colonist"</summary>
        public static string Lettered(IEnumerable<string> labels) =>
            string.Join(", ", labels.Select((label, i) => Letter(i) + ": " + label));

        /// <summary>The message asking the viewer to choose.</summary>
        public static string Prompt(SubEvent ev, List<Dictionary<RewardKind, int>> options) =>
            "TwitchColonists_Twitch_ChatPrompt".Translate(ev.login, TwitchRewards.Worth(ev),
                Lettered(options.Select(TwitchRewards.Label)), TwitchChat.BotLogin ?? "");

        /// <summary>
        /// True when <paramref name="message"/> answers a choice offered to <paramref name="viewer"/>: it's from them,
        /// it's a reply to the bot (<paramref name="botLogin"/>) or mentions it, and apart from mentions it's a single
        /// letter of one of the <paramref name="optionCount"/> options, in either case.
        /// </summary>
        public static bool TryReadAnswer(ChatMessage message, string viewer, string botLogin, int optionCount, out int index)
        {
            index = -1;
            if (message?.text == null || string.IsNullOrEmpty(viewer) || string.IsNullOrEmpty(botLogin)
                || !string.Equals(message.login, viewer, StringComparison.OrdinalIgnoreCase))
                return false;
            string[] words = message.text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            bool mentionsBot = words.Any(w => string.Equals(w.TrimStart('@').TrimEnd(',', ':'), botLogin, StringComparison.OrdinalIgnoreCase)
                && w.StartsWith("@"));
            bool repliesToBot = message.tags != null && message.tags.TryGetValue("reply-parent-user-login", out string parent)
                && string.Equals(parent, botLogin, StringComparison.OrdinalIgnoreCase);
            if (!mentionsBot && !repliesToBot)
                return false;
            string[] rest = words.Where(w => !w.StartsWith("@")).ToArray(); // a reply starts with "@bot" too
            if (rest.Length != 1 || rest[0].Length != 1)
                return false;
            int i = char.ToUpperInvariant(rest[0][0]) - 'A';
            if (i < 0 || i >= optionCount)
                return false;
            index = i;
            return true;
        }
    }
}
