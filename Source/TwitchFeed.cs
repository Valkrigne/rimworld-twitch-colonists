using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using TwitchConnector;
namespace TwitchColonists
{
    /// <summary>One reward-worthy event: who to credit, how many subs (or bits) arrived together and what they're worth.</summary>
    public struct SubEvent
    {
        public string name;
        public string login; // the viewer's Twitch login, for asking them in chat; empty if unknown (e.g. from the event log)
        public int count;  // subs
        public int bits;   // bits cheered (a cheer event has no subs)
        public int points; // reward value: subs x tier multiplier x GiftGrouper.pointsPerSub, or bits / GiftGrouper.bitsPerPoint
        public bool anonymous;
        public string color; // chat name color as "#RRGGBB", or empty if the user never set one
    }
    public enum SubNoticeKind
    {
        Sub,      // the viewer subscribed themselves (sub, resub, Prime, continuing a gifted sub)
        Gift,     // one gifted sub ("subgift")
        BulkGift, // announcement of N gifted subs ("submysterygift")
        Cheer,    // a chat message with bits (PRIVMSG with a "bits" tag); banked per cheerer by GiftGrouper
    }
    /// <summary>A parsed Twitch sub notice, before gift grouping.</summary>
    public struct SubNotice
    {
        public SubNoticeKind kind;
        public string login;
        public string name;
        public int count; // BulkGift only
        public int tierMultiplier; // from the sub tier: 1, 2 or 5 (times the "points per sub" setting)
        public int bits;         // Cheer only
        public bool anonymous;
        public string color;
        public DateTime receivedUtc;
    }
    /// <summary>
    /// Sub notices and cheers from Twitch chat, which the Twitch Connector mod connects to (its settings hold the
    /// channel and the connection). Its events arrive on the main thread during a game, and wait here until
    /// <see cref="TwitchRewards.ProcessNotices"/> handles them (once there's a colony to deliver to).
    /// </summary>
    public static class TwitchFeed
    {
        public static readonly ConcurrentQueue<SubNotice> Notices = new ConcurrentQueue<SubNotice>();

        /// <summary>Starts listening. Once, from the mod's constructor.</summary>
        internal static void Hook()
        {
            TwitchChat.UserNoticeReceived += message => Add(message, userNotice: true);
            TwitchChat.MessageReceived += message =>
            {
                Add(message, userNotice: false);
                TwitchRewards.AnswerFromChat(message); // a viewer choosing their reward
            };
        }

        private static void Add(ChatMessage message, bool userNotice)
        {
            if (SubNoticeParser.TryParse(message, userNotice, DateTime.UtcNow, out SubNotice notice))
                Notices.Enqueue(notice);
        }
    }
    /// <summary>Turns Twitch USERNOTICEs (subs) and chat messages with bits (cheers) into <see cref="SubNotice"/>s. Stateless; grouping is <see cref="GiftGrouper"/>'s job.</summary>
    public static class SubNoticeParser
    {
        /// <summary>The login Twitch uses as the gifter on every anonymous gift.</summary>
        private const string AnonymousGifterLogin = "ananonymousgifter";
        /// <summary>The login Twitch uses for anonymous cheers.</summary>
        private const string AnonymousCheererLogin = "ananonymouscheerer";

        /// <summary>Fixed multiplier by sub plan: Tier 2 counts double, Tier 3 five times; Tier 1, Prime and unknown once.</summary>
        public static int TierMultiplier(string subPlan)
        {
            switch (subPlan)
            {
                case "2000": return 2;
                case "3000": return 5;
                default: return 1;
            }
        }
        /// <summary>
        /// A sub notice from a Twitch USERNOTICE (<paramref name="userNotice"/>), or a cheer from a chat message
        /// with a "bits" tag. False for anything else (most chat messages).
        /// </summary>
        public static bool TryParse(ChatMessage message, bool userNotice, DateTime receivedUtc, out SubNotice notice)
        {
            notice = default;
            if (message?.tags == null)
                return false;
            IReadOnlyDictionary<string, string> tags = message.tags;
            bool cheer = !userNotice;
            int bits = 0;
            // Most chat lines are ordinary messages: drop them before doing anything else.
            if (cheer && (!int.TryParse(Tag(tags, "bits"), out bits) || bits <= 0))
                return false;
            string login = message.login ?? "";
            string name = message.displayName ?? "";
            if (name.Length == 0)
                name = login;
            if (name.Length == 0)
                return false;
            notice = new SubNotice
            {
                login = login, name = name, receivedUtc = receivedUtc,
                anonymous = login == AnonymousGifterLogin,
                color = message.color ?? "",
                // Absent on giftpaidupgrade/anongiftpaidupgrade (continuing a gift), which count as 1.
                tierMultiplier = TierMultiplier(Tag(tags, "msg-param-sub-plan")),
            };
            if (cheer)
            {
                notice.kind = SubNoticeKind.Cheer;
                notice.bits = bits;
                notice.anonymous = login == AnonymousCheererLogin;
                return true;
            }
            switch (Tag(tags, "msg-id"))
            {
                case "sub":
                case "resub":
                case "primepaidupgrade":
                case "giftpaidupgrade":
                case "anongiftpaidupgrade":
                    notice.kind = SubNoticeKind.Sub;
                    return true;
                case "submysterygift":
                    notice.kind = SubNoticeKind.BulkGift;
                    return int.TryParse(Tag(tags, "msg-param-mass-gift-count"), out notice.count) && notice.count > 0;
                case "subgift":
                    notice.kind = SubNoticeKind.Gift;
                    return true;
                default:
                    return false;
            }
        }

        private static string Tag(IReadOnlyDictionary<string, string> tags, string key) =>
            tags.TryGetValue(key, out string value) ? value : "";
    }
}
