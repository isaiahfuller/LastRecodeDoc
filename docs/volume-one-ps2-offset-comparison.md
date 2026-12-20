# Volume 1: Rebirth — PS2 and Last Recode offset comparison

Several groups of fields retain their order and spacing across versions, but **there is no single PS2-to-PC address conversion**. In-game testing verified the BGM/movies alignment for the story event stack. The other tables compare entries in the source files, not live game measurements.

Sources: the two local RetroAchievements [PS2 code notes for game 19015](https://retroachievements.org/game/19015) HTML exports, `.hack G.U. Last Recode v5.6.CT` (Volume 1 static entries and Lua), and the CT-derived [item names](../VolumeOneNames.cs). See also the [cheat table feature guide](cheat-table-features.md).

## Address notation

- PS2 addresses use RetroAchievements notation, not PC process addresses.
- `S` is the pointer read at `hackGU_vol1.dll + 0xF7BCB0` in the static campaign and OS entries. `S + offset` means dereference the pointer **before** adding the offset.
- `M` is the Lua script's `main2` pointer, resolved by signature in [VolumeOneMemory.cs](../VolumeOneMemory.cs). It is not the first item slot. Compare `S` and `M` in a loaded save before using static offsets with the mod's pointer. This document does not assume they are equal.
- A **delta** is the PS2 note address minus the numeric PC offset, excluding the pointer. It measures alignment within a group, not the runtime address of a PC object. Widths are in bytes, PS2 / PC.

## Main story event stack

**Verified in game: BGM/movies alignment.** The logger reads one byte for the stack selector and one for the current event. It looks up the pair in [StoryEvents.cs](../StoryEvents.cs). This identifies the current scene, not necessarily permanent progress.

| Field          | PS2        | Last Recode   |
| -------------- | ---------- | ------------- |
| Stack selector | `0xA08138` | `S + 0x1C1C8` |
| Current event  | `0xA08148` | `S + 0x1C1D8` |

Both offsets use the BGM/movies delta `0x9EBF70`. The PS2 notes explicitly specify an 8-bit selector and list events by stack. For example, stack `0x00` reaches event `0x08` (Temple PK scene), then stack `0x01` starts with `0x00` (loading) followed by `0x01` (Terror of Death). Polling can miss the brief loading state.

**Historical projection:** The Lucky Animals/Chim Kicker delta `0x9EBD50` predicted `S + 0x1C3E8` and `S + 0x1C3F8`. The story monitor no longer reads these offsets.

## Chaos Gate bookmarks

PC memory tests place the list at `S + 0x1B130`. Read at most 160 eight-byte records (last starts at `S + 0x1B628`, exclusive end `S + 0x1B630`). Each starts with a little-endian 32-bit bookmark ID. Stop at the **first** `0xFFFFFFFF`: the game ignores populated records beyond a gap. Report the remaining four bytes at `+4` as raw little-endian status; the mission and NEW bits are not verified.

Peaceful Leading Freedom is ID `4`. A later capture showed `0x13` in the first slot and `4` at `S + 0x1B138` with status `1`. Insertion can shift existing entries, so compare IDs rather than slot positions. The keyword triple at `S + 0x1B632/34/36` held the earlier destination's word indices `[11, 27, 21]`, not the new bookmark ID.

## Area Words

Individual words are stored as bitflags, separate from inventory items and bookmark records. Each of the three word positions has its own zero-based index. The PS2 notes label the two sets **Unlocked** and **Usable**. Both sets gained the same bits in the PC captures, so we have not verified when their meanings differ. F8 does not monitor individual words.

| State    | Word position | PS2 base   | Last Recode base |
| -------- | ------------- | ---------- | ---------------- |
| Unlocked | First         | `0xA073A0` | `S + 0x1B070`    |
| Unlocked | Second        | `0xA073C0` | `S + 0x1B090`    |
| Unlocked | Third         | `0xA073E0` | `S + 0x1B0B0`    |
| Usable   | First         | `0xA07400` | `S + 0x1B0D0`    |
| Usable   | Second        | `0xA07420` | `S + 0x1B0F0`    |
| Usable   | Third         | `0xA07440` | `S + 0x1B110`    |

All six bases share delta `0x9EC330`. For word index `i`, read the byte at `base + (i >> 3)` and test the mask `1 << (i & 7)`. Bit 0 is the least significant bit. Other words can share the byte, so test the mask rather than comparing the entire byte.

**Observed grant: Δ Peaceful Leading Freedom.** Bookmark ID `4` appeared alongside these changes. The indices are decimal and refer to individual words, not the bookmark ID.

| Word     | Index | Unlocked byte | Usable byte   | Change in both bytes |
| -------- | ----: | ------------- | ------------- | -------------------- |
| Peaceful |    11 | `S + 0x1B071` | `S + 0x1B0D1` | `00 → 08`            |
| Leading  |    27 | `S + 0x1B093` | `S + 0x1B0F3` | `00 → 08`            |
| Freedom  |    21 | `S + 0x1B0B2` | `S + 0x1B112` | `00 → 20`            |

## Side campaigns and resources

| Field                                          | PS2                 | PC (CT)                                                         | Width PS2 / PC |
| ---------------------------------------------- | ------------------- | --------------------------------------------------------------- | -------------- |
| Party Chim                                     | `0xA07640`          | `S + 0x1B6D0` is the projected location; Lua uses `M + 0x1B6D0` | 4 / 2          |
| Mecha Grunty: field rescues                    | `0xA07642`          | `S + 0x1B6D2`                                                   | 2 / 1          |
| Mecha Grunty: dungeon rescues                  | `0xA07644`          | `S + 0x1B6D4`                                                   | 2 / 1          |
| Lucky Animal: Gold Bird through Black Sleipnir | `0xA08C58–0xA08C6C` | `S + 0x1CF08–0x1CF1C`                                           | 1 / 1 each     |
| Chim Chim                                      | `0xA08C6E`          | `S + 0x1CF1E`                                                   | 2 / 2          |
| Rare Chim Chim                                 | `0xA08C70`          | `S + 0x1CF20`                                                   | 2 / 2          |
| King Chim Chim                                 | `0xA08C72`          | `S + 0x1CF22`                                                   | 2 / 4          |
| Chim Assassin                                  | `0xA08C76`          | `S + 0x1CF26`                                                   | 2 / 2          |
| Chim's Crown                                   | `0xA08C78`          | `S + 0x1CF28`                                                   | 2 / 2          |
| Bikman: PS2 turn-ins / PC Total Flyers         | `0xA08C80`          | `S + 0x1CF30`                                                   | 1 / 2          |
| Bikman: recipient flags / PC bulk array        | `0xA08D80–0xA08D91` | `S + 0x1D030–0x1D041`                                           | 18 / 18 total  |
| Chase Bounty: Black List                       | `0xA09486`          | `S + 0x1D18E`                                                   | 1 / 1          |
| Chase Bounty: Number of Bounties               | `0xA09487`          | `S + 0x1D18F`                                                   | 1 / 1          |

- The Grunty fields use delta `0x9EBF70`. The PS2 Party Chim width overlaps the field rescue count; don't infer PC widths from that note.
- Lucky Animal, Chim Kicker and Bikman use `0x9EBD50`. All **21** animal entries line up in order. The CT bulk entry covers only 20 bytes, omitting Black Sleipnir. For Bikman the PS2 notes name 135 recipient bits, not every bit in the 18 bytes. Check one known recipient at a time before transferring bit labels. Compare flyer distribution and reward turn-in separately.
- Chase Bounty uses `0x9EC2F8`, not the Lucky Animal delta. The PS2 notes separately list Grunty turn-ins (`0xA08C7A`), Lucky Data turn-ins (`0xA08C7C`), Chim Data (`0xA08C7E`) and bounty turn-ins (`0xA08C82`). These aren't confirmed PC counters.

## Desktop and greeting cards

| Field                                             | PS2                 | PC (CT)               | Width PS2 / PC               |
| ------------------------------------------------- | ------------------- | --------------------- | ---------------------------- |
| Selected BGM                                      | `0xA07648`          | `S + 0x1B6D8`         | 1 / 1                        |
| BGM list start                                    | `0xA0764A`          | `S + 0x1B6DA`         | 1 per named entry / 29 total |
| Wallpaper: first named PS2 entry / PC array start | `0xA0767E`          | `S + 0x1B70F`         | 1 per named entry / 82 total |
| Movie Player                                      | `0xA0778C–0xA077A8` | `S + 0x1B81C–0x1B838` | 29 / 29 total                |
| Hello!, Food, How Are You?, Motto, Flower Gift    | `0xA03210–0xA03214` | `S + 0x16EE0–0x16EE4` | 1 / 1 each                   |

Selected BGM, the BGM list and movies use delta `0x9EBF70`. The first named wallpaper differs by one byte (`0x9EBF6F`); don't shift the entire list without checking. The CT separately lists current wallpaper at `S + 0x1B70C`. The five greeting cards use `0x9EC330`. PS2 also has six more named card bytes through `0xA0321A` and separate received/viewed flags at `0xA094D8–0xA094DA`. The PC byte values aren't necessarily those flags.

## Inventory, character data and IDs

| Field                | PS2                    | PC (CT)                                                                      | Width PS2 / PC                                |
| -------------------- | ---------------------- | ---------------------------------------------------------------------------- | --------------------------------------------- |
| First two item IDs   | `0x9FAE54`, `0x9FAE58` | `M + 0x16A0`, `M + 0x16A4`                                                   | 2 / 2                                         |
| First two quantities | `0x9FAE56`, `0x9FAE5A` | `M + 0x16A2`, `M + 0x16A6`                                                   | 2 / 1; PC next byte is position               |
| Key item array       | `0x9FF952`             | Outdated hook only: `K + 0x12FE0 + 4 × slot`                                 | PS2 unspecified / PC ID 2, count 1 at slot +2 |
| Haseo level and GP   | `0x9F9FCC`, `0x9F9FD0` | Character record `M + 0x5C0 + 0x24 × character ID`; level at +0, money at +4 | Level 2 / 2; money 4 / 4                      |

The first two item records share a 4-byte stride (delta `0x9F97B4`). The [mod decoder](../VolumeOneInventory.cs) reads 90 PC item slots and 90 equipment records. Equipment starts at `M + 0x4EE0`, stride `0x10`, class at +0, ID at +4 and ability IDs at +6, +8 and +10 decimal. The PS2 collection notes don't establish the live equipment layout or the PC character ID for Haseo.

`K` is the **outdated** hook's pointer at `hackGU_vol1.dll + 0xF7BC30`, not the active static pointer slot. The hook computes `4 × (0x4BF8 + slot)`. Neither source establishes the Volume 1 key-item capacity.

### Ryu Book IV item collection versus live inventory

For **83 of 84** PS2 notes headed `[8-bit] Ryu Book IV - Item`, the note address equals `0xA09254 + PC item ID` when matching the names in `VolumeOneNames.cs` without case, spacing or punctuation. These bytes are PS2 collection entries, **not** bag slots or PC addresses. Preserve gaps in the ID list.

| Item          | PC ID (decimal) | PS2 note   | Expected by formula     |
| ------------- | --------------- | ---------- | ----------------------- |
| Health Drink  | 0               | `0xA09254` | `0xA09254`              |
| Healing Serum | 1               | `0xA09255` | `0xA09255`              |
| Healing Rain  | 4               | `0xA09258` | `0xA09258`              |
| Sprite Drop   | 8               | `0xA0925C` | `0xA0925C`              |
| Life Scroll   | 229             | `0xA09335` | `0xA09339` **mismatch** |

## Ryu Book counters

The following 16-bit counters share delta `0xA08E7C`. The PC offsets come from the Lua `bookdata` entries; the labels are **suggested by PS2 address order**, not verified PC meanings. The Lua option order is not always ascending address order.

| PS2 label                     | PS2        | PC (CT)     |
| ----------------------------- | ---------- | ----------- |
| Battles won                   | `0xA09088` | `M + 0x20C` |
| Rengeki                       | `0xA0908A` | `M + 0x20E` |
| Awakenings                    | `0xA0908C` | `M + 0x210` |
| Surprise attacks              | `0xA0908E` | `M + 0x212` |
| Beast Temple treasures opened | `0xA09090` | `M + 0x214` |
| Treasure boxes opened         | `0xA09092` | `M + 0x216` |
| Trap boxes opened             | `0xA09094` | `M + 0x218` |
| Objects destroyed             | `0xA09096` | `M + 0x21A` |
| Grass field                   | `0xA09098` | `M + 0x21C` |
| Temple dungeon                | `0xA0909A` | `M + 0x21E` |
| Cave dungeon                  | `0xA0909C` | `M + 0x220` |

Compare one action at a time and check persistence after leaving the area. Cumulative book values shouldn't be confused with mission counters, some of which the CT reads through a separate `main3` pointer. No reliable cross-version pairing was established here for mission-local counters, Avatar HP, combat timers, personal information or ability IDs.
