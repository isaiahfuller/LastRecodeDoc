# Cheat table features for LastRecodeDoc

LastRecodeDoc currently logs **net item and equipment gains in Volume 1**. The closest extensions are equipment ability tracking, mission summaries and side-campaign milestones. All three can use read-only snapshots without running Cheat Engine or changing gameplay.

This inventory covers the static entries and the records created by the four `VolN Script` Lua scripts in `.hack G.U. Last Recode v5.6.CT`. The volume numbers below are **1** Rebirth, **2** Reminisce, **3** Redemption and **4** Reconnection. Coverage means the table defines the feature, not that it has been verified in-game or implemented in the mod. Slot counts come from the scripts' loop bounds.

## Inventory and progression

| Table feature | Volumes | Possible Reloaded-II use |
| --- | --- | --- |
| Items: type, count and position (90 slots) | 1–4 | Log quantity changes by ID. Ignore slot moves so sorting the bag does not look like an acquisition. |
| Equipment: ID and three ability slots (90 records) | 1–4 | Show abilities on acquired gear or report changes separately from acquisitions. |
| Equipment: Alchemy Lv | 2–4 | Track upgrades independently of equipment counts. |
| Key Items: type and count | 2: 50 slots; 3–4: 100 slots | Track first ownership after validating the IDs and empty-slot rules for each volume. |
| Skills: type (30 slots) | 2–4 | Compare skill lists and report additions. Verify whether the list represents learned or equipped skills first. |
| Characters: level, EXP and money | 1–4 | Report level-ups, experience gains and currency changes. Check whether money is shared before totaling it. |
| WP and Chim | 1–4 | Track resource balances and changes. |
| Book: Points Per and Value | 1–4 | Display progress for mapped objectives. The scripts do not supply a counter for every book entry. |
| Cards: named byte records | 1 | Inspect changes by card name. Confirm the byte semantics before treating them as ownership or linking them to greeting cards. |

**Already implemented:** [VolumeOneInventory.cs](../VolumeOneInventory.cs) counts items by ID and equipment by class and ID. It ignores positions and abilities. [Mod.cs](../Mod.cs) establishes a baseline on start or inventory pointer change, then logs only positive differences. A transfer into the bag can look like a reward, and an item gained and spent between polls can be missed. A gain alone does not identify a chest, quest or other reward source.

**Volume 1 gap:** The active script does not enumerate key-item slots. The old pointer entry does not establish the array length. Do not reuse the later volumes' limits for Rebirth.

## Missions and side campaigns

| Table feature | Volumes | What the mod could report |
| --- | --- | --- |
| Mission Battles, Surprise Battles, Destroyed Objects and Chim Acquired | 1–4 | A running summary of encounters, object breaks and Chim collected. |
| Mission Open Chests, Enemies Defeated and Play Time | 1–3 | Additional mission totals. A chest count does not identify which chest was opened. |
| Bikman Flyer | 1–3 | Flyer total and distribution milestones. |
| Chase Bounty | 1–3 | Bounty count and changes to the Black List. |
| Chim Kicker | 1–3 | Chim Chim, Rare Chim Chim, King Chim Chim, Chim Assassin and Chim's Crown progress. |
| Lucky Animal | 1–3 | Progress by animal rather than just a combined total. |
| Stray Mecha Grunty | 1–3 | Rescues in fields and dungeons separately. |
| Highway Master | 2–3 | Bike runs and collected Chim. |

Treat mission counters as session data until their reset behavior is known. Compare snapshots before and after a mission, a retry and a save load. A reset should establish a new baseline rather than trigger a milestone.

## Combat and Avatar battles

| Readable feature | Volumes | Possible Reloaded-II use |
| --- | --- | --- |
| Characters: current and maximum HP/SP | 1–4 | Party status and low-resource warnings. |
| Physical and magical attack/defense; Fire, Water, Wind, Earth, Light and Dark | 1–4 | Stat comparisons before and after equipment changes. |
| Skill Timer, Skill Timer Start and Moral Bar | 1–4 | Cooldown and battle gauge indicators. |
| Avatar / AIDA: Skeith HP and Enemy HP | 1–4 | Avatar battle health display. Rebirth also exposes these through its Lua script; avoid duplicate readings. |

### Gameplay changes, not read-only tracking

These features would change game behavior. They are not part of the current logger. The Lua freezes repeatedly write values, while the standalone Auto Assembler entries modify running code. Porting the latter would require a separate patch or hook implementation, not just another field in the inventory reader.

| Table control | Volumes | Effect |
| --- | --- | --- |
| Freeze HP / Freeze SP | 1–4 | Replenish character health or skill points. The Volume 1 HP toggle also writes Skeith's health. |
| Freeze Skill Timer | 1–4 | Repeatedly clear the skill timer. |
| Freeze Moral Bar | 1–4 | Hold the battle gauge at 100. |
| Instant Rengeki | 1–3 | Make Rengeki available immediately. |
| Instant Skill Cooldown | 3 | Separate cooldown patch, distinct from the Lua timer freeze. |
| Freeze Trap Chest/Door Timer | 1–4 | Stop the timed trap countdown. |
| Freeze Bike Timer | 2–3 | Stop the bike timer. |

## Altimit Mine OS and collections

| Table feature | Volumes | Possible Reloaded-II use |
| --- | --- | --- |
| Accessories: BGM and Background | 1–4 | Track music and wallpaper unlocks. |
| Movie Player | 1–4 | Report movie availability by source volume. Later volumes also list earlier volumes' movies. |
| Personal Information | 1–4 | Track character profile changes using each volume's roster. These entries are not evidence of affection values. |
| Greeting Cards | 1–3 | Track changes by card. |
| Crimson VS | 2–3 | Track Unit Cards and General Cards, including the additional Volume 3 sets. |

For grouped collection values, compare saves that differ by one known unlock to identify what each bit or value means. Do not assume a numeric increase equals the number of new collectibles.

## Entries outside the active volume sections

- **`<< Outdated >>`** contains item, equipment and key-item pointers for Volumes 1–2, affection pointers for Volumes 1–3, and Volume 3 entries for `Battle Awakening Cost 0`, `Moral Bar` and an unidentified affection value. These are historical leads, not confirmed alternatives to the active scripts.
- **`>> Working zone <<`** lists Volume 1's `Save slot`, `array locations and ?`, `Clear data ?` and `Number of "A" Rank`. Save identification could help distinguish a load from a gain, but the table does not establish reliable load detection. The Volume 4 group is empty.

## Suggested implementation order

1. **Extend the Volume 1 equipment decoder.** Use the existing 16-byte records to read ability IDs. Add [synthetic tests](../tests/VolumeOneInventory.Tests/Program.cs) for duplicate gear, sorting and ability-only changes. Keep the existing acquisition totals unchanged.
2. **Add one progress tracker at a time.** Start with a visible total such as Bikman flyers. Verify a known increment, a reload and a fresh F8 start before emitting milestones. Keep the [current manual stop/start procedure](../README.md) across saves and volumes.
3. **Validate each additional volume separately.** Use [VolumeOneMemory.cs](../VolumeOneMemory.cs) as a reference for guarded reads, not a universal layout. Check module signatures, field widths, slot limits and names against the target volume. For example, the Volume 4 script assigns Water and Wind the same offset; verify both before displaying them as independent stats.
