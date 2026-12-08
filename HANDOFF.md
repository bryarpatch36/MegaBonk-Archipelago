# Handoff: branch `claude/tests-traps-hints-connect-unlock`

Temporary notes for whoever continues this branch. **Delete this file before the pull request is merged.**

Bryar asked for five things, numbered as in the conversation that started this branch: (1) bring the tests back, (2) make the traps configurable from the YAML, (3) show hints in the tracker, (6) an in-game connection window, (7) no "mostly unlocked save" requirement. 1 and 2 are done and committed. 3, 6 and 7 are not started in code; the designs worked out for them are below.

## Decisions Bryar made

- **Delivery:** one branch, one pull request against `main`, one commit per item (as PRs #1 and #2 were done).
- **Item 7:** override the game's unlock checks while connected. **No save files are touched** and there is no separate Archipelago save.
- **Building:** he wants the C# built with the real packages on his own computer (the one with the game is called Phantom2).
- Other mods are read for the game's *names* only, as `mod/README.md` already says for megabonk-together, Bonkipelago and megabonk_research. No code is taken from them. The mod keeps its by-name style: nothing is compiled against the game.

## What is done

| Commit | What | How it was checked |
|---|---|---|
| `28a194e` | `tests/` and `mod/tests/` restored from `08724df^`, both test projects back in `mod/MegabonkAP.sln`, the doc sections about tests back in both READMEs. New `TrapTests.cs` for the traps of 0.6.0. The Release workflow is not restored: Bryar deleted `.github` himself (`238450e`) | See "What has and has not been run" |
| `1808cca` | World 0.5.0: `trap_count_<kind>` (0 to 10) and seven settings the mod reads from slot data (`trap_slow_seconds`, `trap_freeze_seconds`, `trap_poison_seconds`, `trap_pack_size`, `trap_swarm_size`, `trap_delay`, `trap_gap`). `Bonker.yaml` and both READMEs document them | Same |

A bug found and fixed on the way, worth knowing about: Manual keeps a switched-off item in `item_config` with a count of 0, so the `before_create_items_all` hook must skip those, or `traps: false` puts every trap back. `tests/test_generate.py` now has a case for it.

## What has and has not been run

Run, in a cloud workspace that cannot reach NuGet:

- `python tests/test_generate.py <archipelago 0.6.8 source>`: all 16 cases pass, and a seed generates from `Bonker.yaml` as committed.
- The unit tests in `mod/tests/MegabonkAP.Tests`: 172 pass. They were compiled with the .NET 8 SDK against the exact `Archipelago.MultiClient.Net.dll` and `Newtonsoft.Json.dll` from the `MegabonkAP-0.6.0.zip` release, **but with a hand-written stand-in for xunit**, because the real package could not be downloaded.

Not run yet, so do these first:

```
dotnet test mod/tests/MegabonkAP.Tests            # the real xunit; expect 172 passing
dotnet build mod/MegabonkAP.sln -c Release        # the plugin against the real BepInEx package: not compiled at all so far
python tests/e2e_mod_core.py <archipelago source> # the mod's core against a local Archipelago server
```

`MegabonkAP.Plugin` has not been touched yet, but it has also not been compiled on this branch. Nothing on this branch has been tried in the game.

## Still to do

Each of 3, 6 and 7 should get its own commit, with tests where the logic is in `MegabonkAP.Core`.

### 3. Hints in the tracker

Show the hints the Archipelago server holds for this slot. Not scouting: scouting the slot's own checks would tell the player what each holds for free.

- `IServerLink`: add a list of hints, each with the item, the player it is for, the location, the player who has it, whether it is found, and whether the item or the location is this slot's. `FakeLink` in the tests needs the same member.
- `ArchipelagoLink`: after logging in, follow the slot's hints through the client library's data storage (`session.DataStorage.TrackHints(...)` with the current hints included; check the exact signature in Archipelago.MultiClient.Net 6.7.1 before writing it). The callback arrives on the connection's thread: store under `_gate`, then raise `Changed`. Names come from `session.Items`, `session.Locations` and `session.Players`.
- `Tracker`: keep the hints that are not found yet, put a note on the overlay when a new one appears, and add them to `Snapshot`.
- `Overlay`: in the Full view list them (a few lines at most); in the Compact view one line with the count.
- Tests: `Tracker` and `Overlay` with `FakeLink`. `mod/tests/MegabonkAP.E2E` plus `tests/e2e_mod_core.py` can prove `TrackHints` against a real local server (the server's `/hint` console command makes one).

### 6. In-game connection window

Goal: type the server, slot and password in the game instead of editing `megabonk.archipelago.cfg`.

Suggested shape, chosen because the overlay's way of drawing (an `Image` and a `TextMeshProUGUI` found by name, keys read through `UnityEngine.Input`) is already seen working on the real game, and a real `TMP_InputField` built by reflection is not:

- A `ConnectForm` class in Core, pure logic and unit-testable: three fields, which one has the focus, typed text in, special keys (next field, previous field, connect, close, paste), and a `Render()` that returns rich text with the password masked.
- A second `Screen` instance for the window (centre of the screen, higher `sortingOrder`, more opaque). `Screen` needs: a list of screens in `Hooks.AfterFrame` instead of one; typed characters from `UnityEngine.Input.inputString`; and each key press counted once per frame by `UnityEngine.Time.frameCount` instead of the 250 ms pause it has now (several hooks call `Pump()` in one frame).
- Opened by a key (suggest `F9`, plus a controller chord: Bryar plays on a ROG Ally), only in the menus (`GameReader.Playing` is false). The overlay's "no slot name set" line should name the key.
- While it is open, stop the game's menus from reacting to the typing. Use `EventSystem.current.sendNavigationEvents = false` and put it back on close and in `Pump()`'s error path. **Do not disable the EventSystem itself:** `EventSystem.Update` is one of the frame hooks, so the window could never be closed again.
- On connect: write the three BepInEx config entries, set `ArchipelagoLink.Server`, `Slot` and `Password`, drop the connection and connect again off the game's thread. `ArchipelagoLink` needs a public way to drop the connection and to read the last problem, so the window can show why a login failed.
- Paste: `UnityEngine.GUIUtility.systemCopyBuffer` by name; if it is not there, say so once in the log.
- Unconfirmed until played: whether the game's menus take their keys through the EventSystem at all, and whether `inputString` delivers text in this game. The README status table needs a row saying so.

### 7. No "mostly unlocked save" requirement

Today an item is only a permission: the save must have unlocked the thing. `README.md` ("Things your save has not unlocked") suggests lukeod's UnlockEverything mod as a workaround. The aim is to make that unnecessary while connected.

The only place the game's unlock methods have been seen is Bonkipelago's source (`Bonkipelago/Shared/Game/UnlockAll.cs` in https://github.com/Tuchan/Bonkipelago, MIT), which patches these with prefixes that set the result:

- `MyAchievements.IsAvailable(UnlockableBase)`
- `MyAchievements.IsPurchased(UnlockableBase)`
- `MyAchievements.IsUnlocked(MyAchievement)`
- `MyAchievements.IsAchievementDone(string)` and `MyAchievements.TryUnlock(string)`
- `CharacterData.IsBlackedOutInCharacterSelectionScreen()`
- `UnlockableBase.CanBuy()`

**None of these names or signatures has been checked against the game.** Check them first, either in a `MegabonkAP-probe.txt` from the installed game (add `MyAchievements` to `Probe.Wanted`; `UnlockableBase` and `MyAchievement` are already there) or in the reference copy of the game's interface in megabonk-together (`src/plugin/stripped-libs/interop/Assembly-CSharp.dll`, names and signatures only).

Points to settle, because Bonkipelago keeps its own save and this mod must not:

- **Leave out `TryUnlock`, `IsAchievementDone` and `CanBuy`.** They decide what the game writes to the save or lets the player buy.
- **`IsAvailable` may include the Toggler's on/off state.** Bonkipelago replaces it with its own toggle (`Items.IsTurnedOn`), which suggests so. Forcing it to true would switch back on what the player switched off. Prefer overriding `IsPurchased` and `IsUnlocked` and letting the game work out `IsAvailable`; if that turns out not to reach it, override `IsAvailable` in a postfix and find the game's own name for the toggle first.
- **`IsUnlocked` for map requirements only**, if possible: compare the achievement's `internalName` with `DataManager.Instance.maps[i].achievementRequirement.internalName`, so the game's real achievements keep counting.
- Override only while connected to a slot (the tracker's `_itemsKnown`), behind a setting of its own (suggest `[Rules] Unlock`), so an unconnected game is exactly as it was. The existing locks then decide what may be used.
- `Hooks.cs` runs a "Before" hook as a Harmony prefix that returns a bool; a prefix can take `ref bool __result`. Each new hook must let the game go on untouched when anything fails, as the others do.
- Docs: `README.md` "What you need" and "Things your save has not unlocked", the `mod/README.md` status table (not confirmed on the game) and settings table, and `mod/docs/hooks.md`.

### Before the pull request

- Mod version 0.6.0 to 0.7.0 in `Plugin.cs` (`Version`) and `MegabonkAP.Plugin.csproj`; the world is already 0.5.0.
- Status tables in both READMEs, `mod/docs/hooks.md`, and a credit line for Bonkipelago (Tuchan) as a source of names in `mod/README.md`. That file already credits a Bonkipelago at `github.com/ashulgach/Bonkipelago`; whether that is the same project under an older address was not checked.
- Delete this file.

## Other things learned

- Bryar's local `manual_megabonk_ap.apworld` is world 0.3.0 (built Nov 25) and predates the traps. Rebuild with `python build_apworld.py` before generating.
- Bonkipelago (https://github.com/Tuchan/Bonkipelago) was compared with this repository file by file and line by line: no shared code was found.
