# The game names the mod relies on

Every name below is looked up at run time. They are the names of **game version 1.0.69**, read from the installed game by the mod's own probe (see "What the probe is for" below), so each name is known to exist in that version. Which features have been seen working on the real game is in the status table of the [mod's README](../README.md); the last column here says which mod version first used each method.

Three first guesses were wrong and were corrected in 0.2.0: the character is not in the run settings, the tier has its own field, and `GameManager.StopDungeon` is about crypts, not the end of a run.

## Methods hooked (`Hooks.cs`)

Most run after the game's method and only watch. Those that change the game are marked: `PlayerHealth.Tick` when a DeathLink has arrived, the three that run *before* the game's method and can stop it, the two that edit a list the game returned, `BackEscape.Update` while the connection window is open, and the five that answer the game's questions about a save. Each of them lets the game go on untouched when it fails or cannot read what it needs.

| Method | Used for | Since |
|---|---|---|
| `MapController.StartNewMap(RunConfig)` | A run begins: map, tier, challenge | 0.1.0 |
| `MapController.RestartRun()` | The same run again | 0.2.0 |
| `MyPlayer.StartPlayer(ECharacter, Vector3)` | The character being played | 0.2.0 |
| `TrackStats.OnEnemyDied(Enemy, DamageContainer)` | Every enemy death: minibosses, hidden bosses | 0.1.0 |
| `GameManager.OnStageBossDied()` | A stage's boss is dead; with `MapController.IsTierFinalStage()` that completes the tier and the run | 0.2.0 |
| `PlayerXp.AddXp(int)` | The player's level | 0.1.0 |
| `WeaponInventory.AddWeapon(WeaponData, List<StatModifier>)` | Weapon levels | 0.1.0 |
| `TomeInventory.AddTome(TomeData, List<StatModifier>, ERarity)` | Tome levels | 0.1.0 |
| `LevelupScreen.OnClose()` | Weapon and tome levels again after each level-up | 0.1.0 |
| `PlayerHealth.PlayerDied()` | Sending DeathLink, and the run summary line | 0.1.0 |
| `PlayerHealth.Tick()` | One more per-frame turn during a run (see the overlay's, below) | 0.2.0 |
| `GraveyardBossRoom.Activate()` | The Crypt Keys check (that activating takes all four keys is assumed) | 0.1.0 |
| `GraveyardBossRoom.OnEnemyDied(Enemy, DamageContainer)` | Big Bob: the dead enemy is the room's own `bossEnemy` | 0.2.0 |
| `ChallengesTracker.CompleteChallenge()` | Challenge checks | 0.2.0 |
| `Enemy.EnemyDied()` | Only if `TrackStats.OnEnemyDied` is missing | Fallback only |
| `MapController.StartNewMap(RunConfig)`, before | **Stops** a run on a map or tier that is locked | 0.3.0 |
| `CharacterMenu.OnConfirmCharacter(MyButtonCharacter)`, before | **Stops** confirming a locked character | 0.3.0 |
| `SelectionGroupToggleSingleButtonTier.OnClick()`, before | **Stops** picking a locked tier (the button's `runConfig`) | 0.3.0 |
| `UnlockUtility.GetAvailableWeapons()` | **Removes** weapons not held from the returned `List<WeaponData>`. That the level-up offers are drawn from it is assumed from the name | 0.3.0 |
| `UnlockUtility.GetAvailableTomes()` | **Removes** tomes not held from the returned `HashSet<TomeData>` | 0.3.0 |
| `UpgradePicker.ShuffleUpgrades(EEncounter)` | A level-up's offers are on screen: **dims** the locked ones (a `CanvasGroup` on the button, alpha 0.3). Looked at again a few times a second while the picker is shown | 0.3.1 |
| `UpgradePicker.SelectUpgrade(IUpgradable, List<StatModifier>, UpgradeButton, ERarity)`, before | **Stops** picking a locked weapon or tome, unless the picker is in banish mode or the other offers cannot be read. When every offer is locked, the pick is stopped and the mod calls `LevelupScreen.Skip()` at its next turn, then `CloseLevelupScreen()` if the offers are still there a second later | 0.3.1; the skip since 0.3.4 |
| `LevelupScreen.GetShopToolPrice(int)` | **Returns 0** while every offer on screen is locked, so Skip (and Refresh, Banish: the game has one price method for all three) is free there; `RefreshUtilityButtons()` is called when that begins. That this method prices the Skip button is assumed from its name | 0.3.4 |
| `BackEscape.Update()`, before | **Skipped** while the connection window is open, so `Esc` closes the window and does not also go back in the menu behind it. That this method is where the game acts on its "back" key is taken from its name and shape (a `MonoBehaviour` with only an `Update`); not confirmed on the game | 0.7.0 |
| `MyAchievements.IsPurchased(UnlockableBase)` | **Answers yes** for a character, weapon, tome or map that may be used, when the game said no | 0.7.0 |
| `MyAchievements.IsUnlocked(MyAchievement)` | **Answers yes** for the achievement that is the unlock requirement of such a thing, when the game said no. Of the three methods of this name only the one whose parameter is a `MyAchievement` is hooked. Not hooked unless the three below are | 0.7.0 |
| `MyAchievements.IsAvailable(UnlockableBase)` | **Answers yes** for such a thing when the game said no and `MyAchievements.IsActivated(UnlockableBase)` says it is not switched off | 0.7.0 |
| `CharacterData.IsBlackedOutInCharacterSelectionScreen()` | **Answers no** for a character that may be used, when the game said yes | 0.7.0 |
| `MapStatsWindow.RefreshTiers()` | **Calls `CanSelect(true)`** on each of the window's `tierButtons` that is not choosable and whose tier (`runConfig.mapData.eMap`, `runConfig.mapTierIndex`) the tier items allow. A button without a `runConfig` is left alone | 0.7.0 |
| `MyAchievements.TryUnlock(string)`, `MyAchievements.SyncToSteamAchievements()`, `SteamAchievementsManager.CheckAchievements()`, before and after | Watched, not changed: between the start and the end of one of them none of the five above changes an answer | 0.7.0 |

The eight rows of 0.7.0 are only hooked with the `Unlock` setting on. Their names and signatures were read from the reference copy of the game's interface that megabonk-together builds against (see the traps, below), not from the mod's probe; from 0.7.0 the probe lists `MyAchievements`, `SteamAchievementsManager` and `MapStatsWindow` too. That reference has no method bodies, so what each method is used for by the game is taken from its name, and from [Bonkipelago](https://github.com/Tuchan/Bonkipelago), a released mod that overrides `IsPurchased`, `IsUnlocked(MyAchievement)`, `IsAvailable` and `IsBlackedOutInCharacterSelectionScreen` to the same end. Bonkipelago also overrides `TryUnlock`, `IsAchievementDone` and `UnlockableBase.CanBuy`; this mod does not, because they decide what the game writes to the save or lets the player buy. On the real game (1.0.69) all eight are found and hooked, and the mod's probe of that version lists every one of these names with the signature assumed here. That the game's menus then go by the mod's answers has not been seen yet. One thing from the game does bear on it: in the log of a session that also had the Unlock Everything mod installed (`com.megabonk.unlockeverything`, which the main README names as a working way to unlock everything), four of the seven methods that mod detours are at the same addresses as this mod's hooks on `IsAvailable`, `IsPurchased`, `IsUnlocked(MyAchievement)` and `IsBlackedOutInCharacterSelectionScreen`.

The traps (0.6.0) need no hook of their own: they are carried out from the per-frame turn below.

On the real game the two `GetAvailable...` hooks did not keep locked weapons and tomes out of the offers; whether they failed to fire or edit a list the offers are not drawn from is not known. They are kept because they do no harm. What enforces the lock at a level-up is `UpgradePicker.ShuffleUpgrades` and `UpgradePicker.SelectUpgrade`.

For the overlay, one of these gives the mod its turn every frame; whichever exist are hooked: `UnityEngine.EventSystems.EventSystem.Update()`, `UnityEngine.Canvas.SendWillRenderCanvases()`, `WindowManager.Update()`, and `PlayerHealth.Tick()` during a run.

## Members read (`GameReader.cs`)

| From | Member | Used for |
|---|---|---|
| `RunConfig` | `mapData.eMap` | The map: `EMap` is `None`, `Forest`, `Desert`, `Hell`, `Graveyard` |
| `RunConfig` | `mapTierIndex` | The tier, assumed to count from 0 (Tier 1 = 0) |
| `RunConfig` | `challenge` (`ChallengeData`: `GetDisplayName()`, `name`) | The run's challenge |
| `MapController` (static) | `runConfig`, `inventory`, `IsTierFinalStage()` | A restarted run; the inventory; whether a dead stage boss was the tier's last |
| `GameManager` | `Instance.player` | The player (`MyPlayer`): `character`, `inventory` |
| `WeaponInventory` | `weapons.ContainsKey(EWeapon)`, `GetWeaponLevel(EWeapon)` | Each weapon's level, asked for every `EWeapon` in turn |
| `TomeInventory` | `HasTome(ETome)`, `GetTomeLevel(ETome)` | Each tome's level |
| `PlayerXp` | `level` | The player's level |
| `Enemy` | `enemyData.enemyName` (`EEnemy`), `enemyFlag` (`EEnemyFlag`) | Which enemy died and whether it is a boss. For the miniboss hunt: flag `Boss` (2) or `SummonerMiniboss` (16) or a name starting with `Miniboss`, neither `StageBoss` (4) nor `FinalBoss` (32), and not the Bush or the Bandit. A death of the same object (`Pointer`) within a second is one death; later it is a new enemy, because the game reuses its enemy objects |
| `GraveyardBossRoom` | `bossEnemy` | The Graveyard's boss |
| `ChallengesTracker` (static) | `GetCurrentChallenge()` | The challenge just completed |
| `PlayerHealth` | `IsDead()`, `KillPlayer()`; `hp`, `shield`, `overheal`, `CheckDead()` if that does not kill | DeathLink, both ways, looked at a few times a second. Found through `GameManager.Instance.player.inventory.playerHealth`, else `MyPlayer.Instance`, else `MapController.inventory` |
| any game object | `Pointer` | Telling two wrappers of one object apart from two objects |
| `MyButtonCharacter` | `characterData.eCharacter`, else any member of type `ECharacter`; else `CharacterMenu.selectedCharacter` | The character being confirmed. `MyButtonCharacter` is not in the probe, so its member is a guess with two fallbacks |
| `WeaponData`, `TomeData` | `eWeapon` / `eTome`, else any member of type `EWeapon` / `ETome` | Which weapon or tome an offer is. Neither type is in the probe; the guess follows `CharacterData.eCharacter` and `MapData.eMap` |
| `UpgradePicker` | `buttons`, `banishMode`, `window.activeInHierarchy` | The offers on screen. `UpgradeButton` is not in the 1.0.69 probe: what it offers is found as any member of the game's own classes whose type is `WeaponData`, `TomeData`, `UnlockableBase` or has "upgrad" in its name, asked for its real type with `TryCast` |
| `UnlockableBase` (what the unlock methods are handed) | `TryCast<CharacterData>()` and likewise `WeaponData`, `TomeData`, `MapData`; then `eCharacter`, `eWeapon`, `eTome`, `eMap` | Which thing of the world it is, if any. Worked out once per object (by `Pointer`) |
| `DataManager.Instance` | `unsortedCharacterData`, `unsortedWeapons`, `unsortedTomes`, `maps`; on each entry `GetUnlockRequirement()`, else `achievementRequirement` / `AchievementRequirement`; on that `internalName` | Which achievement is the unlock requirement of which thing. Read once, when the game first asks about an achievement that is not done |
| `MyAchievement` | `internalName` | Which achievement the game is asking about |
| `MyAchievements` (static) | `IsActivated(UnlockableBase)` | Whether the player switched the thing off in the Toggler. That this is the Toggler's state is taken from its name and from `CanToggleActivation` next to it |
| `SelectionGroupToggleSingleButtonTier` | `canSelect`, `CanSelect(bool)`, `runConfig` | Opening a tier button |
| the offer lists | `GetEnumerator()`, `Contains`, `Remove`, `Add` | Taking locked things out, and putting them back if the game hands out the same list again after an item arrived |

## Methods called for traps (`GameReader.cs`)

These names were not read by the mod's probe of 1.0.69. They come from the reference copy of the game's `Assembly-CSharp` that [megabonk-together](https://github.com/Fcornaire/megabonk-together) builds against (names and signatures only: such a copy holds no code). Which game version it was made from is not stated there; the 21 methods hooked above and the members read below are all in it under the same names. megabonk-together itself calls `SpawnBoss(kind, 0, Boss, position, size)` and `EventSwarm(event)`. From 0.6.0 the probe lists these types, so a probe from the installed game will confirm or correct them. None has been seen working from this mod on the real game.

| Trap | Called | With |
|---|---|---|
| Slow, Freeze, Poison | `PlayerStatusEffects.SlowPlayer(float time)`, `FreezePlayer(float time)`, `PoisonPlayer(float duration)` on the player's `inventory.statusEffects` | 10, 3 and 8. That the number is seconds is assumed from the parameter names |
| Swarm | `SummonerController.EventSwarm(TimelineEvent)` on `EnemyManager.Instance.summonerController` | The first event of the stage's own `timeline.events` whose `eTimelineEvent` is `ESwarm`: the object the game itself passes when the timeline reaches it. Not called when `AreEventsDisabled()` is true or the stage has no such event: then a crowd, as below, of 20 with no flag |
| Elite Pack | `EnemyManager.SpawnEnemy(EnemyData, int summonerId, bool forceSpawn, EEnemyFlag flag, bool useDirectionBias)`, 6 times | `DataManager.Instance.GetEnemyData(EEnemy)` of a random one of the stage's enemies (`summonerController.stageSummoner.currentEnemies`, else `stageSummoner.enemyPool`, else `timeline.startEnemies`), summoner 0, forced, `Elite` (1), direction bias on. This form lets the game choose the place. That it honours the `Elite` flag is assumed |
| Miniboss | `EnemyManager.SpawnBoss(EEnemy, int summonerId, EEnemyFlag, Vector3 pos, float extraSizeMultiplier)` | A random one of `summonerController.timeline.minibosses`, else `summonerController.minibossPool`, else any `EEnemy` whose name starts with `Miniboss`; summoner 0, `Boss` (2), 3 to the side of and 1 above `MyPlayer.GetFeetPosition()`, size 1 |

Before a trap is carried out: `PlayerHealth.IsDead()` is false, `MyTime.paused` is false, `GameManager.Instance.IsPlaying()` is true, and no level-up is on screen. Each of the three reads is skipped when the member is not there.

A run is told from the menus by the player object being alive: `UnityEngine.Object.op_Implicit(Object)`, Unity's own "does this still exist", asked of `GameManager.Instance.player` (else `MyPlayer.Instance`). After a run the game may still point at a player it has destroyed. This decides which of the overlay's two places is used, and no trap is carried out without it.

## The overlay (`Screen.cs`)

Unity and TextMeshPro members used, all by name: `GameObject(string)`, `AddComponent<T>()`, `SetActive`, `transform`; `Object.DontDestroyOnLoad`; `Canvas.renderMode`, `sortingOrder`; `CanvasScaler.uiScaleMode`, `referenceResolution`, `matchWidthOrHeight`; `Image.color`, `raycastTarget`, `rectTransform`; `RectTransform.SetParent`, `anchorMin`, `anchorMax`, `pivot`, `anchoredPosition`, `sizeDelta`, `offsetMin`, `offsetMax`; `TextMeshProUGUI.text`, `fontSize`, `alignment`, `enableWordWrapping`, `richText`, `font`, `GetPreferredValues(string, float, float)`; `Input.GetKeyDown(KeyCode)`, `Input.GetKey(KeyCode)`. The overlay has been seen on screen on the real game.

Moving it (0.6.0) sets the same four members it is first placed with (`anchorMin`, `anchorMax`, `pivot`, `anchoredPosition`) on the panel that is already there; nothing is built again. The move key is read like the view key.

## The connection window (`Keyboard.cs`, `ConnectWindow.cs`)

The window (0.7.0) is a second panel built by `Screen.cs` exactly as the tracker's is, drawn in front of it (`Canvas.sortingOrder` 30010 against 30000). It has no input field of the game's or of TextMeshPro's: the mod reads the keyboard itself and writes the text into the panel. Unity members used, by name:

| Member | Used for |
|---|---|
| `Input.inputString` | What was typed this frame, in the player's keyboard layout. If it is missing, or stays empty over three frames in which a key went down, the keys are read one by one with `Input.GetKeyDown(KeyCode)` and taken as a US layout |
| `Input.GetKeyDown(KeyCode)`, `Input.GetKey(KeyCode)` | `Tab`, `Return`, `KeypadEnter`, `Escape`, `Delete`, the arrows, `LeftControl`/`RightControl` with `V`, `LeftShift`/`RightShift`, `JoystickButton0`–`3` |
| `Time.frameCount` | Taking a frame's typing once, although several hooks give the mod a turn in the same frame |
| `GUIUtility.systemCopyBuffer` (`UnityEngine.IMGUIModule`) | Pasting |
| `EventSystems.EventSystem.current.sendNavigationEvents` | Set to false while the window is open and back to true when it closes, and only if it was true: keeps the menu behind from moving its selection or pressing its selected button on the same keys |

`Input.GetKeyDown` is known to work on the game (the tracker's key), and so is `Input.inputString`: text typed into the window on 1.0.69 arrived without the fallback. `BackEscape.Update` is found and hooked there. `Time.frameCount`, `GUIUtility.systemCopyBuffer` and `sendNavigationEvents` have not been seen working on the game yet; a log does not show them either way. The game's menus are driven by Rewired's `RewiredStandaloneInputModule`, seen in megabonk-together's reference copy of the game's interface; that this module honours `sendNavigationEvents` as Unity's own does is assumed.

## Names matched (`make_data.py`)

A test reads the game's enums from `mod/tests/MegabonkAP.Tests/game-enums-1.0.69.txt` and fails if any value is neither known nor deliberately passed over, or if anything in the world cannot be reached from a game name.

- **`EWeapon`**: all 30 real weapons match; `Test` and `None` are passed over.
- **`ECharacter`**: all 21 match (`Cl4nk`, `SirOofie`, `TonyMcZoom`, `SirChadwell` by ignoring case and spaces).
- **`ETome`**: 23 match (`Regeneration` is Regen, `Blood` is Bloody). **Four tomes are in the game's code and not in the world: `Bounce`, `Balance`, `Gambler`, `Hoarder`.** The mod passes over them. They are not offered in a run (checked in the game's tome list), so they stay out of the world.
- **`EEnemy`**: bosses are matched by exact name, because `Golem` and `Scorpion` are ordinary enemies: `MinibossPig` (Chunkham the Terrible), `MinibossGolem` (Stone Golem), `Bush`, `MinibossGolemSand` (Sand Golem), `MinibossScorpion` (Scorpionussy), `Bandit`. That the pig is Chunkham is assumed.
- **Spooky Steve** has no way to be recognised yet. Candidates in `EEnemy`: `GhostInvincible`, `Ghostham`. The mod logs every boss it does not know (`Boss killed on Graveyard: the game calls it '...'`), which will name him.
- **Tier bosses** need no names: `Ent1`–`Ent3` and `Pharaoh1`–`Pharaoh3` are presumably them, but the tier check comes from the stage-boss event.

## What the probe is for

`BepInEx/MegabonkAP-probe.txt` lists, from the installed game: the members of the types the mod uses (static ones marked from format 2 on), the values of the enums it matches, and every type whose name suggests something still needed. It calls and changes nothing in the game. Probe files are not kept in this repository; only the value names of the five enums the mod matches are, in `mod/tests/MegabonkAP.Tests/game-enums-1.0.69.txt`. After a game update, compare the new probe with the one from before the update: renamed members show up there, and as `Hook missing:` or `Could not read ...` lines in the log.
