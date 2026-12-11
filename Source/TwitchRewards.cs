using System.Collections.Generic;
using System.Linq;
using RimWorld;
using TwitchConnector;
using Verse;

namespace TwitchColonists
{
    /// <summary>The rewards a tier can give. Each has its own class under Rewards/; <see cref="TwitchRewards.Deliver"/> picks which.</summary>
    public enum RewardKind
    {
        Pawn,
        SupplyCrate,
        Raid,
    }

    [DefOf]
    public static class TwitchRewardsDefOf
    {
        public static ThingDef TwitchColonists_TwitchSpawnPoint;

        static TwitchRewardsDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(TwitchRewardsDefOf));
    }

    /// <summary>Hands queued Twitch events to the game on the main thread. Created by the game via reflection.</summary>
    public class TwitchRewardsComponent : GameComponent
    {
        public TwitchRewardsComponent(Game game)
        {
            TwitchRewards.ClearPendingChoices();
        }

        public override void GameComponentUpdate()
        {
            // Wait for a colony to deliver to; events received meanwhile stay queued. Before Playing (e.g. new-game
            // setup on the Entry scene) the game has no world yet, so AnyPlayerHomeMap would throw.
            if (Current.ProgramState != ProgramState.Playing || Find.AnyPlayerHomeMap == null)
                return;
            TwitchRewards.ProcessNotices();
            TwitchRewards.CheckConnection();
            TwitchRewards.CheckChatTimeouts();
            Window_AwaitingChat.ShowIfNeeded();
            TwitchRewards.ShowNextChoice(); // once the open choice is answered, the next one appears
        }
    }

    /// <summary>A reward waiting for the player's (or, when <see cref="askedInChat"/>, the viewer's) choice.</summary>
    public class PendingChoice
    {
        public SubEvent ev;
        public List<Dictionary<RewardKind, int>> options;
        /// <summary>The viewer was asked in chat (<see cref="ChatChoices.Prompt"/>), so the buttons show their letters.</summary>
        public bool askedInChat;
        /// <summary>The player sets the amounts by hand (<see cref="TwitchRewards.NeedsManual"/>), so the viewer isn't asked.</summary>
        public bool manual;
        /// <summary>When the viewer was asked (realtime, so pausing doesn't stretch it).</summary>
        public float askedAt;
    }

    public static class TwitchRewards
    {
        public static readonly RewardKind[] Kinds = (RewardKind[])System.Enum.GetValues(typeof(RewardKind));

        private static readonly GiftGrouper grouper = new GiftGrouper();
        private static readonly List<SubEvent> ready = new List<SubEvent>();

        private static int seenDrops, seenConnects;
        private static bool warnedDrop;

        /// <summary>Red letter when an established chat connection drops; a message once it's back.</summary>
        public static void CheckConnection()
        {
            int drops = TwitchChat.Drops, connects = TwitchChat.Connects;
            if (drops != seenDrops)
            {
                seenDrops = drops;
                seenConnects = connects; // only a join after this drop counts as "back"
                warnedDrop = true;
                string label = "TwitchColonists_Twitch_DroppedLabel".Translate();
                string text = "TwitchColonists_Twitch_DroppedText".Translate(TwitchChat.Channel ?? "");
                TwitchEventLog.Write(label + ": " + text);
                Find.LetterStack.ReceiveLetter(label, text, LetterDefOf.ThreatBig);
            }
            else if (connects != seenConnects)
            {
                seenConnects = connects;
                if (warnedDrop)
                {
                    warnedDrop = false;
                    Notify("TwitchColonists_Twitch_Reconnected".Translate(), MessageTypeDefOf.PositiveEvent, historical: false);
                }
            }
        }

        /// <summary>Logs a message to the event log and shows it in game.</summary>
        public static void Notify(string text, MessageTypeDef type, LookTargets targets = null, bool historical = true)
        {
            TwitchEventLog.Write(text);
            if (targets != null)
                Messages.Message(text, targets, type, historical);
            else
                Messages.Message(text, type, historical);
        }

        /// <summary>Groups received notices into sub events and handles those that are ready.</summary>
        public static void ProcessNotices()
        {
            grouper.bitsPerPoint = TwitchRewardsMod.Settings.bitsPerPoint;
            grouper.pointsPerSub = TwitchRewardsMod.Settings.pointsPerSub;
            while (TwitchFeed.Notices.TryDequeue(out SubNotice notice))
            {
                if (notice.kind == SubNoticeKind.Cheer && !TwitchRewardsMod.Settings.bitsEnabled)
                    continue; // bits switched off: not rewarded, not banked
                grouper.Add(notice, ready);
                // Every cheer is logged with what's banked afterwards, including ones too small to reward yet.
                if (notice.kind == SubNoticeKind.Cheer)
                    TwitchEventLog.Write("TwitchColonists_Twitch_LogCheer".Translate(notice.name, notice.bits,
                        grouper.BankedBits(notice.login), grouper.bitsPerPoint));
            }
            grouper.Flush(System.DateTime.UtcNow, ready);
            foreach (SubEvent ev in ready)
                Handle(ev);
            ready.Clear();
        }

        /// <summary>
        /// Rewards waiting for the player's choice, oldest first. Only one choice popup is shown at a time (RimWorld
        /// replaces an open window of the same type), so later ones wait here until it's answered.
        /// </summary>
        private static readonly List<PendingChoice> pendingChoices = new List<PendingChoice>();

        public static int PendingChoiceCount => pendingChoices.Count;

        /// <summary>
        /// Choices the viewer was asked about in chat, oldest first, with no popup yet: they get
        /// <see cref="ChatAnswerSeconds"/> to answer before <see cref="CheckChatTimeouts"/> shows the popup or picks
        /// at random (<see cref="TwitchRewardsSettings.randomIfNoChatAnswer"/>).
        /// </summary>
        private static readonly List<PendingChoice> awaitingChat = new List<PendingChoice>();

        internal static IReadOnlyList<PendingChoice> AwaitingChat => awaitingChat;

        /// <summary>How long a viewer has to choose in chat (<see cref="TwitchRewardsSettings.chatAnswerSeconds"/>).</summary>
        internal static float ChatAnswerSeconds => TwitchRewardsMod.Settings.chatAnswerSeconds;

        /// <summary>Choices whose viewer didn't answer in time: the popup, or a random option.</summary>
        public static void CheckChatTimeouts()
        {
            float now = UnityEngine.Time.realtimeSinceStartup;
            while (awaitingChat.Count > 0 && now - awaitingChat[0].askedAt >= ChatAnswerSeconds)
            {
                PendingChoice choice = awaitingChat[0];
                awaitingChat.RemoveAt(0);
                if (!TwitchRewardsMod.Settings.randomIfNoChatAnswer)
                {
                    pendingChoices.Add(choice); // the viewer can still answer while it's shown
                    continue;
                }
                int index = Rand.Range(0, choice.options.Count);
                string label = Label(choice.options[index]);
                TwitchEventLog.Write("TwitchColonists_Twitch_PickedAtRandom".Translate(choice.ev.name, ChatChoices.Letter(index), label));
                TwitchChat.Send("TwitchColonists_Twitch_ChatPickedAtRandom".Translate(choice.ev.login, label));
                Deliver(choice.ev, choice.options[index]);
            }
        }

        /// <summary>For the in-game tests: gift bursts and banked bits start empty in each scenario.</summary>
        internal static void ForgetGrouping() => grouper.Clear();

        /// <summary>Opens the next waiting choice, unless one is already on screen.</summary>
        public static void ShowNextChoice()
        {
            if (pendingChoices.Count == 0 || Find.WindowStack.IsOpen<Dialog_ChooseReward>())
                return;
            PendingChoice next = pendingChoices[0];
            pendingChoices.RemoveAt(0);
            Find.WindowStack.Add(new Dialog_ChooseReward(next));
        }

        /// <summary>
        /// A viewer's answer in chat to the reward choice they were asked about (<see cref="ChatChoices"/>): their
        /// oldest such choice gets the option they named, whether it's on screen, queued behind another popup or
        /// still waiting for chat. Other chat is ignored. Main thread.
        /// </summary>
        public static void AnswerFromChat(ChatMessage message)
        {
            if (Current.ProgramState != ProgramState.Playing)
                return;
            string bot = TwitchChat.BotLogin;
            if (Find.WindowStack.WindowOfType<Dialog_ChooseReward>() is Dialog_ChooseReward open && open.Pending.askedInChat
                && ChatChoices.TryReadAnswer(message, open.Pending.ev.login, bot, open.Pending.options.Count, out int index))
            {
                ChosenInChat(open.Pending, index);
                open.Choose(open.Pending.options[index]);
                return;
            }
            // Popups queue choices that timed out, which are older than those still waiting for chat.
            foreach (List<PendingChoice> list in new[] { pendingChoices, awaitingChat })
                for (int i = 0; i < list.Count; i++)
                {
                    PendingChoice waiting = list[i];
                    if (waiting.askedInChat && ChatChoices.TryReadAnswer(message, waiting.ev.login, bot, waiting.options.Count, out index))
                    {
                        list.RemoveAt(i);
                        ChosenInChat(waiting, index);
                        Deliver(waiting.ev, waiting.options[index]);
                        return;
                    }
                }
        }

        private static void ChosenInChat(PendingChoice choice, int index) =>
            TwitchEventLog.Write("TwitchColonists_Twitch_ChosenInChat".Translate(choice.ev.name, ChatChoices.Letter(index), Label(choice.options[index])));

        /// <summary>A new or loaded game starts with no waiting choices (they belonged to the previous game).</summary>
        public static void ClearPendingChoices()
        {
            pendingChoices.Clear();
            awaitingChat.Clear();
        }

        public static void Handle(SubEvent ev, bool retriggered = false)
        {
            // The one line per event that carries its data, so the log window can re-trigger it.
            var logTxt = "TwitchColonists_Twitch_LogReceived".Translate(ev.name, Worth(ev));
            if (retriggered)
            {
                logTxt += " " + "TwitchColonists_Twitch_LogRetriggered".Translate();
            }
            TwitchEventLog.Write(logTxt, ev);
            List<Dictionary<RewardKind, int>> options = Options(ev.points, TwitchRewardsMod.Settings.tiers, out bool overLimit);
            bool manual = NeedsManual(options, overLimit);
            if (options.Count == 1 && !manual)
                Deliver(ev, options[0]);
            else if (options.Count > 0) // several options, or one over its tier's limit (allocated by hand)
                QueueChoice(ev, options, manual, reprompted: false);
            // No tier is small enough for this many points: nothing to give.
        }

        /// <summary>
        /// Shows the reward choice for an event again (from the event log), with the options the current
        /// tiers give. Unlike Handle it doesn't log a new "received" line; it always asks, even if only one
        /// option fits now.
        /// </summary>
        public static void Reprompt(SubEvent ev)
        {
            List<Dictionary<RewardKind, int>> options = Options(ev.points, TwitchRewardsMod.Settings.tiers, out bool overLimit);
            if (options.Count == 0)
            {
                Notify("TwitchColonists_Twitch_RepromptNoOptions".Translate(ev.name, Worth(ev)), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }
            QueueChoice(ev, options, NeedsManual(options, overLimit), reprompted: true);
        }

        /// <summary>Logs the choice (re-promptable from the log) and queues its popup.</summary>
        private static void QueueChoice(SubEvent ev, List<Dictionary<RewardKind, int>> options, bool manual, bool reprompted)
        {
            string text = "TwitchColonists_Twitch_ChoiceTitle".Translate(ev.name, Worth(ev)) + " Options: " + string.Join(" | ", options.Select(Label));
            if (reprompted)
                text += " " + "TwitchColonists_Twitch_LogReprompted".Translate();
            TwitchEventLog.Write(text, ev, choice: true);
            var choice = new PendingChoice { ev = ev, options = options, manual = manual };
            // With a bot account the viewer chooses first, in chat, from up to MaxChatOptions; the popup (with letters on its buttons) comes
            // only if they don't answer in time, unless the settings pick at random instead.
            if (!ev.anonymous && !string.IsNullOrEmpty(ev.login) && !manual && options.Count <= MaxChatOptions
                && TwitchRewardsMod.Settings.chatChoices && TwitchChat.CanSend)
                choice.askedInChat = TwitchChat.Send(ChatChoices.Prompt(ev, options));
            if (choice.askedInChat)
            {
                choice.askedAt = UnityEngine.Time.realtimeSinceStartup;
                awaitingChat.Add(choice);
                Notify("TwitchColonists_Twitch_WaitingForChat".Translate(ev.name, Worth(ev), ChatAnswerSeconds.ToString("0")),
                    MessageTypeDefOf.NeutralEvent, historical: false);
                return;
            }
            pendingChoices.Add(choice);
            ShowNextChoice();
        }

        /// <summary>The most preset buttons a reward choice shows; past this the player sets the amounts by hand.</summary>
        public const int MaxPresets = 6;

        /// <summary>The most options a viewer is asked to choose from in chat; past this the player chooses in the popup.</summary>
        public const int MaxChatOptions = 3;

        /// <summary>
        /// Every mix of tiers that spends the points, so that nothing more fits: the dearest tiers first, as many of
        /// them as possible, then one fewer each time. With tiers 1 → pawn and 5 → crate, 10 points offer
        /// "2 crates", "1 crate + 5 pawns" or "10 pawns". Stops after <see cref="MaxPresets"/> + 1 options, since
        /// that many are allocated by hand (<see cref="NeedsManual"/>) anyway. <paramref name="overLimit"/> is true when
        /// any option gives more of a tier than that tier's <see cref="RewardTier.max"/>.
        /// Tier thresholds (<see cref="RewardTier.subs"/>) are in points; the field keeps its name for saved settings.
        /// </summary>
        public static List<Dictionary<RewardKind, int>> Options(int points, List<RewardTier> tiers, out bool overLimit)
        {
            List<RewardTier> sorted = tiers.Where(t => t.subs > 0 && t.subs <= points).OrderByDescending(t => t.subs).ToList();
            var options = new List<Dictionary<RewardKind, int>>();
            overLimit = false;
            if (sorted.Count > 0)
                AddMixes(sorted, 0, points, new int[sorted.Count], options, ref overLimit);
            return options;
        }

        private static void AddMixes(List<RewardTier> sorted, int tier, int left, int[] counts, List<Dictionary<RewardKind, int>> options, ref bool overLimit)
        {
            int most = left / sorted[tier].subs;
            bool last = tier == sorted.Count - 1; // the cheapest tier takes all it can, so no fitting points are left over
            for (int count = most; count >= (last ? most : 0) && options.Count <= MaxPresets; count--)
            {
                counts[tier] = count;
                if (!last)
                {
                    AddMixes(sorted, tier + 1, left - count * sorted[tier].subs, counts, options, ref overLimit);
                    continue;
                }
                var parts = new Dictionary<RewardKind, int>();
                for (int i = 0; i < sorted.Count; i++)
                    if (counts[i] > 0)
                    {
                        parts.TryGetValue(sorted[i].kind, out int had);
                        parts[sorted[i].kind] = had + counts[i];
                    }
                if (parts.Count > 0 && !options.Any(o => o.Count == parts.Count && !o.Except(parts).Any()))
                {
                    options.Add(parts);
                    overLimit |= sorted.Where((t, i) => t.max > 0 && counts[i] > t.max).Any();
                }
            }
        }

        /// <summary>True when the presets can't be offered as buttons: too many of them, or any over a tier's limit (from <see cref="Options"/>).</summary>
        public static bool NeedsManual(List<Dictionary<RewardKind, int>> options, bool overLimit) =>
            options.Count > MaxPresets || overLimit;

        public static string Label(Dictionary<RewardKind, int> option) =>
            string.Join(" + ", option.Select(p => ("TwitchColonists_Twitch_Option" + p.Key).Translate(p.Value).ToString()));

        /// <summary>"3 subs, worth 15 points".</summary>
        public static string Worth(SubEvent ev) =>
            ev.bits > 0
                ? (ev.points == 1 ? "TwitchColonists_Twitch_WorthBitsOnePoint" : "TwitchColonists_Twitch_WorthBits").Translate(ev.bits, ev.points)
                : (ev.points == 1 ? "TwitchColonists_Twitch_WorthOnePoint" : ev.count == 1 ? "TwitchColonists_Twitch_WorthOne" : "TwitchColonists_Twitch_Worth")
                    .Translate(ev.count, ev.points);

        public static void Deliver(SubEvent ev, Dictionary<RewardKind, int> option)
        {
            string name = ev.name;
            if (!TryFindTarget(out Map map, out IntVec3 cell))
            {
                Notify("TwitchColonists_Twitch_NoMap".Translate(name), MessageTypeDefOf.RejectInput, historical: false);
                return;
            }

            foreach (KeyValuePair<RewardKind, int> part in option)
            {
                switch (part.Key)
                {
                    case RewardKind.Pawn:
                        PawnReward.Deliver(ev, part.Value, cell, map);
                        break;
                    case RewardKind.SupplyCrate:
                        SupplyCrateReward.Deliver(part.Value, cell, map);
                        break;
                    case RewardKind.Raid:
                        RaidReward.Deliver(part.Value, map);
                        break;
                }
            }
            Notify("TwitchColonists_Twitch_Delivered".Translate(name, Worth(ev), Label(option)),
                MessageTypeDefOf.PositiveEvent, new LookTargets(cell, map));
        }

        /// <summary>Spawn point on the current map, else on any colony map; else the colony's trade drop spot.</summary>
        private static bool TryFindTarget(out Map map, out IntVec3 cell)
        {
            ThingDef def = TwitchRewardsDefOf.TwitchColonists_TwitchSpawnPoint;
            Map current = Find.CurrentMap;
            Thing spot = current?.listerThings.ThingsOfDef(def).FirstOrDefault();
            if (spot == null)
                spot = Find.Maps.Where(m => m.IsPlayerHome)
                    .Select(m => m.listerThings.ThingsOfDef(def).FirstOrDefault())
                    .FirstOrDefault(t => t != null);
            if (spot != null)
            {
                map = spot.Map;
                cell = spot.Position;
                return true;
            }

            map = current != null && current.IsPlayerHome ? current : Find.AnyPlayerHomeMap;
            if (map == null)
            {
                cell = IntVec3.Invalid;
                return false;
            }
            cell = DropCellFinder.TradeDropSpot(map);
            Notify("TwitchColonists_Twitch_NoSpawnPoint".Translate(), MessageTypeDefOf.CautionInput, historical: false);
            return true;
        }
    }
}
