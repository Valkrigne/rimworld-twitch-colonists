using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using RimWorks.Pickle;
using RimWorld;
using TwitchConnector;
using UnityEngine;
using Verse;

namespace TwitchColonists.Steps
{
    /// <summary>
    /// Steps for Twitch rewards: subs, gifts and cheers arrive through Twitch Connector's simulated connection
    /// (TwitchChatTesting), so nothing reaches Twitch. Viewers are named in the steps; the name is both the login
    /// (lower case) and the display name, which is what colonists are nicknamed after.
    /// </summary>
    [PickleSteps]
    public class TwitchColonistsSteps
    {
        // Rewarded colonists exist (inside their drop pods) as soon as a reward is delivered; gifts first wait for
        // the gifter to go quiet. Landing takes a few more seconds of game time.
        private const float ArriveSeconds = 15f;
        private const float LandSeconds = 25f;
        private static float GiftQuietSeconds => (float)GiftGrouper.QuietTime.TotalSeconds + 0.5f;

        private class SavedSettings
        {
            public bool pauseOnChoice, randomIfNoChatAnswer, chatChoices, anyXenotype, fitGear, armColonists, bitsEnabled;
            public float gearValueFactor;
            public int pointsPerSub, bitsPerPoint, chatAnswerSeconds;
            public List<RewardTier> tiers;
        }

        private SavedSettings saved;
        private readonly Dictionary<string, string> colors = new Dictionary<string, string>();
        private float lastNoticeAt = -100f;
        private int logStart;
        private HashSet<int> colonistsBefore; // colonists before the first notice since the last arrival check
        private Thing spawnPoint;

        private static TwitchRewardsSettings Settings => TwitchRewardsMod.Settings;

        // ---- Connection and settings ----

        /// <summary>The default reward settings, without pausing for choices, and a simulated chat connection.</summary>
        [Given("Twitch chat is simulated")]
        public void Simulate(PickleContext ctx)
        {
            ctx.Require(Prefs.DevMode, "the simulated Twitch connection needs dev mode");
            ctx.Require(Find.AnyPlayerHomeMap != null, "rewards need a colony map: load a save first");
            TwitchRewardsSettings s = Settings;
            saved = saved ?? new SavedSettings
            {
                pauseOnChoice = s.pauseOnChoice, randomIfNoChatAnswer = s.randomIfNoChatAnswer, chatChoices = s.chatChoices, anyXenotype = s.anyXenotype, fitGear = s.fitGear, armColonists = s.armColonists,
                bitsEnabled = s.bitsEnabled, gearValueFactor = s.gearValueFactor, pointsPerSub = s.pointsPerSub,
                bitsPerPoint = s.bitsPerPoint, chatAnswerSeconds = s.chatAnswerSeconds, tiers = s.tiers,
            };
            s.pauseOnChoice = false; // the game keeps running, so drop pods land
            s.randomIfNoChatAnswer = false;
            s.chatChoices = true;
            // The simulated connection is a bot account, so viewers are asked in chat first: no waiting for them
            // unless a scenario says so, and the popup comes up as without a bot.
            s.chatAnswerSeconds = 0;
            s.anyXenotype = false;
            s.fitGear = true;
            s.armColonists = true;
            s.gearValueFactor = 1f;
            s.pointsPerSub = 1;
            s.bitsEnabled = true;
            s.bitsPerPoint = 500;
            s.tiers = TwitchRewardsSettings.DefaultTiers();

            // A clean slate: nothing left over from real chat or an earlier scenario.
            TwitchChatTesting.Begin();
            while (TwitchFeed.Notices.TryDequeue(out _)) { }
            TwitchRewards.ForgetGrouping();
            TwitchRewards.ClearPendingChoices();
            MassColonistsDebugActions.ForgetRecentNames();
            CloseChoices();
            colors.Clear();
            colonistsBefore = null;
            logStart = LogLines().Count;
        }

        [Given("each sub is worth {int} points")]
        public void PointsPerSub(PickleContext ctx, int points) => Settings.pointsPerSub = points;

        [Given("every {int} bits make a point")]
        public void BitsPerPoint(PickleContext ctx, int bits) => Settings.bitsPerPoint = bits;

        [Given("bits don't count toward rewards")]
        public void NoBits(PickleContext ctx) => Settings.bitsEnabled = false;

        [Given("a reward may give at most {int} colonist(s)")]
        public void MaxColonists(PickleContext ctx, int max)
        {
            foreach (RewardTier tier in Settings.tiers.Where(t => t.kind == RewardKind.Pawn))
                tier.max = max;
        }

        /// <summary>Puts the player's real connection and settings back, so one scenario can't reach the next.</summary>
        [AfterScenario]
        public void Restore()
        {
            TwitchChatTesting.End();
            CloseChoices();
            TwitchRewards.ClearPendingChoices();
            if (spawnPoint != null && !spawnPoint.Destroyed)
                spawnPoint.Destroy();
            spawnPoint = null;
            if (saved == null)
                return;
            TwitchRewardsSettings s = Settings;
            s.pauseOnChoice = saved.pauseOnChoice;
            s.randomIfNoChatAnswer = saved.randomIfNoChatAnswer;
            s.chatChoices = saved.chatChoices;
            s.anyXenotype = saved.anyXenotype;
            s.fitGear = saved.fitGear;
            s.armColonists = saved.armColonists;
            s.bitsEnabled = saved.bitsEnabled;
            s.gearValueFactor = saved.gearValueFactor;
            s.pointsPerSub = saved.pointsPerSub;
            s.chatAnswerSeconds = saved.chatAnswerSeconds;
            s.bitsPerPoint = saved.bitsPerPoint;
            s.tiers = saved.tiers;
            saved = null;
        }

        private static void CloseChoices()
        {
            while (Find.WindowStack.WindowOfType<Dialog_ChooseReward>() is Dialog_ChooseReward open)
                Find.WindowStack.TryRemove(open, doCloseSound: false);
        }

        // ---- Subs, gifts and cheers ----

        [Given("{string} has the chat color {string}")]
        public void ChatColor(PickleContext ctx, string viewer, string color) => colors[viewer] = color;

        [When("{string} subscribes")]
        public Task Subscribes(PickleContext ctx, string viewer) => Notice(ctx, viewer, "sub", ("msg-param-sub-plan", "1000"));

        [When("{string} subscribes at tier {int}")]
        public Task SubscribesAtTier(PickleContext ctx, string viewer, int tier)
        {
            ctx.Require(tier >= 1 && tier <= 3, "Twitch sub tiers are 1, 2 and 3");
            return Notice(ctx, viewer, "sub", ("msg-param-sub-plan", tier * 1000 + ""));
        }

        [When("{string} subscribes with Prime")]
        public Task SubscribesWithPrime(PickleContext ctx, string viewer) => Notice(ctx, viewer, "sub", ("msg-param-sub-plan", "Prime"));

        [When("{string} resubscribes")]
        public Task Resubscribes(PickleContext ctx, string viewer) => Notice(ctx, viewer, "resub", ("msg-param-sub-plan", "1000"));

        /// <summary>Twitch's usual order: the announcement with the total, then one notice per recipient.</summary>
        [When("{string} gifts {int} sub(s)")]
        public Task Gifts(PickleContext ctx, string viewer, int count) => Gift(ctx, viewer, count, announce: true, announceLast: false);

        [When("{string} gifts {int} sub(s), announced last")]
        public Task GiftsAnnouncedLast(PickleContext ctx, string viewer, int count) => Gift(ctx, viewer, count, announce: true, announceLast: true);

        [When("{string} gifts {int} sub(s) without an announcement")]
        public Task GiftsUnannounced(PickleContext ctx, string viewer, int count) => Gift(ctx, viewer, count, announce: false, announceLast: false);

        /// <summary>Two gifters at the same moment: both announcements, then their gifts interleaved, as Twitch may send them.</summary>
        [When("{string} and {string} each gift {int} subs at once")]
        public async Task TwoGift(PickleContext ctx, string first, string second, int count)
        {
            ctx.Require(count > 0, "a gift needs at least one sub");
            (string, string) plan = ("msg-param-sub-plan", "1000");
            foreach (string viewer in new[] { first, second })
                Inject(ctx, viewer, true, "", ("msg-id", "submysterygift"), ("msg-param-mass-gift-count", count + ""), plan);
            for (int i = 0; i < count; i++)
                foreach (string viewer in new[] { first, second })
                    Inject(ctx, viewer, true, "", ("msg-id", "subgift"), plan, ("msg-param-recipient-user-name", viewer + "fan" + i));
            await ctx.WaitFrames(2);
        }

        /// <summary>Twitch credits anonymous gifts to the login "ananonymousgifter".</summary>
        [When("an anonymous viewer gifts {int} sub(s)")]
        public Task AnonymousGifts(PickleContext ctx, int count) => Gift(ctx, "AnAnonymousGifter", count, announce: true, announceLast: false);

        [When("{string} cheers {int} bits")]
        public async Task Cheers(PickleContext ctx, string viewer, int bits)
        {
            Inject(ctx, viewer, notice: false, text: "Cheer" + bits + " hi", ("bits", bits.ToString()));
            await ctx.WaitFrames(2);
        }

        /// <summary>Waits until the gifter has been quiet long enough for the gift to be counted, then a frame for it to be handled.</summary>
        [When("I wait for the gifts to be counted", TimeoutSeconds = 15f)]
        public async Task WaitForGifts(PickleContext ctx)
        {
            await ctx.WaitUntil(() => Time.realtimeSinceStartup - lastNoticeAt >= GiftQuietSeconds, GiftQuietSeconds + 5f);
            await ctx.WaitFrames(3);
        }

        private async Task Gift(PickleContext ctx, string viewer, int count, bool announce, bool announceLast)
        {
            ctx.Require(count > 0, "a gift needs at least one sub");
            (string, string) plan = ("msg-param-sub-plan", "1000");
            if (announce && !announceLast)
                Inject(ctx, viewer, true, "", ("msg-id", "submysterygift"), ("msg-param-mass-gift-count", count + ""), plan);
            for (int i = 0; i < count; i++)
                Inject(ctx, viewer, true, "", ("msg-id", "subgift"), plan, ("msg-param-recipient-user-name", "recipient" + i));
            if (announce && announceLast)
                Inject(ctx, viewer, true, "", ("msg-id", "submysterygift"), ("msg-param-mass-gift-count", count + ""), plan);
            await ctx.WaitFrames(2);
        }

        private async Task Notice(PickleContext ctx, string viewer, string msgId, params (string key, string value)[] tags)
        {
            Inject(ctx, viewer, true, "", tags.Append(("msg-id", msgId)).ToArray());
            await ctx.WaitFrames(2); // delivered on the next frame, like real chat
        }

        private void Inject(PickleContext ctx, string viewer, bool notice, string text, params (string key, string value)[] tags)
        {
            ctx.Require(TwitchChatTesting.Active, "chat needs the step 'Twitch chat is simulated' first");
            colonistsBefore = colonistsBefore ?? new HashSet<int>(Colonists().Select(p => p.thingIDNumber));
            colors.TryGetValue(viewer, out string color);
            var all = new Dictionary<string, string> { ["user-id"] = "test-" + viewer.ToLowerInvariant(), ["display-name"] = viewer };
            if (color != null)
                all["color"] = color;
            foreach ((string key, string value) in tags)
                all[key] = value;
            var message = new ChatMessage { login = viewer.ToLowerInvariant(), displayName = viewer, text = text, color = color ?? "", tags = all };
            if (notice)
                TwitchChatTesting.InjectNotice(message);
            else
                TwitchChatTesting.Inject(message);
            lastNoticeAt = Time.realtimeSinceStartup;
        }

        // ---- Colonists ----

        [Then("a colonist nicknamed {string} arrives", TimeoutSeconds = ArriveSeconds + 5f)]
        public Task Arrives(PickleContext ctx, string nick) => ArriveAll(ctx, new[] { nick });

        /// <summary>A comma-separated list of nicknames, e.g. "Erin1, Erin2, Erin3".</summary>
        [Then("colonists nicknamed {string} arrive", TimeoutSeconds = ArriveSeconds + 5f)]
        public Task ArriveList(PickleContext ctx, string nicks) =>
            ArriveAll(ctx, nicks.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToArray());

        private async Task ArriveAll(PickleContext ctx, string[] nicks)
        {
            await ctx.AssertEventually(() => nicks.All(n => WithNick(n) != null),
                () => $"colonists nicknamed {string.Join(", ", nicks)} should arrive; colonists: {Nicknames()}; {RewardState()}", ArriveSeconds);
            colonistsBefore = null;
        }

        /// <summary>Counts colonists that weren't there when the first notice since the last arrival check was sent.</summary>
        [Then("{int} new colonist(s) arrive(s)", TimeoutSeconds = ArriveSeconds + 5f)]
        public async Task NewArrive(PickleContext ctx, int count)
        {
            ctx.Require(colonistsBefore != null, "send a sub, gift or cheer first");
            await ctx.AssertEventually(() => NewColonists().Count == count,
                () => $"{count} new colonist(s) should arrive, not {NewColonists().Count}: {NicknamesOf(NewColonists())}; {RewardState()}", ArriveSeconds);
            await ctx.WaitFrames(5);
            ctx.Assert(NewColonists().Count == count, $"exactly {count} new colonist(s) should arrive, not {NewColonists().Count}: {NicknamesOf(NewColonists())}");
            colonistsBefore = null;
        }

        /// <summary>Waits as long as a gift takes to be counted, then checks that nothing came.</summary>
        [Then("no new colonist arrives", TimeoutSeconds = 15f)]
        public async Task NoneArrive(PickleContext ctx)
        {
            await WaitForGifts(ctx);
            List<Pawn> arrived = colonistsBefore == null ? new List<Pawn>() : NewColonists();
            ctx.Assert(arrived.Count == 0, $"no colonist should arrive, but these did: {NicknamesOf(arrived)}; {RewardState()}");
        }

        [Then("no new colonist is nicknamed after {string}")]
        public void NoneNamedAfter(PickleContext ctx, string viewer)
        {
            string stem = viewer.Substring(0, Math.Min(viewer.Length, Dialog_SpawnColonists.MaxNickLength - 4));
            List<Pawn> named = Colonists().Where(p => Nick(p)?.StartsWith(stem, StringComparison.OrdinalIgnoreCase) == true).ToList();
            ctx.Assert(named.Count == 0, $"no colonist should be nicknamed after '{viewer}': {NicknamesOf(named)}");
        }

        /// <summary>Clothes that can be dyed are in the game color nearest the viewer's chat color.</summary>
        [Then("the colonist {string} is dressed in the chat color of {string}")]
        public void DressedInChatColor(PickleContext ctx, string nick, string viewer)
        {
            Pawn pawn = WithNick(nick);
            ctx.Require(pawn != null, $"no colonist nicknamed '{nick}'; colonists: {Nicknames()}");
            ctx.Require(colors.TryGetValue(viewer, out string hex), $"give '{viewer}' a chat color first");
            ColorDef expected = PawnReward.MatchColor(hex);
            ctx.Require(expected != null, $"no game color matches '{hex}'");
            List<Apparel> dyeable = pawn.apparel?.WornApparel.Where(a => a.TryGetComp<CompColorable>() != null).ToList() ?? new List<Apparel>();
            ctx.Require(dyeable.Count > 0, $"'{nick}' wears nothing that can be dyed");
            ctx.Assert(dyeable.All(a => a.DrawColor.IndistinguishableFrom(expected.color)),
                $"everything dyeable '{nick}' wears should be {expected.defName}: {string.Join(", ", dyeable.Select(a => a.LabelShort + " " + a.DrawColor))}");
            if (ModsConfig.IdeologyActive)
                ctx.Assert(pawn.story?.favoriteColor == expected, $"'{nick}' should have {expected.defName} as their favorite color, not {pawn.story?.favoriteColor?.defName ?? "none"}");
        }

        // ---- Reward choices ----

        [Then("the reward choice for {string} offers {string}", TimeoutSeconds = 15f)]
        public async Task ChoiceOffers(PickleContext ctx, string viewer, string option)
        {
            await WaitForChoice(ctx, viewer);
            ctx.Assert(OpenChoice().Choices.Any(o => TwitchRewards.Label(o) == option),
                $"the reward choice for '{viewer}' should offer '{option}'; it offers: {ChoiceLabels()}");
        }

        [Then("the reward choice for {string} has {int} option(s)", TimeoutSeconds = 15f)]
        public async Task ChoiceCount(PickleContext ctx, string viewer, int count)
        {
            await WaitForChoice(ctx, viewer);
            ctx.Assert(OpenChoice().Choices.Count == count, $"the reward choice for '{viewer}' should have {count} option(s); it offers: {ChoiceLabels()}");
        }

        /// <summary>When every preset would give more of a kind than its limit, the player sets the amounts.</summary>
        [Then("the reward choice for {string} is allocated by hand", TimeoutSeconds = 15f)]
        public async Task ChoiceManual(PickleContext ctx, string viewer)
        {
            await WaitForChoice(ctx, viewer);
            ctx.Assert(OpenChoice().Manual, $"the reward choice for '{viewer}' should be allocated by hand; it offers presets: {ChoiceLabels()}");
        }

        /// <summary>Picks a preset in the open popup, as clicking its button does. Waits for one, since the next of
        /// several waiting choices opens a frame after the last is answered.</summary>
        [When("I choose the reward {string}", TimeoutSeconds = 15f)]
        public async Task Choose(PickleContext ctx, string option)
        {
            await ctx.AssertEventually(() => OpenChoice() != null, () => $"a reward choice should be open; {RewardState()}", 12f);
            Dialog_ChooseReward dialog = OpenChoice();
            Dictionary<RewardKind, int> picked = dialog.Choices.FirstOrDefault(o => TwitchRewards.Label(o) == option);
            ctx.Require(picked != null, $"the reward choice doesn't offer '{option}'; it offers: {ChoiceLabels()}");
            dialog.Choose(picked);
        }

        /// <summary>The open popup plus those waiting behind it (one is shown at a time).</summary>
        [Then("there are {int} reward choices to make", TimeoutSeconds = 15f)]
        public Task ChoicesToMake(PickleContext ctx, int count) =>
            ctx.AssertEventually(() => (OpenChoice() != null ? 1 : 0) + TwitchRewards.PendingChoiceCount + TwitchRewards.AwaitingChat.Count == count,
                () => $"there should be {count} reward choices to make; {RewardState()}", 12f);

        [Then("no reward choice opens", TimeoutSeconds = 15f)]
        public async Task NoChoice(PickleContext ctx)
        {
            await WaitForGifts(ctx);
            ctx.Assert(OpenChoice() == null && TwitchRewards.PendingChoiceCount == 0 && TwitchRewards.AwaitingChat.Count == 0,
                $"no reward choice should open; {RewardState()}");
        }

        private async Task WaitForChoice(PickleContext ctx, string viewer) =>
            await ctx.AssertEventually(() => OpenChoice()?.Event.name == viewer,
                () => $"a reward choice for '{viewer}' should be open; {RewardState()}", 12f);

        private static Dialog_ChooseReward OpenChoice() => Find.WindowStack.WindowOfType<Dialog_ChooseReward>();

        private static string ChoiceLabels()
        {
            Dialog_ChooseReward dialog = OpenChoice();
            return dialog == null ? "(no choice open)" : string.Join(" | ", dialog.Choices.Select(TwitchRewards.Label));
        }

        // ---- The event log ----

        /// <summary>The delivery line, "Twitch reward from {viewer} (...): {reward}".</summary>
        [Then("{string} was rewarded with {string}", TimeoutSeconds = 15f)]
        public Task Rewarded(PickleContext ctx, string viewer, string reward) =>
            ctx.AssertEventually(() => NewLog().Any(l => l.StartsWith($"Twitch reward from {viewer} (") && l.EndsWith("): " + reward)),
                () => $"'{viewer}' should have been rewarded with '{reward}'; {RewardState()}", 12f);

        [Then("the event log says {string}", TimeoutSeconds = 15f)]
        public Task LogSays(PickleContext ctx, string text) =>
            ctx.AssertEventually(() => NewLog().Any(l => l.Contains(text)), () => $"the event log should say '{text}'; {RewardState()}", 12f);

        /// <summary>Lines written since the scenario began, text only.</summary>
        private List<string> NewLog() => LogLines().Skip(logStart).Select(l => l.Split('\t').ElementAtOrDefault(1) ?? l).ToList();

        private static List<string> LogLines()
        {
            try
            {
                return File.Exists(TwitchEventLog.FilePath) ? File.ReadAllLines(TwitchEventLog.FilePath).ToList() : new List<string>();
            }
            catch (IOException)
            {
                return new List<string>();
            }
        }

        // ---- Choosing in chat (the simulated connection is a bot account, "testbot") ----

        /// <summary>A reply to the bot's message: Twitch puts "@testbot" in front, and the parent's login in a tag.</summary>
        [When("{string} replies to the bot with {string}")]
        public async Task RepliesToBot(PickleContext ctx, string viewer, string text)
        {
            string bot = TwitchChat.BotLogin;
            Inject(ctx, viewer, false, "@" + bot + " " + text, ("reply-parent-user-login", bot));
            await ctx.WaitFrames(2);
        }

        [When("{string} says {string} in chat")]
        public async Task Says(PickleContext ctx, string viewer, string text)
        {
            Inject(ctx, viewer, false, text);
            await ctx.WaitFrames(2);
        }

        [Then("the bot asked {string} to choose: {string}", TimeoutSeconds = 15f)]
        public Task BotAsked(PickleContext ctx, string viewer, string options) =>
            ctx.AssertEventually(() => PromptsTo(viewer).Any(m => m.EndsWith(" " + options)),
                () => $"the bot should have asked '{viewer}' to choose '{options}'; it sent: {SentToChat()}", 12f);

        [Given("viewers have {int} seconds to choose in chat")]
        public void ChatAnswerTime(PickleContext ctx, int seconds) => Settings.chatAnswerSeconds = seconds;

        [Given("a viewer who doesn't answer in chat gets a random reward")]
        public void RandomIfNoAnswer(PickleContext ctx) => TwitchRewardsMod.Settings.randomIfNoChatAnswer = true;

        /// <summary>Asked in chat, with no popup yet.</summary>
        [Then("the reward choice for {string} is waiting for chat", TimeoutSeconds = 15f)]
        public Task WaitingForChat(PickleContext ctx, string viewer) =>
            ctx.AssertEventually(() => OpenChoice() == null
                    && TwitchRewards.AwaitingChat.Any(c => string.Equals(c.ev.name, viewer, StringComparison.OrdinalIgnoreCase)),
                () => $"the reward choice for '{viewer}' should be waiting for chat, with no popup; {RewardState()}", 12f);

        [Then("the choosing-in-chat panel lists {string}", TimeoutSeconds = 15f)]
        public Task PanelLists(PickleContext ctx, string viewers)
        {
            string[] names = viewers.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToArray();
            return ctx.AssertEventually(() => Find.WindowStack.IsOpen<Window_AwaitingChat>()
                    && TwitchRewards.AwaitingChat.Select(c => c.ev.name).OrderBy(n => n).SequenceEqual(names.OrderBy(n => n)),
                () => $"the choosing-in-chat panel should list {viewers}; open: {Find.WindowStack.IsOpen<Window_AwaitingChat>()}, " +
                      $"waiting: {string.Join(", ", TwitchRewards.AwaitingChat.Select(c => c.ev.name))}", 12f);
        }

        [Then("the choosing-in-chat panel is closed", TimeoutSeconds = 15f)]
        public Task PanelClosed(PickleContext ctx) =>
            ctx.AssertEventually(() => !Find.WindowStack.IsOpen<Window_AwaitingChat>(),
                () => "the choosing-in-chat panel should have closed", 12f);

        [Then("every reward kind has an icon")]
        public void EveryKindHasAnIcon(PickleContext ctx)
        {
            var missing = TwitchRewards.Kinds.Where(k => RewardIcons.For(k) == null).ToList();
            ctx.Assert(missing.Count == 0, "these reward kinds have no icon (the texture didn't load): " + string.Join(", ", missing));
        }

        [Then("the bot didn't ask {string} to choose")]
        public void BotDidNotAsk(PickleContext ctx, string viewer) =>
            ctx.Assert(!PromptsTo(viewer).Any(), $"the bot shouldn't have asked '{viewer}' to choose; it sent: {SentToChat()}");

        private static IEnumerable<string> PromptsTo(string viewer) =>
            TwitchChatTesting.Sent.Where(m => m.StartsWith("@" + viewer.ToLowerInvariant() + " ") && m.Contains(" A: "));

        private static string SentToChat() =>
            TwitchChatTesting.Sent.Count == 0 ? "nothing" : string.Join(" | ", TwitchChatTesting.Sent);

        // ---- The spawn point and the mass spawn ----

        [Given("a Twitch spawn point is built")]
        public void BuildSpawnPoint(PickleContext ctx)
        {
            Map map = Find.CurrentMap;
            ctx.Require(map != null && map.IsPlayerHome, "the current map should be the colony");
            ctx.Require(CellFinder.TryFindRandomCellNear(map.Center, map, 25,
                c => c.Standable(map) && !c.Fogged(map) && c.GetFirstBuilding(map) == null && c.DistanceTo(DropCellFinder.TradeDropSpot(map)) > 20f, out IntVec3 cell),
                "no open ground for the spawn point away from the drop spot");
            Thing spot = ThingMaker.MakeThing(TwitchRewardsDefOf.TwitchColonists_TwitchSpawnPoint);
            spot.SetFactionDirect(Faction.OfPlayer);
            spawnPoint = GenSpawn.Spawn(spot, cell, map);
        }

        [Then("the colonist {string} lands at the spawn point", TimeoutSeconds = LandSeconds + 5f)]
        public async Task LandsAtSpawnPoint(PickleContext ctx, string nick)
        {
            ctx.Require(spawnPoint != null, "build a Twitch spawn point first");
            await ctx.AssertEventually(() => WithNick(nick) is Pawn p && p.Spawned,
                () => $"'{nick}' should have landed; colonists: {Nicknames()}", LandSeconds);
            Pawn pawn = WithNick(nick);
            float distance = pawn.Position.DistanceTo(spawnPoint.Position);
            ctx.Assert(pawn.Map == spawnPoint.Map && distance <= 12f, $"'{nick}' should land near the spawn point, not {distance:0} cells away");
        }

        /// <summary>The dev-mode mass spawn, placed at the map's center, without drop pods.</summary>
        [When("I mass spawn {int} colonist(s) nicknamed {string}")]
        public void MassSpawn(PickleContext ctx, int count, string nick)
        {
            Map map = Find.CurrentMap;
            ctx.Require(map != null, "no map: load a save first");
            MassColonistsDebugActions.Spawn(new SpawnOptions { count = count, nick = nick, numbered = true }, map.Center, map);
        }

        // ---- Finding colonists ----

        /// <summary>The player's living humanlike pawns on every map, including those still inside drop pods.</summary>
        private static List<Pawn> Colonists()
        {
            var all = new List<Pawn>();
            var found = new List<Pawn>();
            foreach (Map map in Find.Maps)
            {
                ThingOwnerUtility.GetAllThingsRecursively(map, ThingRequest.ForGroup(ThingRequestGroup.Pawn), found);
                all.AddRange(found);
            }
            return all.Where(p => p.Faction == Faction.OfPlayer && p.RaceProps.Humanlike && !p.Dead).Distinct().ToList();
        }

        private List<Pawn> NewColonists() => Colonists().Where(p => !colonistsBefore.Contains(p.thingIDNumber)).ToList();

        private static string Nick(Pawn pawn) => (pawn.Name as NameTriple)?.Nick;

        private static Pawn WithNick(string nick) => Colonists().FirstOrDefault(p => Nick(p) == nick);

        private static string Nicknames() => NicknamesOf(Colonists());

        private static string NicknamesOf(IEnumerable<Pawn> pawns)
        {
            string names = string.Join(", ", pawns.Select(p => Nick(p) ?? p.LabelShort));
            return names.Length == 0 ? "(none)" : names;
        }

        private string RewardState()
        {
            List<string> log = NewLog();
            return $"choice open: {ChoiceLabels()}, choices waiting: {TwitchRewards.PendingChoiceCount}, waiting for chat: {TwitchRewards.AwaitingChat.Count}, " +
                   $"event log: {(log.Count == 0 ? "(nothing)" : string.Join(" | ", log))}";
        }

        [PickleStateDump]
        public string State() => Current.Game == null ? "no game" : $"colonists: {Nicknames()}\n{RewardState()}";
    }
}
