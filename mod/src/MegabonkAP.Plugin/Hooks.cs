using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MegabonkAP.Core;

namespace MegabonkAP.Plugin
{
    /// <summary>
    /// Attaches to the game's methods by name, after each has run, and hands what it sees to the
    /// GameReader. A method that is not found costs the feature named next to it and a line in the
    /// log; the others still attach.
    ///
    /// Most hooks only watch. The ones that change the game: a received DeathLink calls the game's
    /// own KillPlayer; the "Before" hooks stop a locked character, map, tier or level-up offer
    /// from being taken; the two offer hooks take locked weapons and tomes out of what the game
    /// may offer; and locked offers on screen are dimmed. When one of those fails it lets the game go on as if the mod were not there.
    /// A trap item is carried out from the per-frame turn, through the game's own methods (GameReader).
    /// With the Unlock setting on, the game's questions about what the save has unlocked are
    /// answered with yes for what may be used (the Unlocks below); with it off those methods are
    /// not hooked at all.
    ///
    /// The names are those of game version 1.0.69. docs/hooks.md says which were seen working.
    /// </summary>
    internal static class Hooks
    {
        /// <summary>
        /// After: runs after the game's method. Before: runs first, and false stops the game's
        /// method. First: the type name of the method's first parameter, where the game has
        /// several methods of one name and length.
        /// </summary>
        private sealed record Hook(string Type, string Method, int? Parameters, string? After, string Feature, string? Before = null, string? First = null);

        private static readonly Hook[] All =
        {
            new("MapController", "StartNewMap", 1, nameof(AfterStartNewMap), "knowing which map and tier a run is, and locking maps", nameof(BeforeStartNewMap)),
            new("MapController", "RestartRun", 0, nameof(AfterRestartRun), "noticing a restarted run"),
            new("MyPlayer", "StartPlayer", 2, nameof(AfterStartPlayer), "knowing which character is played"),
            new("TrackStats", "OnEnemyDied", 2, nameof(AfterEnemyDiedStatic), "miniboss and hidden boss checks"),
            new("GameManager", "OnStageBossDied", 0, nameof(AfterStageBossDied), "tier and run completion"),
            new("PlayerXp", "AddXp", 1, nameof(AfterAddXp), "character level checks"),
            new("WeaponInventory", "AddWeapon", null, nameof(AfterAddWeapon), "weapon level checks"),
            new("TomeInventory", "AddTome", null, nameof(AfterAddTome), "tome level checks"),
            new("LevelupScreen", "OnClose", null, nameof(AfterLevelup), "weapon and tome levels after each level-up"),
            new("PlayerHealth", "PlayerDied", 0, nameof(AfterPlayerDied), "sending DeathLink"),
            new("PlayerHealth", "Tick", 0, nameof(AfterHealthTick), "a turn every frame during a run"),
            new("GraveyardBossRoom", "Activate", 0, nameof(AfterCrypt), "the Crypt Keys check"),
            new("GraveyardBossRoom", "OnEnemyDied", 2, nameof(AfterGraveyardEnemyDied), "the Big Bob check and Graveyard runs"),
            new("ChallengesTracker", "CompleteChallenge", 0, nameof(AfterChallenge), "challenge checks"),
            new("CharacterMenu", "OnConfirmCharacter", 1, null, "locking characters you do not hold", nameof(BeforeConfirmCharacter)),
            new("SelectionGroupToggleSingleButtonTier", "OnClick", 0, null, "locking tiers in the map menu", nameof(BeforeTierClick)),
            new("UnlockUtility", "GetAvailableWeapons", 0, nameof(AfterAvailableWeapons), "offering only weapons you hold"),
            new("UnlockUtility", "GetAvailableTomes", 0, nameof(AfterAvailableTomes), "offering only tomes you hold"),
            new("UpgradePicker", "ShuffleUpgrades", 1, nameof(AfterShuffleUpgrades), "dimming locked level-up offers"),
            new("UpgradePicker", "SelectUpgrade", 4, null, "refusing a locked level-up offer", nameof(BeforeSelectUpgrade)),
            new("LevelupScreen", "GetShopToolPrice", 1, nameof(AfterToolPrice), "a free Skip when every level-up offer is locked"),
            new("BackEscape", "Update", 0, null, "keeping Esc in the connection window from also going back in the menu behind it", nameof(BeforeBackEscape)),
        };

        // The game's own record-keeping of achievements. Hooked only to know when the game is inside
        // one of them: there it gets its own answers. Without all three no achievement is overridden.
        private const string Records = "keeping the unlock override out of the game's own record of achievements, and Steam's";
        private static readonly Hook[] Guards =
        {
            new("MyAchievements", "TryUnlock", 1, nameof(AfterBookkeeping), Records, nameof(BeforeBookkeeping)),
            new("MyAchievements", "SyncToSteamAchievements", 0, nameof(AfterBookkeeping), Records, nameof(BeforeBookkeeping)),
            new("SteamAchievementsManager", "CheckAchievements", 0, nameof(AfterBookkeeping), Records, nameof(BeforeBookkeeping)),
        };

        // What the game asks about a save. Each runs after the game's method and may turn its no into a yes.
        private static readonly Hook Requirement =
            new("MyAchievements", "IsUnlocked", 1, nameof(AfterIsUnlocked), "unlocking what needs an achievement your save does not have", First: "MyAchievement");
        private static readonly Hook[] Unlocks =
        {
            new("MyAchievements", "IsPurchased", 1, nameof(AfterIsPurchased), "unlocking what your save has not bought"),
            new("MyAchievements", "IsAvailable", 1, nameof(AfterIsAvailable), "unlocking what your save does not have, for use in a run"),
            new("CharacterData", "IsBlackedOutInCharacterSelectionScreen", 0, nameof(AfterBlackedOut), "showing characters your save has not revealed"),
            new("MapStatsWindow", "RefreshTiers", 0, nameof(AfterRefreshTiers), "unlocking tiers your save has not reached"),
        };

        // Any one of these gives the overlay its turn on the game's own thread, in menus and in a run.
        private static readonly Hook[] Frames =
        {
            new("UnityEngine.EventSystems.EventSystem", "Update", 0, nameof(AfterFrame), "the overlay"),
            new("UnityEngine.Canvas", "SendWillRenderCanvases", 0, nameof(AfterFrame), "the overlay"),
            new("WindowManager", "Update", 0, nameof(AfterFrame), "the overlay"),
        };

        // only used when TrackStats.OnEnemyDied is not there
        private static readonly Hook EnemyFallback =
            new("Enemy", "EnemyDied", 0, nameof(AfterEnemyDiedInstance), "miniboss and hidden boss checks");

        /// <summary>How many of the game's methods are asked for. unlock: the Unlock setting.</summary>
        public static int Wanted(bool unlock) => All.Length + (unlock ? Guards.Length + 1 + Unlocks.Length : 0);

        private static GameReader? _reader;
        private static ILog? _log;
        private static Action? _everyFrame;

        /// <summary>Whether the connection window is open and taking the keys. Set by the plugin.</summary>
        public static Func<bool>? Typing { get; set; }
        private static bool _runRefused;        // StartNewMap was stopped: what runs after it must not count a run
        private static readonly HashSet<string> Failed = new();

        /// <summary>unlock: the Unlock setting. Off: the game's unlock methods are left unhooked.</summary>
        public static int Attach(Harmony harmony, GameReader reader, TypeFinder finder, ILog log, bool unlock)
        {
            _reader = reader;
            _log = log;
            int attached = 0;
            foreach (Hook hook in All)
            {
                bool ok = Attach(harmony, finder, log, hook);
                if (!ok && hook.Type == "TrackStats") ok = Attach(harmony, finder, log, EnemyFallback);
                if (ok && hook.Method == "OnStageBossDied") reader.StageBossEvent = true;
                if (ok) attached++;
            }
            if (!unlock) return attached;

            int guards = Guards.Count(hook => Attach(harmony, finder, log, hook));
            attached += guards;
            if (guards == Guards.Length)
            {
                reader.AchievementsGuarded = true;
                if (Attach(harmony, finder, log, Requirement)) attached++;
            }
            else
            {
                log.Warn($"Not hooked: {Requirement.Type}.{Requirement.Method}, because the game's record-keeping could not be watched "
                    + $"(see above). Not working: {Requirement.Feature}.");
            }
            attached += Unlocks.Count(hook => Attach(harmony, finder, log, hook));
            return attached;
        }

        /// <summary>
        /// Give what is drawn on screen its turn every frame: everyFrame runs on the game's own
        /// thread, possibly several times in a frame. Returns how many of the game's per-frame
        /// methods were found.
        /// </summary>
        public static int AttachFrames(Harmony harmony, Action everyFrame, TypeFinder finder, ILog log)
        {
            _everyFrame = everyFrame;
            int attached = 0;
            foreach (Hook hook in Frames)
            {
                if (finder.Find(hook.Type) == null) continue;       // only one is needed: no complaint for the others
                if (Attach(harmony, finder, log, hook)) attached++;
            }
            if (attached == 0)
                log.Warn("Overlay: none of the game's per-frame methods could be hooked, so it only updates during a run.");
            return attached;
        }

        /// <summary>Another player died. The player dies at the next look at their health, if one comes within ten seconds.</summary>
        public static void RequestKill() => _reader?.RequestKill();

        private static bool Attach(Harmony harmony, TypeFinder finder, ILog log, Hook hook)
        {
            Type? type = finder.Find(hook.Type);
            if (type == null)
            {
                log.Warn($"Hook missing: the game has no type {hook.Type}. Not working: {hook.Feature}.");
                return false;
            }

            const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public
                | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            List<MethodInfo> targets = type.GetMethods(any)
                .Where(m => m.Name == hook.Method && !m.IsAbstract && !m.IsGenericMethodDefinition
                    && (hook.Parameters == null || m.GetParameters().Length == hook.Parameters)
                    && (hook.First == null || (m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType.Name == hook.First)))
                .ToList();
            if (targets.Count == 0)
            {
                log.Warn($"Hook missing: {hook.Type} has no method {hook.Method}"
                    + (hook.Parameters != null ? $" with {hook.Parameters} parameter(s)" : "")
                    + (hook.First != null ? $", the first a {hook.First}" : "")
                    + $". Not working: {hook.Feature}. It has: {Dyn.Describe(type)}");
                return false;
            }

            const BindingFlags mine = BindingFlags.Static | BindingFlags.NonPublic;
            MethodInfo? after = hook.After == null ? null : typeof(Hooks).GetMethod(hook.After, mine)!;
            MethodInfo? before = hook.Before == null ? null : typeof(Hooks).GetMethod(hook.Before, mine)!;
            int done = 0;
            foreach (MethodInfo target in targets)
            {
                try
                {
                    harmony.Patch(target,
                        prefix: before == null ? null : new HarmonyMethod(before),
                        postfix: after == null ? null : new HarmonyMethod(after));
                    done++;
                }
                catch (Exception problem)
                {
                    log.Warn($"Hook failed: {hook.Type}.{hook.Method}: {problem.GetType().Name}: {problem.Message}");
                }
            }
            if (done > 0) log.Info($"Hooked {hook.Type}.{hook.Method}" + (done > 1 ? $" ({done} forms)" : ""));
            else log.Warn($"Not working: {hook.Feature}.");
            return done > 0;
        }

        // ---- what runs after the game's methods. An error here must never reach the game. ----

        private static bool BeforeStartNewMap(object[] __args)
        {
            _runRefused = !Allowed(nameof(BeforeStartNewMap), r => r.MayStartRun(__args.Length > 0 ? __args[0] : null));
            return !_runRefused;
        }

        private static void AfterStartNewMap(object[] __args)
        {
            if (_runRefused) { _runRefused = false; return; }       // the game's method did not run: no run began
            Safely(nameof(AfterStartNewMap), r => r.RunStarted(__args.Length > 0 ? __args[0] : null));
        }

        private static bool BeforeConfirmCharacter(object __instance, object[] __args) =>
            Allowed(nameof(BeforeConfirmCharacter), r => r.MayConfirmCharacter(__instance, __args.Length > 0 ? __args[0] : null));

        private static bool BeforeTierClick(object __instance) =>
            Allowed(nameof(BeforeTierClick), r => r.MayPickTier(__instance));

        private static void AfterAvailableWeapons(object __result) =>
            Safely(nameof(AfterAvailableWeapons), r => r.LimitOffers("weapon", __result));

        private static void AfterAvailableTomes(object __result) =>
            Safely(nameof(AfterAvailableTomes), r => r.LimitOffers("tome", __result));

        private static void AfterShuffleUpgrades(object __instance) =>
            Safely(nameof(AfterShuffleUpgrades), r => r.OffersShown(__instance));

        private static bool BeforeSelectUpgrade(object __instance, object[] __args) =>
            Allowed(nameof(BeforeSelectUpgrade), r => r.MayPickOffer(__instance, __args.Length > 0 ? __args[0] : null));

        private static void AfterToolPrice(ref int __result)
        {
            GameReader? reader = _reader;
            if (reader == null) return;
            try { __result = reader.ToolPrice(__result); }
            catch (Exception) { /* the game's own price stands */ }
        }

        /// <summary>BackEscape.Update(), before the game acts on it: the game's own "back" key. False while the connection window has the keys.</summary>
        private static bool BeforeBackEscape()
        {
            try { return Typing == null || !Typing(); }
            catch (Exception) { return true; }
        }

        // ---- the game's questions about a save. Each leaves the game's answer standing when anything fails. ----

        private static void AfterIsPurchased(object __0, ref bool __result)
        {
            GameReader? reader = _reader;
            if (reader == null || __result) return;
            try { __result = reader.Purchased(__0, __result); }
            catch (Exception problem) { Report(nameof(AfterIsPurchased), problem); }
        }

        private static void AfterIsUnlocked(object __0, ref bool __result)
        {
            GameReader? reader = _reader;
            if (reader == null || __result) return;
            try { __result = reader.AchievementUnlocked(__0, __result); }
            catch (Exception problem) { Report(nameof(AfterIsUnlocked), problem); }
        }

        private static void AfterIsAvailable(object __0, ref bool __result)
        {
            GameReader? reader = _reader;
            if (reader == null || __result) return;
            try { __result = reader.Available(__0, __result); }
            catch (Exception problem) { Report(nameof(AfterIsAvailable), problem); }
        }

        private static void AfterBlackedOut(object __instance, ref bool __result)
        {
            GameReader? reader = _reader;
            if (reader == null || !__result) return;
            try { __result = reader.BlackedOut(__instance, __result); }
            catch (Exception problem) { Report(nameof(AfterBlackedOut), problem); }
        }

        private static void AfterRefreshTiers(object __instance) =>
            Safely(nameof(AfterRefreshTiers), r => r.TiersRefreshed(__instance));

        private static void BeforeBookkeeping() => _reader?.Bookkeeping(begins: true);

        private static void AfterBookkeeping() => _reader?.Bookkeeping(begins: false);

        private static void Report(string where, Exception problem)
        {
            if (Failed.Add(where + problem.GetType().Name))
                _log?.Warn($"{where} failed and is skipped: {problem.GetType().Name}: {problem.Message}");
        }

        private static long _nextOffersLook;

        private static void AfterFrame()
        {
            try { _everyFrame?.Invoke(); }
            catch (Exception problem)
            {
                if (Failed.Add(nameof(AfterFrame) + problem.GetType().Name))
                    _log?.Warn($"The on-screen turn failed and is skipped: {problem.GetType().Name}: {problem.Message}");
            }
            long now = Environment.TickCount64;
            if (now < _nextOffersLook) return;
            _nextOffersLook = now + 300;
            Safely(nameof(AfterFrame), r => r.Frame());
        }

        private static void AfterRestartRun() =>
            Safely(nameof(AfterRestartRun), r => r.RunRestarted());

        private static void AfterStartPlayer(object[] __args) =>
            Safely(nameof(AfterStartPlayer), r => r.PlayerStarted(__args.Length > 0 ? __args[0] : null));

        private static void AfterEnemyDiedStatic(object[] __args) =>
            Safely(nameof(AfterEnemyDiedStatic), r => r.EnemyDied(__args.Length > 0 ? __args[0] : null));

        private static void AfterEnemyDiedInstance(object __instance) =>
            Safely(nameof(AfterEnemyDiedInstance), r => r.EnemyDied(__instance));

        private static void AfterStageBossDied() =>
            Safely(nameof(AfterStageBossDied), r => r.StageBossDied());

        private static void AfterAddXp(object __instance) =>
            Safely(nameof(AfterAddXp), r => r.XpChanged(__instance));

        private static void AfterAddWeapon(object __instance) =>
            Safely(nameof(AfterAddWeapon), r => r.WeaponsChanged(__instance));

        private static void AfterAddTome(object __instance) =>
            Safely(nameof(AfterAddTome), r => r.TomesChanged(__instance));

        private static void AfterLevelup() =>
            Safely(nameof(AfterLevelup), r => r.InventoryChanged());

        private static void AfterPlayerDied() =>
            Safely(nameof(AfterPlayerDied), r => r.PlayerDied());

        private static void AfterHealthTick() => AfterFrame();

        private static void AfterCrypt() =>
            Safely(nameof(AfterCrypt), r => r.CryptOpened());

        private static void AfterGraveyardEnemyDied(object __instance, object[] __args) =>
            Safely(nameof(AfterGraveyardEnemyDied), r => r.GraveyardEnemyDied(__instance, __args.Length > 0 ? __args[0] : null));

        private static void AfterChallenge() =>
            Safely(nameof(AfterChallenge), r => r.ChallengeCompleted());

        /// <summary>Ask whether the game may go on. Anything that goes wrong means yes.</summary>
        private static bool Allowed(string where, Func<GameReader, bool> question)
        {
            bool allowed = true;
            Safely(where, r => allowed = question(r));
            return allowed;
        }

        private static void Safely(string where, Action<GameReader> action)
        {
            GameReader? reader = _reader;
            if (reader == null) return;
            try
            {
                action(reader);
            }
            catch (Exception problem)
            {
                if (Failed.Add(where + problem.GetType().Name))
                    _log?.Warn($"{where} failed and is skipped: {problem.GetType().Name}: {problem.Message}");
            }
        }
    }
}
