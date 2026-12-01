# Twitch Colonists

A RimWorld mod: spawn any number of baseliner colonists at once, all with the nickname you choose, and reward Twitch subs with colonists and supplies.

Forked from [mazza-rc/rimworld-mass-colonists-with-rename](https://github.com/mazza-rc/rimworld-mass-colonists-with-rename), which provides the mass spawn dialog. This fork adds the Twitch rewards and the spawn point.

Enable dev mode, open the debug actions menu, and under **Pawns** choose **Mass spawn colonists...**. Pick:

- **How many** (1–500)
- **Nickname** (optional), with an option to number them: Grunt1, Grunt2, ... Numbering continues from your colony's highest existing number.
- **When attacked**: leave default, attack, flee or ignore
- **Allow self-tending** (applied to colonists who can do doctor work)
- **Arrive by drop pod** (up to 50 colonists; larger batches always appear directly)

Then click on the map where they should appear.

## Twitch sub rewards

Subs on your Twitch channel can bring in colonists and supplies. In **Options → Mod settings → Twitch Colonists**, tick **Connect to Twitch chat** and enter your channel name. The connection is anonymous and read-only: no login or token needed. The status line shows whether it's connected. In game, while the connection is enabled, a line under the date and season shows the channel in green when connected, yellow while connecting and red when it's down; hover it for details. If an established connection drops, you get a red letter (subs made while it's down aren't rewarded); it reconnects by itself and a message tells you when it's back.

Each sub is worth points by tier: Tier 1 and Prime are worth 1, Tier 2 is worth 2, Tier 3 is worth 5. Continuing a gifted sub counts as 1. Rewards are set as tiers ("every N points given at once earn one X"). The default:

- **1 point** (e.g. a new sub, resub, Prime, gifted sub continued, or a single Tier 1 gift sub): one colonist nicknamed after the subscriber or gifter.
- **5 points**: one supply crate, a drop pod with a random trader's stock, generated like dev mode's **Spawn thing set → TraderStock**, including any slaves or animals the trader carries.

When several tiers fit, a popup lets you choose. With the defaults, a gift of 5 Tier 1 subs (or one Tier 3 sub) offers "1 supply crate" or "5 colonists"; 7 points offer "1 supply crate + 2 colonists" or "7 colonists". Colonists are nicknamed after the subscriber or gifter. A single colonist gets the plain name (Alice) if no colonist has it yet; otherwise colonists are numbered after the highest existing one (Alice2, Alice3, ...), so someone who subs again months later still gets a unique colonist. Matching ignores upper/lower case. Colonists from anonymous gifts keep their normal generated names. The popup and the delivery message show both the subs and the points, e.g. "3 subs, worth 6 points". The popup pauses the game unless you turn that off in the settings. To skip a reward, hold the popup's dismiss button for 3 seconds.

Twitch colonists arrive with gear that fits the colony. Research sets the ceiling (tribal, industrial, or spacer gear once you've researched spacer tech), and within that the gear is matched to the median of what your colonists already wear and carry. Colony wealth isn't used. They also get a weapon unless you turn off **Twitch colonists arrive armed** in the settings; colonists incapable of violence never do.

If the subscriber or gifter has a name colour set in chat, it's matched to the closest game colour. That becomes their colonists' favourite colour (with Ideology) and their starting clothes are dyed in it.

Gift subs are rewarded once the gifter has gone quiet for 5 seconds, and everything they gave in that burst counts as one gift. Twitch doesn't send a multi-sub gift's announcement and individual gifts in a fixed order, so this waits for all of them.

Build a **Twitch spawn point** (Architect → Misc) to choose where rewards arrive; colonists and supply crates come down in drop pods next to it (a reward of more than 50 colonists appears directly instead). Without one, they land at the colony's drop spot.

Every reward popup, delivery, dismissal and connection warning is also written with a timestamp to `TwitchColonists.log` in RimWorld's save data folder (the one holding `Config` and `Saves`), for checking later what happened. It rolls over to `TwitchColonists.log.old` at 1 MB. **View event log** in the mod settings shows the newest 500 entries; each received sub event has a **Re-trigger** button (with a confirmation) that handles it again as if it had just arrived, for when a reward was missed or dismissed by mistake.

To test without Twitch, use dev mode's debug action **Pawns → Simulate Twitch subs...**.

- Supports RimWorld 1.6 and 1.7
- Requires [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) (used for the status line under the date); safe to add to existing saves. Removing it from a save logs a one-time warning and deletes any placed Twitch spawn points
- Works alongside [Mass Rename](https://github.com/mazza-rc/rimworld-mass-rename)
- Original mod on the Steam Workshop: https://steamcommunity.com/sharedfiles/filedetails/?id=3848562800

## Installing from GitHub

Download or clone this repo into your RimWorld `Mods` folder. The compiled DLL is included, so no build is needed.

## Building

Targets .NET Framework 4.7.2 and references the game's own assemblies, plus Harmony from NuGet (compile-time only; the Harmony mod provides it in game). From `Source/`:

```
dotnet build -c Release -p:RimWorldManaged=<RimWorld>/RimWorldLinux_Data/Managed
```

Use `RimWorldWin64_Data/Managed` on Windows or `RimWorldMac.app/Contents/Resources/Data/Managed` on macOS. The DLL is written to `1.6/Assemblies/`, which `loadFolders.xml` loads for both 1.6 and 1.7.

## Forking

Delete `About/PublishedFileId.txt` and change `packageId` in `About/About.xml` before uploading your own version to the Steam Workshop; otherwise the upload will try to update the original item.

## License

MIT, see [LICENSE](LICENSE).
