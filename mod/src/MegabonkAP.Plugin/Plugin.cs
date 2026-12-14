using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using MegabonkAP.Core;

namespace MegabonkAP.Plugin
{
    /// <summary>
    /// Megabonk Archipelago: connects to the Manual world's slot and sends its checks as you play.
    /// Settings are in BepInEx/config/megabonk.archipelago.cfg; what it does is written to
    /// BepInEx/LogOutput.log with the prefix [MegabonkAP].
    /// </summary>
    [BepInPlugin(Id, Name, Version)]
    public sealed class Plugin : BasePlugin
    {
        public const string Id = "megabonk.archipelago";
        public const string Name = "MegabonkAP";
        public const string Version = "0.7.0";

        private ArchipelagoLink? _link;
        private Tracker? _tracker;
        private Timer? _timer;
        private Timer? _overlayTimer;
        private int _busy;
        private int _mode;

        public override void Load()
        {
            var log = new BepLog(Log);

            ConfigEntry<string> server = Config.Bind("Archipelago", "Server", "archipelago.gg:38281",
                "Address and port of the Archipelago server, as shown on the room page.");
            ConfigEntry<string> slot = Config.Bind("Archipelago", "Slot", "",
                "Your slot name: the name in your YAML. Nothing is sent while this is empty.");
            ConfigEntry<string> password = Config.Bind("Archipelago", "Password", "",
                "The room's password, if it has one.");
            ConfigEntry<string> connectKey = Config.Bind("Archipelago", "ConnectKey", "F9",
                "The key that opens a window in the game's menus for typing the three settings above, as a Unity key name. None: no key.");
            ConfigEntry<string> connectPad = Config.Bind("Archipelago", "ConnectControllerButtons", "JoystickButton8+JoystickButton5",
                "Controller buttons that open that window when held together, as Unity key names joined by +. "
                + "The default is clicking the left stick while holding the right bumper (L3+RB on an Xbox-style pad). None: no buttons.");
            ConfigEntry<bool> strict = Config.Bind("Rules", "Strict", true,
                "On: a check only counts when you hold the items the world's rules ask for (the character, the map tier, "
                + "the weapon or tome). Off: everything you do counts.");
            ConfigEntry<bool> deathLink = Config.Bind("Rules", "DeathLink", true,
                "On: DeathLink follows the death_link option of your YAML. Off: never, whatever the YAML says.");
            ConfigEntry<bool> locking = Config.Bind("Rules", "Lock", true,
                "On, together with Strict: what you do not hold cannot be used. A locked character or map tier cannot be started, "
                + "and locked weapons and tomes are not offered at a level-up. Off: you can use anything, it just does not count.");
            ConfigEntry<bool> unlock = Config.Bind("Rules", "Unlock", true,
                "On: while connected, what you may use counts as unlocked in the game, whatever your save has unlocked or bought: "
                + "characters, weapons, tomes, maps and tiers. Your save is not changed. "
                + "Off: the save decides as well, as before 0.7.0, and the game's unlock methods are not touched. Read at start.");
            ConfigEntry<string> mode = Config.Bind("Overlay", "Mode", "Compact",
                "The on-screen tracker: Compact, Full (lists everything you hold) or Hidden. The key below steps through them.");
            ConfigEntry<string> key = Config.Bind("Overlay", "Key", "F8",
                "The key that changes the overlay's view, as a Unity key name (F8, Tab, BackQuote, ...). None: no key.");
            ConfigEntry<string> pad = Config.Bind("Overlay", "ControllerButtons", "JoystickButton8+JoystickButton9",
                "Controller buttons that change the overlay's view when held together, as Unity key names joined by +. "
                + "The default is clicking both sticks at once (L3+R3 on an Xbox-style pad, as on the ROG Ally). None: no buttons.");
            ConfigEntry<string> corner = Config.Bind("Overlay", "Position", "MiddleLeft",
                "Where the overlay sits during a run: TopLeft, TopCenter, TopRight, MiddleLeft, MiddleRight, BottomLeft, "
                + "BottomCenter or BottomRight. The move key below changes it while you are in a run.");
            ConfigEntry<string> menuCorner = Config.Bind("Overlay", "MenuPosition", "TopCenter",
                "Where the overlay sits in the menus, the character select included: the same names. "
                + "The move key changes it while you are in a menu.");
            ConfigEntry<string> moveKey = Config.Bind("Overlay", "MoveKey", "F7",
                "The key that moves the overlay to the next place round the screen's edge, as a Unity key name. None: no key.");
            ConfigEntry<string> movePad = Config.Bind("Overlay", "MoveControllerButtons", "JoystickButton8+JoystickButton4",
                "Controller buttons that move the overlay when held together, as Unity key names joined by +. "
                + "The default is clicking the left stick while holding the left bumper (L3+LB on an Xbox-style pad). None: no buttons.");
            ConfigEntry<int> fontSize = Config.Bind("Overlay", "FontSize", 20,
                "Text size, as on a 1080p screen. The overlay grows with the screen.");
            ConfigEntry<int> width = Config.Bind("Overlay", "Width", 520,
                "Width of the overlay, as on a 1080p screen.");
            ConfigEntry<bool> probe = Config.Bind("Debug", "Probe", true,
                "On: at every start, write what the game's code looks like to BepInEx/MegabonkAP-probe.txt. "
                + "It reads names only and changes nothing. Send that file along when something does not work.");

            CheckList list = CheckList.Load();
            _link = new ArchipelagoLink(list.Game, log)
            {
                Server = server.Value,
                Slot = slot.Value,
                Password = password.Value,
            };
            _tracker = new Tracker(list, _link, log, Path.Combine(Paths.ConfigPath, "MegabonkAP.state.json"))
            {
                Strict = strict.Value,
                Lock = locking.Value,
                Unlock = unlock.Value,
                DeathLinkAllowed = deathLink.Value,
            };
            _tracker.KillRequested += (who, why) =>
            {
                log.Info($"DeathLink: {who} died, so you do too.");
                Hooks.RequestKill();
            };

            Assembly? game = LoadGame(log);
            var finder = new TypeFinder();
            var reader = new GameReader(_tracker, log, finder.Find);

            var harmony = new Harmony(Id);
            int hooked = Hooks.Attach(harmony, reader, finder, log, unlock.Value);
            log.Info($"{Name} {Version} loaded: {hooked} of {Hooks.Wanted(unlock.Value)} hooks attached, "
                + (!strict.Value ? "everything counts" : locking.Value ? "strict rules, locks on" : "strict rules, nothing locked") + ".");

            _mode = Overlay.ParseMode(mode.Value);
            Screen.LoadUnity(log, Path.Combine(Paths.BepInExRootPath, "interop"));
            // a run and the menus each have their own place: what is free in one is covered in the other
            _corner = () => Overlay.ParsePosition(reader.Playing ? corner.Value : menuCorner.Value, reader.Playing ? "MiddleLeft" : "TopCenter");
            Screen? made = null;
            ConnectWindow? connect = null;
            var screen = made = new Screen(log, finder, _corner(), fontSize.Value, width.Value,
                (connectKey.Value + ", " + connectPad.Value, () => connect?.Toggle()),
                (key.Value + ", " + pad.Value, () =>
                {
                    if (connect?.Open == true) return;          // the keys belong to the window while it is open
                    _mode = Overlay.Next(_mode);
                    mode.Value = Overlay.ModeName(_mode);       // remembered for the next start
                    RenderOverlay();
                }),
                (moveKey.Value + ", " + movePad.Value, () =>
                {
                    if (connect?.Open == true) return;
                    ConfigEntry<string> place = reader.Playing ? corner : menuCorner;
                    place.Value = Overlay.NextPosition(_corner());  // remembered for the next start
                    if (made != null) made.Corner = _corner();
                }));
            _screen = screen;
            _list = list;
            _slot = slot;
            bool none(string s) => s.Trim().Length == 0 || s.Trim().Equals("none", StringComparison.OrdinalIgnoreCase);
            string name(string keyValue, string padValue, string usual, string usualName)
            {
                string padName = padValue.Replace(" ", "").Equals(usual, StringComparison.OrdinalIgnoreCase) ? usualName : padValue.Trim();
                return string.Join(" or ", new[] { none(keyValue) ? null : keyValue.Trim(), none(padValue) ? null : padName }.Where(n => n != null));
            }
            _keyName = name(key.Value, pad.Value, "JoystickButton8+JoystickButton9", "both sticks");
            _moveKeyName = name(moveKey.Value, movePad.Value, "JoystickButton8+JoystickButton4", "left stick + LB");
            _connectKeyName = name(connectKey.Value, connectPad.Value, "JoystickButton8+JoystickButton5", "left stick + RB");

            // the window for typing the server, slot and password: a panel of its own, in front of the tracker
            var window = new Screen(log, finder, "MiddleCenter", fontSize.Value + 2, Math.Max(width.Value, 760))
            {
                Title = "Connection window", Order = 30010, Opacity = 0.94f, Every = 0,
            };
            ArchipelagoLink link = _link;
            Tracker tracker = _tracker;
            connect = new ConnectWindow(log, new Keyboard(log, finder.Find), window,
                inMenu: () => !reader.Playing,
                current: () => new ConnectWindow.Target(server.Value, slot.Value, password.Value),
                connect: target =>
                {
                    server.Value = target.Server;               // written to the settings file: remembered for the next start
                    slot.Value = target.Slot;
                    password.Value = target.Password;
                    _connecting = true;
                    // dropping the old connection and making the new one can take seconds: never on the game's own thread
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        try
                        {
                            link.Use(target.Server, target.Slot, target.Password);
                            Tick(wait: true);
                        }
                        catch (Exception problem) { Log.LogWarning($"Archipelago: {problem.Message}"); }
                        finally { _connecting = false; }
                    });
                },
                state: () => new ConnectWindow.State(link.Connected, _connecting, link.LastProblem),
                say: text => tracker.Say(text),
                key: connectKey.Value.Trim().Length == 0 || connectKey.Value.Trim().Equals("none", StringComparison.OrdinalIgnoreCase) ? null : connectKey.Value.Trim());
            Hooks.Typing = () => connect.Open;
            Hooks.AttachFrames(harmony, () =>
            {
                screen.Pump();
                connect.Pump();
                window.Pump();
            }, finder, log);
            // the text is made away from the game's thread; the game's thread only puts it on screen
            _overlayTimer = new Timer(_ => RenderOverlay(), null, TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(400));

            if (probe.Value && game != null) WriteProbe(game, log);

            if (string.IsNullOrWhiteSpace(slot.Value))
                log.Warn($"No slot name is set. Press {(_connectKeyName.Length > 0 ? _connectKeyName : "the connect key")} in the game's menus to type it in, "
                    + $"or put it in {Path.Combine(Paths.ConfigPath, Id + ".cfg")} and start the game again.");

            // connecting can take seconds, so it never happens on the game's own thread
            _timer = new Timer(_ => Tick(), null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10));
        }

        public override bool Unload()
        {
            _timer?.Dispose();
            _overlayTimer?.Dispose();
            _link?.Dispose();
            return true;
        }

        /// <summary>wait: when a try is still running, wait for it and then try again, instead of leaving it at that.</summary>
        private void Tick(bool wait = false)
        {
            while (Interlocked.Exchange(ref _busy, 1) == 1)             // the last try is still running
            {
                if (!wait) return;
                Thread.Sleep(50);
            }
            try
            {
                if (_link == null) return;
                bool connected = _link.EnsureConnected();
                _tracker?.ConnectionSeen(connected);
                if (connected) _tracker?.Flush();
            }
            catch (Exception problem)
            {
                Log.LogWarning($"Archipelago: {problem.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
            }
        }

        private Screen? _screen;
        private CheckList? _list;
        private ConfigEntry<string>? _slot;
        private volatile bool _connecting;  // the connection window asked for a connection that has not come to anything yet
        private string _keyName = "";
        private string _moveKeyName = "";
        private string _connectKeyName = "";
        private Func<string>? _corner;      // where the overlay belongs right now

        private void RenderOverlay()
        {
            Screen? screen = _screen;
            if (screen == null || _tracker == null || _list == null) return;
            try
            {
                // the hints name the keys only once they are known to work; hidden stays hidden
                string? hint = screen.KeyWorks && _keyName.Length > 0 ? _keyName : null;
                string? moveHint = screen.KeyWorks && _moveKeyName.Length > 0 ? _moveKeyName : null;
                if (_corner != null) screen.Corner = _corner();
                string? connectHint = screen.KeyWorks && _connectKeyName.Length > 0 ? _connectKeyName : null;
                bool slotSet = !string.IsNullOrWhiteSpace(_slot?.Value);
                screen.Text = Overlay.Render(_tracker.Look(), _list, _mode, DateTime.UtcNow, slotSet, hint, moveHint, connectHint);
            }
            catch (Exception problem)
            {
                Log.LogWarning($"Overlay: the text could not be made: {problem.Message}");
            }
        }

        /// <summary>
        /// The plugin names no game type, so nothing has loaded the game's code yet. BepInEx keeps
        /// its generated copy as BepInEx/interop/Assembly-CSharp.dll.
        /// </summary>
        private static Assembly? LoadGame(ILog log)
        {
            Assembly? loaded = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Assembly-CSharp");
            if (loaded != null) return loaded;
            try { return Assembly.Load("Assembly-CSharp"); }
            catch (Exception) { /* try the file */ }
            string file = Path.Combine(Paths.BepInExRootPath, "interop", "Assembly-CSharp.dll");
            try { return Assembly.LoadFrom(file); }
            catch (Exception problem)
            {
                log.Warn($"The game's code could not be loaded from {file}: {problem.Message}. No hook can attach.");
                return null;
            }
        }

        private static void WriteProbe(Assembly game, ILog log)
        {
            string file = Path.Combine(Paths.BepInExRootPath, "MegabonkAP-probe.txt");
            try
            {
                File.WriteAllText(file, Probe.Report(Probe.TypesOf(game)));
                log.Info($"Probe written to {file}");
            }
            catch (Exception problem)
            {
                log.Warn($"The probe could not be written to {file}: {problem.Message}");
            }
        }

        private sealed class BepLog : ILog
        {
            private readonly ManualLogSource _log;
            public BepLog(ManualLogSource log) { _log = log; }
            public void Info(string message) => _log.LogInfo(message);
            public void Warn(string message) => _log.LogWarning(message);
        }
    }
}
