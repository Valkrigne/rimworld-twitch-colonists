using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Threading;
namespace TwitchColonists
{
    /// <summary>One reward-worthy event: who to credit, how many subs (or bits) arrived together and what they're worth.</summary>
    public struct SubEvent
    {
        public string name;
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
    /// Read-only, anonymous connection to Twitch chat (IRC over TLS). Anonymous "justinfan" logins can
    /// read USERNOTICE sub events without OAuth. Runs on a background thread and only touches
    /// <see cref="Notices"/> and <see cref="Status"/>; the game groups and handles them on the main thread.
    /// </summary>
    public static class TwitchChatClient
    {
        private const string Host = "irc.chat.twitch.tv";
        private const int Port = 6697;
        public static readonly ConcurrentQueue<SubNotice> Notices = new ConcurrentQueue<SubNotice>();
        public static volatile string Status = "Not connected";
        /// <summary>For the in-game status line: joined right now, and the channel of the running session (null when stopped).</summary>
        public static volatile bool Connected;
        public static volatile bool Connecting; // an attempt is in progress (not yet joined)
        public static volatile string Channel;
        /// <summary>
        /// Counts unexpected drops of an established connection (not failed connect attempts, a Stop(),
        /// or Twitch's own RECONNECT request), so the game can warn once per drop. <see cref="Connects"/>
        /// counts successful joins, so it can tell when the connection is back.
        /// </summary>
        public static volatile int Drops;
        public static volatile int Connects;
        private static Session current;
        /// <summary>Each connection attempt owns its stop flag, so a restart can't revive an old thread.</summary>
        private class Session
        {
            public volatile bool stopped;
            public volatile TcpClient tcp;
            public string channel;
        }
        public static string NormalizeChannel(string channel) =>
            (channel ?? "").Trim().TrimStart('#').ToLowerInvariant();
        public static void Start(string channel)
        {
            Stop();
            channel = NormalizeChannel(channel);
            if (channel.Length == 0)
            {
                Status = "No channel set";
                return;
            }
            var session = new Session { channel = channel };
            current = session;
            Channel = channel;
            new Thread(() => Run(session)) { IsBackground = true, Name = "MassColonists Twitch" }.Start();
        }
        public static void Stop()
        {
            Session session = current;
            current = null;
            Connected = false;
            Connecting = false;
            Channel = null;
            if (session == null)
                return;
            session.stopped = true;
            try { session.tcp?.Close(); } catch { /* closing unblocks the reader; errors don't matter */ }
            Status = "Not connected";
        }
        private static void Run(Session session)
        {
            int delayMs = 2000;
            while (!session.stopped)
            {
                bool joined = false, reconnectRequested = false;
                try
                {
                    Status = "Connecting to #" + session.channel + "...";
                    Connecting = true;
                    using (var tcp = new TcpClient())
                    {
                        session.tcp = tcp;
                        tcp.Connect(Host, Port);
                        // Twitch pings about every 5 minutes; a longer silence means the connection is dead.
                        tcp.ReceiveTimeout = 6 * 60 * 1000;
                        using (var ssl = new SslStream(tcp.GetStream()))
                        {
                            ssl.AuthenticateAsClient(Host);
                            var utf8 = new UTF8Encoding(false);
                            var reader = new StreamReader(ssl, utf8);
                            var writer = new StreamWriter(ssl, utf8) { NewLine = "\r\n", AutoFlush = true };
                            writer.WriteLine("CAP REQ :twitch.tv/tags twitch.tv/commands");
                            writer.WriteLine("PASS SCHMOOPIIE");
                            writer.WriteLine("NICK justinfan" + new Random().Next(10000, 99999));
                            writer.WriteLine("JOIN #" + session.channel);
                            string line;
                            while (!session.stopped && (line = reader.ReadLine()) != null)
                            {
                                string command = Command(line, out string args);
                                if (command == "PING")
                                    writer.WriteLine("PONG " + args);
                                else if (command == "JOIN" && args == "#" + session.channel)
                                {
                                    Status = "Connected to #" + session.channel;
                                    Connected = true;
                                    Connecting = false;
                                    delayMs = 2000;
                                    joined = true;
                                    Connects++;
                                }
                                else if (command == "RECONNECT")
                                {
                                    reconnectRequested = true; // Twitch maintenance: reconnect quietly
                                    break;
                                }
                                else if (SubNoticeParser.TryParse(line, DateTime.UtcNow, out SubNotice notice))
                                    Notices.Enqueue(notice);
                            }
                        }
                    }
                    if (!session.stopped)
                        Status = "Disconnected, reconnecting...";
                }
                catch (Exception e)
                {
                    if (!session.stopped)
                        Status = "Disconnected (" + e.Message + "), retrying...";
                }
                if (!session.stopped)
                {
                    Connected = false;
                    Connecting = false; // waiting to retry; shown as down until the next attempt
                }
                if (joined && !reconnectRequested && !session.stopped)
                    Drops++;
                for (int waited = 0; waited < delayMs && !session.stopped; waited += 250)
                    Thread.Sleep(250);
                delayMs = Math.Min(delayMs * 2, 60000);
            }
        }

        /// <summary>
        /// The IRC command of a line ("PING", "JOIN", "USERNOTICE", ...), skipping the optional "@tags"
        /// and ":prefix" parts; <paramref name="args"/> is the rest of the line after it.
        /// </summary>
        internal static string Command(string line, out string args)
        {
            int i = 0;
            if (line.StartsWith("@"))
                i = SkipToken(line, i);
            if (i < line.Length && line[i] == ':')
                i = SkipToken(line, i);
            int end = line.IndexOf(' ', i);
            if (end < 0)
            {
                args = "";
                return line.Substring(i);
            }
            args = line.Substring(end + 1);
            return line.Substring(i, end - i);
        }

        private static int SkipToken(string line, int i)
        {
            int space = line.IndexOf(' ', i);
            return space < 0 ? line.Length : space + 1;
        }
    }
    /// <summary>Turns Twitch USERNOTICE lines into <see cref="SubNotice"/>s. Stateless; grouping is <see cref="GiftGrouper"/>'s job.</summary>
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
        public static bool TryParse(string line, DateTime receivedUtc, out SubNotice notice)
        {
            notice = default;
            if (line == null || !line.StartsWith("@"))
                return false;
            int space = line.IndexOf(' ');
            if (space < 0)
                return false;
            // After the tags: ":tmi.twitch.tv USERNOTICE #channel[ :message]" or
            // ":login!login@login.tmi.twitch.tv PRIVMSG #channel :message" (a cheer carries a "bits" tag)
            string[] parts = line.Substring(space + 1).Split(new[] { ' ' }, 3);
            if (parts.Length < 2 || (parts[1] != "USERNOTICE" && parts[1] != "PRIVMSG"))
                return false;
            Dictionary<string, string> tags = ParseTags(line.Substring(1, space - 1));
            bool cheer = parts[1] == "PRIVMSG";
            int bits = 0;
            // Most chat lines are ordinary messages: drop them before doing anything else.
            if (cheer && (!int.TryParse(Tag(tags, "bits"), out bits) || bits <= 0))
                return false;
            string login = Tag(tags, "login");
            if (login.Length == 0)
                login = PrefixNick(parts[0]); // PRIVMSG has no login tag
            string name = Tag(tags, "display-name");
            if (name.Length == 0)
                name = login;
            if (name.Length == 0)
                return false;
            notice = new SubNotice
            {
                login = login, name = name, receivedUtc = receivedUtc,
                anonymous = login == AnonymousGifterLogin,
                color = Tag(tags, "color"),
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
        /// <summary>"login" from ":login!login@login.tmi.twitch.tv".</summary>
        private static string PrefixNick(string prefix)
        {
            if (!prefix.StartsWith(":"))
                return "";
            int bang = prefix.IndexOf('!');
            return bang > 1 ? prefix.Substring(1, bang - 1) : prefix.Substring(1);
        }

        private static string Tag(Dictionary<string, string> tags, string key) =>
            tags.TryGetValue(key, out string value) ? value : "";
        private static Dictionary<string, string> ParseTags(string raw)
        {
            var tags = new Dictionary<string, string>();
            foreach (string pair in raw.Split(';'))
            {
                int eq = pair.IndexOf('=');
                if (eq > 0)
                    tags[pair.Substring(0, eq)] = Unescape(pair.Substring(eq + 1));
            }
            return tags;
        }
        /// <summary>IRCv3 tag value unescaping.</summary>
        private static string Unescape(string value)
        {
            if (value.IndexOf('\\') < 0)
                return value;
            var sb = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c != '\\' || i + 1 >= value.Length)
                {
                    if (c != '\\')
                        sb.Append(c);
                    continue;
                }
                char next = value[++i];
                switch (next)
                {
                    case ':': sb.Append(';'); break;
                    case 's': sb.Append(' '); break;
                    case 'r': sb.Append('\r'); break;
                    case 'n': sb.Append('\n'); break;
                    default: sb.Append(next); break;
                }
            }
            return sb.ToString();
        }
    }
    /// <summary>
    /// Debounces gift notices per gifter so a gift of N subs counts once, as N. Twitch sends one
    /// "submysterygift" (with the total) plus one "subgift" per recipient, in no guaranteed order.
    /// Each notice restarts the gifter's quiet timer; once they've been quiet for <see cref="QuietTime"/>
    /// the burst becomes one event of max(announced total, individual gifts seen). That covers any
    /// order, a missing follow-up (the total wins) and a missed announcement (the gifts are counted).
    /// Not thread-safe; used on the main thread only.
    /// </summary>
    public class GiftGrouper
    {
        public static readonly TimeSpan QuietTime = TimeSpan.FromSeconds(5);
        private class Burst
        {
            public string name;
            public bool anonymous;
            public string color;
            public int announced, announcedPoints;
            public int gifts, giftPoints;
            public DateTime lastUtc;
        }
        private readonly Dictionary<string, Burst> bursts = new Dictionary<string, Burst>();

        /// <summary>
        /// Bits each cheerer (by login) has cheered toward their next point. In memory only, so it's
        /// cleared when the game closes. Anonymous cheers share one bank.
        /// </summary>
        private readonly Dictionary<string, int> bankedBits = new Dictionary<string, int>();

        /// <summary>Bits per reward point; set from the mod settings. Banked bits stay as bits if it changes.</summary>
        public int bitsPerPoint = 500;

        /// <summary>Points for one Tier 1 / Prime sub; set from the mod settings. Tiers 2 and 3 multiply it.</summary>
        public int pointsPerSub = 1;

        private int SubPoints(SubNotice notice) => notice.tierMultiplier * Math.Max(1, pointsPerSub);

        public int BankedBits(string login) =>
            bankedBits.TryGetValue((login ?? "").ToLowerInvariant(), out int bits) ? bits : 0;
        public void Add(SubNotice notice, List<SubEvent> output)
        {
            if (notice.kind == SubNoticeKind.Sub)
            {
                output.Add(new SubEvent { name = notice.name, count = 1, points = SubPoints(notice), color = notice.color });
                return;
            }
            if (notice.kind == SubNoticeKind.Cheer)
            {
                // Bank the bits per cheerer; every full bitsPerPoint becomes a point, the rest stays banked.
                int rate = Math.Max(1, bitsPerPoint);
                string key = notice.login.ToLowerInvariant();
                bankedBits.TryGetValue(key, out int total);
                total += notice.bits;
                int points = total / rate;
                bankedBits[key] = total - points * rate;
                if (points > 0)
                    output.Add(new SubEvent
                    {
                        name = notice.name, bits = points * rate, points = points,
                        anonymous = notice.anonymous, color = notice.color,
                    });
                return;
            }
            // A backlog (e.g. notices queued while in the main menu) can hold a burst that had already
            // gone quiet before this notice arrived: close it first, by timestamps, not flush timing.
            if (bursts.TryGetValue(notice.login, out Burst burst) && notice.receivedUtc - burst.lastUtc >= QuietTime)
            {
                Emit(burst, output);
                burst = null;
            }
            if (burst == null)
                bursts[notice.login] = burst = new Burst();
            burst.name = notice.name;
            burst.anonymous = notice.anonymous;
            if (!string.IsNullOrEmpty(notice.color))
                burst.color = notice.color;
            if (notice.kind == SubNoticeKind.BulkGift)
            {
                burst.announced += notice.count;
                burst.announcedPoints += notice.count * SubPoints(notice);
            }
            else
            {
                burst.gifts++;
                burst.giftPoints += SubPoints(notice);
            }
            if (notice.receivedUtc > burst.lastUtc)
                burst.lastUtc = notice.receivedUtc;
        }
        /// <summary>Emits bursts whose gifter has been quiet for <see cref="QuietTime"/>.</summary>
        public void Flush(DateTime nowUtc, List<SubEvent> output)
        {
            List<string> done = null;
            foreach (KeyValuePair<string, Burst> pair in bursts)
            {
                Burst burst = pair.Value;
                if (nowUtc - burst.lastUtc < QuietTime)
                    continue;
                Emit(burst, output);
                (done ?? (done = new List<string>())).Add(pair.Key);
            }
            if (done != null)
                foreach (string login in done)
                    bursts.Remove(login);
        }
        /// <summary>Whichever side saw more subs (announcement or individual gifts) supplies both counts.</summary>
        private static void Emit(Burst burst, List<SubEvent> output)
        {
            bool useAnnounced = burst.announced >= burst.gifts;
            output.Add(new SubEvent
            {
                name = burst.name, anonymous = burst.anonymous, color = burst.color,
                count = useAnnounced ? burst.announced : burst.gifts,
                points = useAnnounced ? burst.announcedPoints : burst.giftPoints,
            });
        }
    }
}






