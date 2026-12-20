# LastRecodeDoc — Volume 1 item logger

A Reloaded-II mod for `.hack//G.U. Last Recode` **Vol. 1: Rebirth**. It reads inventory using layouts from `.hack G.U. Last Recode v5.6.CT` without requiring Cheat Engine. **F9 writes party availability flags.**

## Build and run

1. Install the .NET 9 SDK or a newer compatible SDK. In PowerShell, run `Copy-Item .env.example .env` once, then edit `.env` to set `RELOADEDIIMODS` to the full path of your Reloaded-II `Mods` directory. Run `./Build.ps1` to build Release into `Mods/LastRecodeDoc`.

   An existing `RELOADEDIIMODS` environment variable takes precedence over `.env`. Only `Build.ps1` reads the file. With the environment variable set, you can also run `dotnet build LastRecodeDoc.csproj -c Release` directly.

2. In Reloaded-II, enable version 1.0.1 for `hackGU.exe`. Reloaded.SharedLib.Hooks is no longer needed. Enable the console and launch through the loader.
3. Confirm the console says `Idle`. Load your Volume 1 save and wait until you have control of your character. No inventory reads or module scans run while idle.
4. With the game focused, press **F8** to start. Look for `Watching Volume 1 inventory.` Pick up a Health Drink and check for `[LastRecodeDoc] [Vol. 1] Acquired Item: Health Drink (ID 0) x1`.
5. **Press F8 again before loading another save or switching volumes.** Wait for `Idle`. Restart after loading to establish a fresh baseline.

The default inventory polling interval is 250 ms (configurable from 50–5000 ms). Each start or inventory pointer change establishes a new baseline. A failed read or missing signature stops logging until you press F8 again.

## Story events

F8 also starts the [verified BGM/movies story monitor](docs/volume-one-ps2-offset-comparison.md#main-story-event-stack) at the same polling interval. It logs the current stack and event using the PS2 notes, e.g. `Story Stack 0x00 — Event 0x08: Temple PK scene plays out`. Undocumented events show raw IDs only.

The console reports the initial event and subsequent changes. It reports the current event again when the campaign pointer changes or a failed read recovers. Short states can be missed. A story read failure alone does not stop inventory logging.

## Bookmarks

Bookmarks identify complete destinations. Individual [Area Words](docs/volume-one-ps2-offset-comparison.md#area-words) are stored separately as bitflags and are not logged by F8.

F8 also watches the [Chaos Gate bookmark list](docs/volume-one-ps2-offset-comparison.md#chaos-gate-bookmarks) without writing. New IDs log once per gain, e.g. `Acquired Bookmark: Peaceful Leading Freedom (ID 4, status 0x00000000)`. Reordering and status changes alone do not count. Starting, changing inventory or campaign pointers, and recovering from a failed bookmark read establish a silent baseline. A failed bookmark read does not stop inventory logging.

## Party availability

**F8** monitors the three masks without writing. **F9** sets Extra and Online to `1` and Busy to `0` for named party slots only. It preserves the current bits for unnamed and unknown slots, verifies the named slots and prints the full snapshot, even with logging off. The game can change the flags again. Back up your save and press F9 only after loading Volume 1 and regaining control.

The confirmed offsets are `S + 0x16FA8`, `S + 0x16FB0` and `S + 0x16FB8` (PS2 `0xA032D8`, `0xA032E0`, `0xA032E8`). Bits count from the least significant bit (0) in RetroAchievements Party Member Slot 1 order (`0xA023F4`); `Crash` and unknown IDs stay numeric.

Run the synthetic checks with `dotnet run --project tests/VolumeOneInventory.Tests` (.NET 10 SDK). The checks do not require the game.

## Scope

The log reports **net increases** between reads, not the source of an award. Items acquired and spent between reads can be missed. Loading a save without changing the inventory pointer or transferring items into the bag can appear as gains. Equipment is counted by class and ID, regardless of abilities. Key items are excluded because the Volume 1 table doesn't establish their slot count.
