# MegabonkAP: the mod

A BepInEx plugin for Megabonk that connects to the Manual world's slot and sends its checks as you play, so nothing has to be ticked by hand. It also locks what you do not hold yet, opens what you hold where your save has not unlocked it, springs the traps you are sent and shows a tracker on screen. It uses the same `.apworld` and YAML as the Manual game: the mod is a second client for the same slot, and the Manual Client can stay open next to it.

This is an unofficial fan project. It is not affiliated with or endorsed by vedinad or the Archipelago project.

## Status

Version 0.7.0. It has been played on the real game up to version 0.4.1. The game version it was written against is 1.0.69, with BepInEx 6.0.0-be.788 installed through r2modman. 0.5.0 changes names only: the game ID, the plugin ID and the settings file. 0.6.0 adds the traps and moving the tracker. 0.7.0 adds the hints in the tracker, the window for typing the server and slot in the game, and using what the save has not unlocked. 0.7.0 has been started on the real game once, in the menus only: all 30 hooks attached and the connection window was used. No run has been played with 0.6.0 or 0.7.0 yet; the table says how far each part was tested without one.

| Part | State |
|---|---|
| Which check belongs to which event, and whether it counts under the world's rules | Automated tests (`mod/tests/MegabonkAP.Tests`) |
| Connecting to Archipelago, sending checks, receiving items, the goal, keeping checks earned offline | Works against a local Archipelago 0.6.8 server (`tests/e2e_mod_core.py`) and from inside the game |
| The plugin loading in the game and its hooks attaching | Works on the real game |
| Checks sent from a run, including completing a tier beyond Tier 1 | Works on the real game |
| Locks on characters, maps and tiers | Work on the real game |
| Locked weapons and tomes at a level-up | They stay on screen, dimmed, and the pick is refused: works on the real game. When every offer is locked, Skip, Refresh and Banish cost nothing and picking any offer skips the level-up: tested against stand-ins, not confirmed on the game |
| The on-screen tracker | Works on the real game. Changing its view from a controller is not confirmed on the game |
| Moving the tracker (0.6.0): the move key, and a place of its own in the menus | Not confirmed on the game. The key is read the same way as the view key, which works there |
| Traps (0.6.0) | Receiving them and carrying each out exactly once, also after a restart and on another computer: works against a local Archipelago 0.6.8 server. What each does in the game is not confirmed on the game: see [Traps](#traps) |
| Hints in the tracker (0.7.0) | Hearing of the slot's hints when connecting and as they are made, and dropping one when its check is done: works against a local Archipelago 0.6.8 server. How they read on screen is tested against stand-ins, not seen in the game |
| Typing the server, slot and password in the game (0.7.0) | Works on the real game as far as one session's log shows: the window was drawn, typed text arrived (through `Input.inputString`; the fallback was not needed), an address with a stray character in it was reported as unusable, with the reason, and the corrected one connected. Not shown by a log: whether the menu behind the window holds still while you type. Not tried: pasting, and opening it from a controller |
| Using what the save has not unlocked (0.7.0) | Which answers are changed, for what, and when not: tested against stand-ins. On the real game (1.0.69) all eight hooks attach. Not tried there: whether its menus and level-ups go by the methods the mod answers, and what its quest list makes of it. The one session so far had an unlock-everything mod installed, which answers first, so the mod had nothing to answer. See [What your save has not unlocked](#what-your-save-has-not-unlocked) |
| DeathLink | Works on the real game (0.3.3 and later) |
| The miniboss hunt | Works on the real game (0.4.1) |
| Graveyard checks (the Crypt Keys, Big Bob) | Tested against stand-ins, not confirmed on the game |
| Spooky Steve | Not recognised yet: the game's name for him is unknown |
| Challenge checks | Tested against stand-ins, not confirmed on the game |
| Weapon, tome and character levels | Whether the level the mod reads matches the level the game shows (a freshly picked weapon or tome may count from 0 or from 1) is not confirmed. The summary line in the log shows the levels the mod reads |

"Tested against stand-ins" means the automated tests run the code against classes shaped like the game's, without the game.

## Installing it with a mod manager

`MegabonkAP-<version>.zip` on the [Releases page](https://github.com/bryarpatch36/MegaBonk-Archipelago/releases) is the whole mod in one file, in the layout mod managers read. You also need the world's `.apworld` from the same page: see the [main README](../README.md).

1. **Back up your save and consider the leaderboard.** Megabonk has online leaderboards, and community guides say modded play can get scores flagged. Check the game's own setting for uploading scores before playing modded.
2. In r2modman, select Megabonk and a profile, then **Settings → Import local mod** and pick the zip. Gale has the same under **File → Import local mod**. BepInEx (`BepInExPack_IL2CPP`) is named as a dependency; install it from the Online tab if the manager does not add it.
3. Start the game once and close it. BepInEx sets itself up on that first start, which takes a few minutes, and the mod's settings file appears.
4. Set `Server` and `Slot` in the manager's config editor (`megabonk.archipelago.cfg`), or leave them and type them in the game (step 5).
5. Start the game with the room running. In the menus, `F9` opens a window for the server, the slot name and the password: see [Connecting from inside the game](#connecting-from-inside-the-game).

### Installing it by hand

A mod manager is not required. The mod is four `.dll` files that BepInEx loads from its `plugins` folder.

1. Install BepInEx 6 for IL2CPP into the game folder (the Megabonk community uses the bleeding-edge build, packaged on Thunderstore as `BepInExPack_IL2CPP`), start the game once and close it.
2. Unpack the zip and copy its four `.dll` files (`MegabonkAP.dll`, `MegabonkAP.Core.dll`, `Archipelago.MultiClient.Net.dll`, `Newtonsoft.Json.dll`) into a new folder `BepInEx/plugins/MegabonkAP/`. The other files in the zip are for mod managers and are not needed.
3. Start the game once more and close it, so the settings file appears, then set `Server` and `Slot` in `BepInEx/config/megabonk.archipelago.cfg` with a text editor:

   ```
   Server = archipelago.gg:38281
   Slot = Bonker
   ```

   Or leave the file alone and press `F9` in the game's menus.

Install it one way or the other, not both, or the mod loads twice. The runs recorded in the status table above were made through r2modman; a by-hand install on a BepInEx set up without a mod manager uses the same files but has not been tried.

## Settings

`BepInEx/config/megabonk.archipelago.cfg`, created on first start. `Server`, `Slot` and `Password` can also be typed in the game; the other settings are read when the game starts.

| Setting | Default | Does |
|---|---|---|
| `Server` | `archipelago.gg:38281` | Address and port of the room |
| `Slot` | empty | Your slot name. Nothing is sent while it is empty |
| `Password` | empty | The room's password, if any |
| `ConnectKey` | `F9` | The key that opens the connection window in the menus, as a Unity key name. `None`: no key |
| `ConnectControllerButtons` | `JoystickButton8+JoystickButton5` | Controller buttons that open it when held together: by default clicking the left stick while holding the right bumper. `None`: no buttons |
| `Strict` | on | A check only counts when you hold what the world's rules ask for: the character, the map tier, the weapon (or it is your character's own) or the tome. Off: everything counts |
| `Lock` | on | With `Strict` on: what you do not hold cannot be used. A locked character, map or tier cannot be started, and locked weapons and tomes cannot be picked at a level-up; when a level-up offers nothing else, skipping it is free. Nothing is locked until the server has said what you hold. Off: anything can be used, it just does not count |
| `DeathLink` | on | Follows the `death_link` option of your YAML. Off: never |
| `Unlock` | on | While connected, what you may use counts as unlocked in the game, whatever your save has unlocked or bought: characters, weapons, tomes, maps and tiers. The save is not changed. Off: the save decides as well, as before 0.7.0, and the game's unlock methods are not hooked. See [What your save has not unlocked](#what-your-save-has-not-unlocked) |
| `Mode` | `Compact` | The on-screen tracker: `Compact`, `Full` (lists everything you hold, green when its checks are done, and your open hints) or `Hidden`. The key steps through them and the choice is remembered |
| `Key` | `F8` | The key that changes the view, as a Unity key name. `None`: no key |
| `ControllerButtons` | `JoystickButton8+JoystickButton9` | Controller buttons that change the view when held together: by default clicking both sticks at once. Unity numbers an Xbox-style pad's buttons 0 A, 1 B, 2 X, 3 Y, 4 LB, 5 RB, 6 View, 7 Menu, 8 left stick, 9 right stick. `None`: no buttons |
| `Position` | `MiddleLeft` | Where the tracker sits during a run: `TopLeft`, `TopCenter`, `TopRight`, `MiddleLeft`, `MiddleRight`, `BottomLeft`, `BottomCenter` or `BottomRight` |
| `MenuPosition` | `TopCenter` | Where it sits in the menus, the character select included: the same names. A run and the menus each have their own place, because what is free in one is covered in the other. Which part of the character select is free was not looked up, so this default is a guess: the move key puts it right |
| `MoveKey` | `F7` | The key that moves the tracker to the next place, round the screen's edge. During a run it changes `Position`, in a menu `MenuPosition`; the choice is remembered. `None`: no key |
| `MoveControllerButtons` | `JoystickButton8+JoystickButton4` | Controller buttons that move the tracker when held together: by default clicking the left stick while holding the left bumper. `None`: no buttons |
| `FontSize`, `Width` | 20, 520 | Size of the text and width of the panel, as on a 1080p screen; both grow with the screen. On a handheld's small screen a larger `FontSize` (26 or so) may read better |
| `Probe` | on | Writes `BepInEx/MegabonkAP-probe.txt` at every start: the names in the game's code. It calls and changes nothing. Worth attaching to a report after a game update |

Checks earned while the server is unreachable are kept in `BepInEx/config/MegabonkAP.state.json` and sent on the next connection to the same seed and slot.

## Connecting from inside the game

In the menus, `F9` (or clicking the left stick while holding the right bumper) opens a window with three fields: the server, the slot name and the password. It starts with what the settings file holds.

| Key | Controller | Does |
|---|---|---|
| `Tab`, `Down` / `Shift+Tab`, `Up` | `Y` | Next field / the one before |
| `Enter` | `A` | Connect with what the fields hold |
| `Ctrl+V` | `X` | Paste the clipboard into the field |
| `Delete` | | Empty the field |
| `Backspace` | | Take one character off its end |
| `Esc`, or `F9` again | `B` | Close the window without connecting |

The server field only takes what an address can hold: letters, digits and `. - : / [ ] _`. Anything else typed or pasted there is dropped.

- `Enter` writes the three values to the settings file, drops the connection there was, and connects with the new ones. The window says how that went: `Connected as Bonker. These settings are saved.`, after which it closes by itself, or the server's reason, such as a slot name the room does not have. A password is shown as stars; in the settings file it is plain text, as before.
- It only opens in the menus, and closes if a run begins. During a run the key says so on the tracker.
- Connecting to another seed or slot is treated as it always was when the mod met a different seed: checks already sent stay sent, checks still waiting from an earlier session with the old seed are dropped, and checks earned since the game started that have not been sent yet go to the new one.
- A controller can open the window, move through it, paste and connect, but it cannot type. Steam's on-screen keyboard counts as a keyboard to the game and may serve; that has not been tried.

What it relies on, and what happens if that does not hold:

- **Typed text.** The mod reads Unity's `Input.inputString`, which follows your keyboard layout. On the real game (1.0.69) it delivers what is typed. Should a build of the game not deliver it, the mod notices after three key presses and reads the keys one by one instead, as on a US keyboard: letters, digits, and `. : - _ / @`, with Shift. Pasting does not depend on either.
- **The menu behind the window.** Not confirmed on the game. While the window is open the mod switches off the menus' own keyboard and controller navigation (`EventSystem.sendNavigationEvents`) and the game's "back" key (`BackEscape.Update`), and puts both back when it closes. If the game reads some key another way, the menu behind may react to it while you type. The mouse is not held back.
- If the window cannot be drawn or read, it closes with a `Connection window: ...` line in the log, and after three such failures stays off. The settings file works as before.

## What your save has not unlocked

Until 0.7.0 an item was a permission only: to play Calcium you needed `Character - Calcium` *and* a save that had unlocked Calcium. With `Unlock` on (the default), once the mod is connected and the server has said what you hold, it answers the game's own questions about your save. The game answers first; the mod only ever turns a no into a yes.

| The game asks | The mod's answer |
|---|---|
| `MyAchievements.IsPurchased`: was this bought? | Yes, for a character, weapon, tome or map you may use |
| `MyAchievements.IsUnlocked`: is this achievement done? | Yes, for the achievement that is the unlock requirement of such a thing. Every other achievement keeps the game's answer |
| `MyAchievements.IsAvailable`: can this be used in a run? | Yes, for such a thing, unless the game says you switched it off in the Toggler (`IsActivated`) |
| `CharacterData.IsBlackedOutInCharacterSelectionScreen`: is this character hidden in the menu? | No, for a character you may use |
| `MapStatsWindow.RefreshTiers`: which tiers can be chosen? | A tier your tier items allow is made choosable, through the button's own `CanSelect` |

- **"May use" is what the locks decide.** With `Strict` and `Lock` on: what you hold, a character's own weapon with that character, a tier with enough tier items. With either off, everything of the world. What you do not hold stays as your save has it, and the locks refuse it as before.
- **Only things of the world.** Items, hats, shop upgrades, the map `Hell` and the four tomes the world does not have are never answered for.
- **Your save is not changed.** The mod writes nothing to it and calls nothing of the game's that does. Until the mod is connected and knows what you hold, the game gets its own answers throughout. With `Unlock` off these methods are not hooked at all.
- **Achievements and Steam.** "Is this achievement done?" is the one answer that could end up somewhere permanent if the game used it for its own records. So the mod also watches the three methods with which the game keeps those records: `MyAchievements.TryUnlock` (is an achievement newly done?), `MyAchievements.SyncToSteamAchievements` and `SteamAchievementsManager.CheckAchievements` (comparing with Steam). While the game is inside one of them it gets its own answers to everything. They are watched, not changed. If one of the three cannot be hooked, the achievement answer is not hooked either, and the log says so.
- **Buying.** While connected, a thing you hold but have not bought counts as bought, so the game will not offer it for Silver. To buy it for real, play unconnected or with `Unlock` off.

On the real game (1.0.69) the eight methods are found and hooked; that the game then goes by the mod's answers has not been tried. **An unlock-everything mod must be off for that**: it answers the same four questions first, so everything counts as unlocked and the mod has nothing to answer (the locks still refuse what you do not hold). What a first session without one should show:

- **Whether the game's menus and level-ups go by these five.** Every changed answer is written to the log once per thing: `Unlock: your save has not unlocked Calcium (character); the game's IsPurchased was answered with yes.` A log from a save that lacks something you hold shows which of the five the game used. If a thing stays locked and the log has no such line for it, the game decides it somewhere else.
- **The quest list.** If the game's quest list goes by the same "is this achievement done?", the requirement of something you hold could show there as complete, with its reward to claim. Claiming is the game writing to your save. If a quest shows as complete that you have not done, do not claim it, and please report it.
- **The Toggler.** Whether it lists what your save does not own, and whether switching such a thing off holds.

Back up your save before the first session with this on, as before any modded play.

## Hints

The tracker shows the hints the Archipelago server holds for your slot: the ones made with `!hint` in any client or by the host, where one of your items is, or which of your checks holds something another player is waiting for. The mod only listens. It never asks what a check holds, so nothing is given away that the server has not already told you.

- The Compact view counts them: `Hints: 3 open`. The Full view lists the first five, your own checks first because those are the ones you can go and do: `Alice's Hookshot at your Fox - Reach Level 30`, `Weapon - Sword at Alice's Chest 4`.
- A hint that arrives while you play is also a line on the tracker and in the log. The hints already there when you connect are listed without that.
- A hint leaves the list when its check is done.
- To ask for a hint, use the Manual Client or any text client, as before: the mod has no way to type one.

## Traps

A seed generated with `traps: true` (the default) has 12 trap items. When one arrives, the mod asks the game to do something to your run:

| Item | In the pool | What the mod asks the game for |
|---|---|---|
| `Trap - Miniboss` | 2 | One of the stage's own minibosses, a few steps from you (`EnemyManager.SpawnBoss`). Beating it counts like any other miniboss: for the miniboss hunt, and for its own check if it has one |
| `Trap - Swarm` | 3 | The swarm the stage has on its own timeline, now (`SummonerController.EventSwarm`). On a stage that has none, or while the game is holding its events back, 20 of the stage's enemies instead |
| `Trap - Elite Pack` | 2 | 6 of the stage's enemies, asked for as elites and placed by the game as it places its own (`EnemyManager.SpawnEnemy`) |
| `Trap - Poison` | 2 | Poison for 8 seconds (`PlayerStatusEffects.PoisonPlayer`) |
| `Trap - Slow` | 2 | Slowness for 10 seconds (`PlayerStatusEffects.SlowPlayer`) |
| `Trap - Freeze` | 1 | Frozen in place for 3 seconds (`PlayerStatusEffects.FreezePlayer`) |

The numbers in this section are the usual ones. The seed's YAML can change them (world 0.5.0 and later): how many of each trap are in the pool, the three durations, the size of a pack and of a swarm's stand-in crowd, and the two waiting times below. The [main README](../README.md#trap-options) lists the options. The mod reads them from the slot's data when it connects and writes `Trap settings of this seed: ...` to the log; with a seed from an older world it uses the usual numbers.

- A trap needs a run with a living player. It arrives once the run has been going for 10 seconds, and never while the game is paused or a level-up is on screen. One that arrives in a menu waits for your next run: the tracker shows `Traps waiting: 2`.
- Traps come one at a time, in the order they arrived, at least 15 seconds apart.
- Each is carried out exactly once. Traps are numbered by their place among the items your slot has received; the highest number dealt with is kept in `MegabonkAP.state.json` and on the Archipelago server, so neither restarting the game nor playing on another computer brings one back.
- A trap the game cannot be made to carry out is spent all the same, and the log says which game name was missing.
- A trap can kill you, and with DeathLink on that death is sent to the others.

None of this has been seen in the game yet. The names and signatures of the six game methods are real: they were read from a reference copy of the game's interface (see [docs/hooks.md](docs/hooks.md)). What is not known until someone plays it: that the three durations are in seconds, how hard the game's poison hits, whether `SpawnEnemy` honours the elite flag, and how a miniboss placed this way behaves. A `LogOutput.log` from a run with traps settles it.

Locks and overlay can each be switched off if one misbehaves; the checks work without them. If a level-up ever cannot be left, set `Lock = false`.

## What the log says

Lines from the mod in `BepInEx/LogOutput.log` start with `[Info :MegabonkAP]` or `[Warning:MegabonkAP]`.

| Line | Meaning |
|---|---|
| `MegabonkAP 0.7.0 loaded: 30 of 30 hooks attached` | Every game method was found (22 of 22 with `Unlock` off). Fewer: a `Hook missing:` line above it names each one and what the type has instead |
| `Connected to ... as ...: N of M checks done.` | The Archipelago side works |
| `Run started: Forest Tier 1` | The run's map and tier were read |
| `Playing as Fox.` | The character was read, a moment after the run started |
| `Check earned:` / `Check sent:` | The whole chain works |
| `Stage boss dead. Seen this run: 812 enemy deaths (3 bosses), player level 34, weapons and tomes: ...` | Written at every stage boss; `You died. Seen this run: ...` at every death. It shows which hooks are alive: zero deaths, an unknown level or no weapons mean that hook is not firing |
| `Boss killed on Forest: the game calls it '...'` | A boss the mod has no check for. For the tier bosses that is expected |
| `DeathLink is on.` / `DeathLink is off: this seed was generated with death_link off.` | Written after connecting. The overlay's first line says the same. DeathLink needs `death_link: true` in the YAML before the seed is generated |
| `You died. Telling the others.` / `DeathLink: the game's KillPlayer was called.` | DeathLink going out, and coming in. `KillPlayer left the player alive, so their health was set to zero` means the game's own method did not kill and the fallback was used |
| `Boss death: MinibossPig, flags 2.` | Every death the game flags as a boss of some kind, with its flags (2 boss, 4 stage boss, 16 called up by a summoner, 32 final boss), and `not a miniboss` when it is not counted for the hunt |
| `Miniboss defeated (MinibossPig): 7 in this seed, next check at 8.` | A miniboss was counted for the hunt. The count is kept in `MegabonkAP.state.json` and, should that be lost, taken up again from the checks the server has |
| `Hint: your Weapon - Sword is in Alice's world, at 'Chest 4'.` | A hint for your slot was made while the mod was connected |
| `Trap sprung: Trap - Swarm.` | A trap was carried out: the game's method ran without an error. `Trap: the game placed a MinibossPig.` names the miniboss of a Miniboss trap |
| `Trap: this stage has no swarm on its timeline, so a crowd of 20 was called up instead.` | A Swarm trap fell back to placing enemies itself |
| `Trap - Slow did nothing: ...` | The game could not be made to do it; what follows names the missing method or member and lists what the object has. The trap is spent |
| `Trap - Slow has been waiting for over a minute: ...` | Written once, with the reason: during a run the game stayed paused, a level-up stayed open, or the player stayed dead. In the menus a trap waits without a word |
| `The server did not say which traps are already done; going by this computer's own record.` | The server's record could not be read; traps still work from `MegabonkAP.state.json` |
| `This run does not count: ...` | The rules refused the run (see `Strict` above); not an error |
| `No slot name is set. Press F9 in the game's menus to type it in, or ...` | Nothing is sent until there is a slot name |
| `Connection window: on screen.` | The connection window was drawn. `Connection window: ...` followed by a reason means it was closed because of that; after three failures it switches itself off and the settings file is the way |
| `Overlay: on screen.` | The tracker was drawn. `Overlay: ...` followed by a reason means it was not; after three failures it switches itself off and the game goes on |
| `Unlock: your save has not unlocked Calcium (character); the game's IsPurchased was answered with yes.` | The game asked about something your save lacks and you may use, and was told yes. Once per thing and method |
| `Unlock: ... of the game's achievements are the requirement of a character, weapon, tome or map (77 read).` | The mod read from the game which achievement unlocks what. Written once, the first time the game asks about an achievement that is not done |
| `Unlock: Sword (weapon) stays unavailable: the game says it is switched off (IsActivated).` | The Toggler's choice was kept |
| `Unlock: your save has not reached Forest Tier 2; its button was made choosable.` | A tier button was opened in the map menu |
| `Not hooked: MyAchievements.IsUnlocked, because the game's record-keeping could not be watched` | One of the three record-keeping methods is missing in this version of the game, so no achievement is answered for. Things that need one stay as the save has them |
| `Calcium is locked: you do not hold Character - Calcium.` | A lock refused a character, map or tier. The same line shows on the overlay |
| `Level-up weapons limited to the 3 of 14 you hold: ...` | Locked weapons (or tomes) were taken out of what the game may offer. Written when the outcome changes |
| `Could not read ... from X. It has: ...` | A member is missing or renamed; the list after it is what the object has |
| `The game named a weapon '...' that matches nothing` | An alias is missing: add it to `ALIASES` in `make_data.py` |

## Reporting a problem

Open an issue on the [Issues page](https://github.com/bryarpatch36/MegaBonk-Archipelago/issues) and attach `BepInEx/LogOutput.log` from the session that went wrong. Say which version of the game and of the mod you played, and what you expected to happen. After a game update, attach `BepInEx/MegabonkAP-probe.txt` as well.

The log names your server address and slot name (the `Connected to ... as ...` line). Look the file over and take out anything you would rather not post.

Reports of the untested parts in the status table are as welcome as bug reports: a log from a Graveyard run or a challenge run settles whether those checks work.

## Building it yourself

What you need: the [.NET SDK](https://dotnet.microsoft.com/download) 8 or newer and this repository. The game is not needed to build.

```
dotnet build mod/MegabonkAP.sln -c Release          # plugin files land in mod/dist/MegabonkAP/
dotnet test  mod/tests/MegabonkAP.Tests             # rules, names, reading stand-in game objects
python tests/e2e_mod_core.py <archipelago source>   # the mod's core against a local Archipelago server
python mod/make_package.py                          # builds the plugin and writes MegabonkAP-<version>.zip
```

To build straight into an installed game, point `MegabonkPath` at the folder that holds `BepInEx` (with r2modman that is the profile folder, for example `%AppData%\r2modmanPlus-local\Megabonk\profiles\Default`). BepInEx 6 for IL2CPP must already be installed there and the game started once:

```
dotnet build mod/src/MegabonkAP.Plugin -c Release -p:MegabonkPath="C:\path\to\folder-with-BepInEx"
```

This copies four files to `BepInEx/plugins/MegabonkAP/`.

`checks.json` is written by `make_data.py` in the folder above; change names there, never in the JSON. A test fails if the mod and the world disagree on a single check or item name.

## How it is put together

- `src/MegabonkAP.Core` holds everything that does not need the game: the Archipelago connection (`ArchipelagoLink`), the rules (`Tracker`), the names (`CheckList`, from `checks.json`, which `make_data.py` writes), and reading game objects by member name (`GameReader`, `Dyn`).
- `src/MegabonkAP.Plugin` is the BepInEx plugin. It contains no game types. At start it finds up to thirty game methods by name (`Hooks.cs`) and runs a little code after each, or before the few it may stop; that code hands the game's object to `GameReader`. The overlay is drawn the same way: `Screen` finds Unity's and TextMeshPro's classes by name.
- Because nothing is compiled against the game, a game update that renames a method costs one feature and a line in the log, not a mod that fails to load. The log names the missing member and lists what the object has instead.
- [docs/hooks.md](docs/hooks.md) lists every game name the mod relies on.

## Credits and license

- [Archipelago.MultiClient.Net](https://github.com/ArchipelagoMW/Archipelago.MultiClient.Net) for the connection, [BepInEx](https://github.com/BepInEx/BepInEx) and HarmonyX for loading and hooking.
- The first version's guesses at the game's names came from reading the source of [megabonk-together](https://github.com/Fcornaire/megabonk-together) (GPL-2.0), [Bonkipelago](https://github.com/ashulgach/Bonkipelago) and [megabonk_research](https://github.com/lukeod/megabonk_research) (MIT); no code was taken from them. Since 0.2.0 the names come from the mod's own probe of the game. The names the traps use (0.6.0) were read from the reference copy of the game's interface that megabonk-together builds against, and from how megabonk-together calls two of them; again no code was taken. The names 0.7.0 uses for the connection window and for what the save has not unlocked come from the same reference copy.
- Which of the game's unlock methods to answer (0.7.0) follows [Bonkipelago](https://github.com/Tuchan/Bonkipelago) by Tuchan (MIT), a separate Archipelago mod for Megabonk that overrides the same checks and keeps a save of its own. Its source was read for the game's names; no code was taken, and this mod leaves the save and the three methods that write to it alone. It is a different repository from the Bonkipelago named above.
- The traps follow those of the author's [Left 4 Dead 2 world](https://github.com/bryarpatch36/Left4Dead2-Archipelago): a handful of kinds, 12 in the pool, each carried out exactly once.
- MIT License: see [LICENSE](../LICENSE) and [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md).
