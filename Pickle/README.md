# In-game tests (Pickle)

Scenarios in `Features/` play Twitch rewards (subs, gifts, cheers, reward choices, the spawn point) and the dev-mode
mass spawn against a running game, using the [Pickle](https://github.com/RimWorks/Rimworld-Pickle) mod. Chat goes
through Twitch Connector's simulated connection (`TwitchChatTesting`), so nothing reaches Twitch and no login is
needed. The unit tests in `../Tests` cover the logic that doesn't need a game.

## Setup

1. Subscribe to Pickle and RimLogging on the Workshop. Enable them with Harmony, Twitch Connector and this mod, and
   turn on dev mode. Disable Twitch Colonist Name Giveaway for the run: it would start a giveaway for every
   colonist that arrives.
2. Build the steps: `dotnet build Source/Steps -c Release` (writes `Pickle/Assemblies/TwitchColonists.Steps.dll`).
   Its Pickle reference is version 7: keep it in step with the installed Pickle's major version.
3. The game must load this mod and a Twitch Connector built with `TwitchChatTesting`.
4. Record the fixture once. A fixture is the saved game every scenario starts from
   (`Given the save "twitch-colonists-colony" is loaded`):
   1. Untick Connect in Twitch Connector's settings, so no real subs arrive while you set it up.
   2. Start a small, ordinary colony and unpause for a moment once you're on the map. Don't build a Twitch spawn
      point: one scenario checks what happens without one.
   3. Open Pickle's runner from the debug actions menu, choose **Save fixture**, pick this mod and name it
      `twitch-colonists-colony`.
   4. Pickle writes it into the copy of the mod the game loaded (your game's `Mods` folder, not this repo):
      `Mods/<this mod's folder>/Pickle/Fixtures/twitch-colonists-colony.rws`. If that folder isn't writable it uses
      `PickleFixtures/` in the RimWorld save data folder and logs where. Copy the file into this repo's
      `Pickle/Fixtures/` and commit it.

   Re-record it if a game or mod update stops the old save loading.

## Running

- In game: the Pickle runner in the debug actions menu.
- Unattended: start RimWorld with `-pickle-run="Twitch Colonists"`; reports go to `-pickle-report-dir`.

Each scenario starts with the default reward settings (1 point per sub, 500 bits per point, colonists at 1 point and
supply crates at 5) and the reward popup not pausing the game; your own settings are put back afterwards. Gift and
cheer scenarios wait out the real 5-second quiet time before a gift is counted, so they take about 6 seconds each.
Delivered rewards are checked through the event log (`TwitchColonists.log`), so the suite adds lines to it.
