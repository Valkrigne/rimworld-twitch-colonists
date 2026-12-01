# Twitch Colonists

A RimWorld mod: spawn any number of baseliner colonists at once, all with the nickname you choose, and reward Twitch subs with colonists and supplies.

Forked from [mazza-rc/rimworld-mass-colonists-with-rename](https://github.com/mazza-rc/rimworld-mass-colonists-with-rename), which provides the mass spawn dialog. This fork adds the Twitch rewards and the spawn point.

Enable dev mode, open the debug actions menu, and under **Pawns** choose **Mass spawn colonists...**. Pick:

- **How many** (1–500)
- **Nickname** (optional), with an option to number them: Grunt1, Grunt2, ... Numbering continues from your colony's highest existing number.
- **When attacked**: leave default, attack, flee or ignore
- **Allow self-tending** (applied to colonists who can do doctor work)

Then click on the map where they should appear.

## Twitch sub rewards

Subs on your Twitch channel can bring in colonists and supplies. In **Options → Mod settings → Twitch Colonists**, tick **Connect to Twitch chat** and enter your channel name. The connection is anonymous and read-only: no login or token needed. The status line shows whether it's connected.

Rewards are set as tiers ("every N subs given at once earn one X"). The default:

- **1 sub** (new sub, resub, Prime, gifted sub continued, or a single gift sub): one colonist nicknamed after the subscriber or gifter.
- **5 subs**: one supply crate, a drop pod with a random orbital trader's stock (items only).

When several tiers fit, a popup lets you choose. With the defaults, a 5-sub gift offers "1 supply crate" or "5 colonists"; a 7-sub gift offers "1 supply crate + 2 colonists" or "7 colonists". Colonists from one gift are numbered after the gifter (Alice1, Alice2, ...), continuing from the highest existing number. Colonists from anonymous gifts keep their normal generated names. The popup pauses the game unless you turn that off in the settings.

If the subscriber or gifter has a name colour set in chat, it's matched to the closest game colour. That becomes their colonists' favourite colour (with Ideology) and their starting clothes are dyed in it.

Gift subs are rewarded once the gifter has gone quiet for 5 seconds, and everything they gave in that burst counts as one gift. Twitch doesn't send a multi-sub gift's announcement and individual gifts in a fixed order, so this waits for all of them.

Build a **Twitch spawn point** (Architect → Misc) to choose where rewards arrive. Without one, they land at the colony's drop spot.

To test without Twitch, use dev mode's debug action **Pawns → Simulate Twitch subs...**.

- Supports RimWorld 1.6 and 1.7
- No Harmony required; safe to add to existing saves. Removing it from a save logs a one-time warning and deletes any placed Twitch spawn points
- Works alongside [Mass Rename](https://github.com/mazza-rc/rimworld-mass-rename)
- Original mod on the Steam Workshop: https://steamcommunity.com/sharedfiles/filedetails/?id=3848562800

## Installing from GitHub

Download or clone this repo into your RimWorld `Mods` folder. The compiled DLL is included, so no build is needed.

## Building

Targets .NET Framework 4.7.2 and references the game's own assemblies (no Harmony). From `Source/`:

```
dotnet build -c Release -p:RimWorldManaged=<RimWorld>/RimWorldLinux_Data/Managed
```

Use `RimWorldWin64_Data/Managed` on Windows or `RimWorldMac.app/Contents/Resources/Data/Managed` on macOS. The DLL is written to `1.6/Assemblies/`, which `loadFolders.xml` loads for both 1.6 and 1.7.

## Forking

Delete `About/PublishedFileId.txt` and change `packageId` in `About/About.xml` before uploading your own version to the Steam Workshop; otherwise the upload will try to update the original item.

## License

MIT, see [LICENSE](LICENSE).
