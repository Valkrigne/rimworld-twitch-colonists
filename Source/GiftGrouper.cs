using System;
using System.Collections.Generic;

namespace TwitchColonists
{
    /// <summary>
    /// Turns parsed <see cref="SubNotice"/>s into reward-worthy <see cref="SubEvent"/>s, applying the
    /// points settings. A viewer's own sub becomes an event right away; cheers are banked per cheerer
    /// until they reach a point; gift subs are grouped as below.
    ///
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
            public string name, login;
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

        /// <summary>Drops open gift bursts and banked bits.</summary>
        internal void Clear()
        {
            bursts.Clear();
            bankedBits.Clear();
        }

        public int BankedBits(string login) =>
            bankedBits.TryGetValue((login ?? "").ToLowerInvariant(), out int bits) ? bits : 0;
        public void Add(SubNotice notice, List<SubEvent> output)
        {
            if (notice.kind == SubNoticeKind.Sub)
            {
                output.Add(new SubEvent { name = notice.name, login = notice.login, count = 1, points = SubPoints(notice), color = notice.color });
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
                        name = notice.name, login = notice.login, bits = points * rate, points = points,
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
            burst.login = notice.login;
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
                name = burst.name, login = burst.login, anonymous = burst.anonymous, color = burst.color,
                count = useAnnounced ? burst.announced : burst.gifts,
                points = useAnnounced ? burst.announcedPoints : burst.giftPoints,
            });
        }
    }
}
