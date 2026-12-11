# Twitch Colonists

Subs on your Twitch channel can bring in colonists and supplies. Chat comes through the [Twitch Connector](../rimworld-twitch-connector) mod (required): in **Options → Mod settings → Twitch Connector**, tick **Connect to Twitch chat** and enter your channel name. Its **Read-only** mode is all this mod needs: no login or token. **Twitch Colonists**' own settings show the connection status. In game, Twitch Connector's line under the date and season shows the channel in green when connected, yellow while connecting and red when it's down; hover it for details. If an established connection drops, you get a red letter (subs made while it's down aren't rewarded); it reconnects by itself and a message tells you when it's back.

Each sub is worth points by tier: Tier 1 and Prime are worth the **Points per sub** setting (1 by default), Tier 2 twice that and Tier 3 five times. Continuing a gifted sub counts as Tier 1. Bits count too: by default every 500 bits is worth 1 point, credited to the cheerer. In the settings, **Bits count toward rewards** turns this off and **Bits per point** changes the rate. Each viewer's cheers add up, so two 300-bit cheers make a point with 100 bits left over toward the next. The running totals are kept in memory and reset when the game closes. Anonymous cheers share one total and work like anonymous gifts. Every cheer is written to the event log with the viewer's banked total. Rewards are set as tiers ("every N points given at once earn one X"). The default:

- **1 point** (e.g. a new sub, resub, Prime, gifted sub continued, or a single Tier 1 gift sub): one colonist nicknamed after the subscriber or gifter.
- **5 points**: one supply crate, a drop pod with a random trader's stock, generated like dev mode's **Spawn thing set → TraderStock**, including any slaves or animals the trader carries.

When several tiers fit, a popup lets you choose. With the defaults, a gift of 5 Tier 1 subs (or one Tier 3 sub) offers "1 supply crate" or "5 colonists"; 7 points offer "1 supply crate + 2 colonists" or "7 colonists"; 10 points offer "2 supply crates", "1 supply crate + 5 colonists" or "10 colonists". Every mix that spends the points is offered. Each tier has its own limit (**Most**, next to the tier; 0 = no limit; new tiers start at 10 colonists, 5 supply crates or 2 raids). When there would be more than 6 buttons, or a mix gives more of a tier than its limit, the popup lets you set the amounts by hand instead. Colonists are nicknamed after the subscriber or gifter. A single colonist gets the plain name (Alice) if no colonist has it yet; otherwise colonists are numbered after the highest existing one (Alice2, Alice3, ...), so someone who subs again months later still gets a unique colonist. Matching ignores upper/lower case. Colonists from anonymous gifts keep their normal generated names. The popup and the delivery message show both the subs and the points, e.g. "3 subs, worth 6 points". The popup pauses the game unless you turn that off in the settings. Each option is a button with its rewards in words, e.g. "1x supply crate + 5x colonist". While a viewer is choosing in chat, the "Choosing in chat" panel shows their options as icons with counts (a colonist, a drop pod for a supply crate, the attack icon for a raid). To skip a reward, hold the popup's dismiss button for 3 seconds.

If Twitch Connector is logged in with a bot account, the viewer can choose too (turn off **Let viewers choose their own reward in chat** in the settings to always choose yourself). The popup's buttons get letters (A, B, C, ...; written "B:" rather than "B)", which Twitch turns into an emote) and the bot posts the options in chat, e.g. "@kim thanks for 10 subs, worth 10 points! Choose your reward: reply to this message, or mention @yourbot, with just the letter. A: 2x supply crate, B: 1x supply crate + 5x colonist, C: 10x colonist". The viewer gets 2 minutes to answer before the popup appears (**Time to choose in chat**, in seconds, in the settings) (a message tells you they're choosing). When that viewer replies to the bot, or mentions it, with just one of the letters, that reward is delivered. If they don't answer in time, the popup comes up as usual (they can still answer while it's open), or, if you set **If the viewer doesn't choose in time** to **Pick one at random**, a random option is delivered and the bot tells them which. Anonymous gifts, choices with more than 3 options, and choices set by hand (too many options, or over a limit) aren't asked in chat: the popup comes up straight away.

Twitch colonists arrive with gear that fits the colony (turn off **Fit Twitch colonists' gear to the colony** in the settings for the basic gear any new colonist gets, unarmed). Research sets the ceiling (tribal, industrial, or spacer gear once you've researched spacer tech), and within that the gear is matched to the median of what your colonists already wear and carry. Colony wealth isn't used. The **gear value** slider in the settings (25%–300%, default 100%) aims higher or lower than your colonists' gear. They also get a weapon unless you turn off **Twitch colonists arrive armed** in the settings; colonists incapable of violence never do.

If the subscriber or gifter has a name colour set in chat, it's matched to the closest game colour. That becomes their colonists' favourite colour (with Ideology) and their starting clothes are dyed in it.

Gift subs are rewarded once the gifter has gone quiet for 5 seconds, and everything they gave in that burst counts as one gift. Twitch doesn't send a multi-sub gift's announcement and individual gifts in a fixed order, so this waits for all of them.

Build a **Twitch spawn point** (Architect → Misc) to choose where rewards arrive; colonists and supply crates come down in drop pods next to it (a reward of more than 50 colonists appears directly instead). Without one, they land at the colony's drop spot.

Every reward popup, delivery, dismissal and connection warning is also written with a timestamp to `TwitchColonists.log` in RimWorld's save data folder (the one holding `Config` and `Saves`), for checking later what happened. It rolls over to `TwitchColonists.log.old` at 1 MB. **View event log** in the mod settings shows the newest 500 entries; each received sub event has a **Re-trigger** button (with a confirmation) that handles it again as if it had just arrived, and each reward choice has a **Re-prompt** button that shows that choice popup again, for when a reward was missed or dismissed by mistake.

To test without Twitch, use dev mode's debug action **Pawns → Simulate Twitch subs...**.

- **Colonist xenotypes** (mod settings): **Only baseliners** (default) or **Any xenotype**, a random xenotype per colonist (baseliners most common, highmates and sanguophages rare). Applies to Twitch rewards and the mass spawn dialog; needs Biotech for anything but baseliners
- Supports RimWorld 1.6 and 1.7
- Requires [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) and Twitch Connector; safe to add to existing saves. Removing it from a save logs a one-time warning and deletes any placed Twitch spawn points
- Works alongside [Mass Rename](https://github.com/mazza-rc/rimworld-mass-rename)
- Original mod on the Steam Workshop: https://steamcommunity.com/sharedfiles/filedetails/?id=3848562800

## Building

Targets .NET Framework 4.7.2 and references RimWorld's own DLLs. Tell the build where your RimWorld `Managed` folder is, in one of these ways:

1. Copy `Source/RimWorldPath.props.example` to `Source/RimWorldPath.props` and set the path in it. That file isn't committed, so each machine keeps its own.
2. Set the `RIMWORLD_MANAGED` environment variable, or pass `-p:RimWorldManaged=<path>` to `dotnet build`.
3. Do nothing, if RimWorld is in the default Steam location on Windows, Linux or macOS.

It also references Twitch Connector's DLL: build that mod first (clone it next to this repo as `rimworld-twitch-connector`, then `dotnet build -c Release` in its `Source/`), or pass `-p:TwitchConnectorAssemblies=<its 1.6/Assemblies folder>`.

Then run `dotnet build -c Release` from `Source/`. The DLL is written to `1.6/Assemblies/`.

## Tests

- Unit tests (sub parsing, gift grouping, cheer banking, reward options and limits, nickname numbering, the event log format): `dotnet test Tests` from the repo root. They load RimWorld's DLLs from the same path as the build.
- In-game tests with the Pickle mod (subs, gifts, cheers, reward choices, the spawn point, the mass spawn): see [Pickle/README.md](Pickle/README.md).

## License

MIT, see [LICENSE](LICENSE).
