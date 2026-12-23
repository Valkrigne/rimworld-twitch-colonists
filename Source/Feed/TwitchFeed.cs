using System;
using System.Collections.Concurrent;
using TwitchConnector;
namespace TwitchColonists
{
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
}
