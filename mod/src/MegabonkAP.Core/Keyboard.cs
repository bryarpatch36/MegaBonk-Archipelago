using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

namespace MegabonkAP.Core
{
    /// <summary>
    /// The keys and the typed text, read from Unity by name like everything else: Input.GetKeyDown
    /// and GetKey, Input.inputString, Time.frameCount, GUIUtility.systemCopyBuffer and the
    /// EventSystem's sendNavigationEvents. Whatever is missing is said once in the log and done
    /// without. Call it from the game's own thread only.
    /// </summary>
    public sealed class Keyboard
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly ILog _log;
        private readonly Func<string, Type?> _find;
        private readonly HashSet<string> _said = new();
        private readonly Dictionary<string, object?> _codes = new(StringComparer.OrdinalIgnoreCase);

        private bool _looked;
        private Type? _keyCode;
        private MethodInfo? _keyDown;
        private MethodInfo? _keyHeld;
        private bool _poll;             // Input.inputString is not there, or stays empty: the keys are asked one by one
        private int _silent;            // frames in which keys went down and inputString had nothing

        /// <summary>findType: finds a Unity type by its full name.</summary>
        public Keyboard(ILog log, Func<string, Type?> findType)
        {
            _log = log;
            _find = findType;
        }

        /// <summary>Whether single keys can be read at all.</summary>
        public bool Works
        {
            get { Look(); return _keyDown != null && _keyHeld != null; }
        }

        /// <summary>Whether the typed text comes from asking each key in turn (a US keyboard is assumed then).</summary>
        public bool Polling => _poll;

        /// <summary>Unity's count of frames (Time.frameCount), or null when it cannot be read.</summary>
        public int? Frame() => Dyn.GetStatic(_find("UnityEngine.Time"), "frameCount") as int?;

        /// <summary>The key went down in this frame. key: a Unity key name ("Return", "JoystickButton0").</summary>
        public bool Down(string key) => Ask(_keyDown, key);

        /// <summary>The key is being held.</summary>
        public bool Held(string key) => Ask(_keyHeld, key);

        /// <summary>
        /// A key setting was pressed in this frame: alternatives separated by commas, each one key
        /// or several joined by + of which all are held and one went down just now.
        /// </summary>
        public bool Pressed(string setting)
        {
            foreach (string alternative in setting.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string[] keys = alternative.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (keys.Length > 0 && keys.All(Held) && keys.Any(Down)) return true;
            }
            return false;
        }

        /// <summary>
        /// What was typed in this frame: printable characters, and '\b' for each backspace. The
        /// same text for every call within one frame, so ask once per frame.
        /// </summary>
        public string Typed()
        {
            Look();
            string polled = "";
            if (!_poll)
            {
                Type? input = _find("UnityEngine.Input");
                if (input == null || !Dyn.Has(input, "inputString"))
                {
                    _poll = true;
                    Once("Typing: the game has no Input.inputString, so each key is asked for in turn (a US keyboard is assumed).");
                }
                else
                {
                    string text = Dyn.GetStatic(input, "inputString") as string ?? "";
                    if (text.Length > 0) { _silent = 0; return Clean(text); }
                    // keys went down and nothing was typed: after a few such frames stop trusting it
                    polled = Poll();
                    if (polled.Length == 0) return "";
                    if (++_silent < 3) return "";
                    _poll = true;
                    Once("Typing: Input.inputString stays empty in this game, so each key is asked for in turn (a US keyboard is assumed).");
                    return polled;
                }
            }
            return Poll();
        }

        /// <summary>The text on the clipboard, or null when the game has no way to read it.</summary>
        public string? Clipboard()
        {
            Type? utility = _find("UnityEngine.GUIUtility");
            if (utility == null || !Dyn.Has(utility, "systemCopyBuffer"))
            {
                Once("Pasting: the game has no GUIUtility.systemCopyBuffer, so nothing can be pasted.");
                return null;
            }
            return Dyn.GetStatic(utility, "systemCopyBuffer") as string ?? "";
        }

        /// <summary>
        /// Whether the game's menus are moved and clicked by keys and buttons
        /// (EventSystem.current.sendNavigationEvents), or null when that cannot be read. The mouse is not affected.
        /// </summary>
        public bool? Navigation
        {
            get => Dyn.Get(EventSystem(), "sendNavigationEvents") as bool?;
            set
            {
                object? system = EventSystem();
                if (value == null || system == null) return;
                if (!Dyn.Set(system, "sendNavigationEvents", value.Value))
                    Once("The game's menus cannot be kept from reacting to the keys (EventSystem.sendNavigationEvents cannot be set).");
            }
        }

        private object? EventSystem()
        {
            object? system = Dyn.GetStatic(_find("UnityEngine.EventSystems.EventSystem"), "current");
            return Dyn.Alive(system) ? system : null;
        }

        // ------------------------------------------------------------------ inside

        private void Look()
        {
            if (_looked) return;
            _looked = true;
            try
            {
                _keyCode = _find("UnityEngine.KeyCode");
                Type? input = _find("UnityEngine.Input");
                if (_keyCode == null || input == null || !_keyCode.IsEnum)
                {
                    Once("Keys cannot be read: the game has no " + (input == null ? "UnityEngine.Input." : "UnityEngine.KeyCode."));
                    return;
                }
                MethodInfo? Reader(string name) => input.GetMethods(Any)
                    .FirstOrDefault(m => m.Name == name && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == _keyCode);
                _keyDown = Reader("GetKeyDown");
                _keyHeld = Reader("GetKey");
                if (_keyDown == null || _keyHeld == null) Once("Keys cannot be read: Input has no GetKeyDown(KeyCode) and GetKey(KeyCode).");
            }
            catch (Exception problem)
            {
                _keyDown = null;
                Once($"Keys cannot be read ({problem.GetBaseException().Message}).");
            }
        }

        private bool Ask(MethodInfo? reader, string key)
        {
            Look();
            if (reader == null || _keyCode == null) return false;
            if (!_codes.TryGetValue(key, out object? code))
            {
                try { code = Enum.Parse(_keyCode, key, ignoreCase: true); }
                catch (Exception) { code = null; }      // not a key of this game: it is simply never pressed
                _codes[key] = code;
            }
            if (code == null) return false;
            try { return reader.Invoke(null, new[] { code }) is bool yes && yes; }
            catch (Exception) { return false; }
        }

        private static string Clean(string text)
        {
            var kept = new StringBuilder();
            foreach (char c in text)
                if (c == '\b' || (c >= ' ' && c != (char)127)) kept.Append(c);
            return kept.ToString();
        }

        /// <summary>The keys that type something, as a US keyboard has them: the key's name, what it types, and with Shift.</summary>
        private static readonly (string key, char plain, char shifted)[] Typing = MakeTyping();

        private static (string, char, char)[] MakeTyping()
        {
            var keys = new List<(string, char, char)>();
            for (char c = 'a'; c <= 'z'; c++) keys.Add((char.ToUpperInvariant(c).ToString(), c, char.ToUpperInvariant(c)));
            const string overDigits = ")!@#$%^&*(";
            for (int i = 0; i <= 9; i++)
            {
                keys.Add(("Alpha" + i, (char)('0' + i), overDigits[i]));
                keys.Add(("Keypad" + i, (char)('0' + i), (char)('0' + i)));
            }
            keys.AddRange(new[]
            {
                ("Space", ' ', ' '), ("Period", '.', '>'), ("KeypadPeriod", '.', '.'), ("Comma", ',', '<'), ("Minus", '-', '_'),
                ("KeypadMinus", '-', '-'), ("Equals", '=', '+'), ("Semicolon", ';', ':'), ("Slash", '/', '?'), ("Quote", '\'', '"'),
                ("LeftBracket", '[', '{'), ("RightBracket", ']', '}'), ("Backslash", '\\', '|'), ("BackQuote", '`', '~'),
            });
            return keys.ToArray();
        }

        private string Poll()
        {
            if (Held("LeftControl") || Held("RightControl") || Held("LeftAlt") || Held("RightAlt")) return Down("Backspace") ? "\b" : "";
            bool shift = Held("LeftShift") || Held("RightShift");
            var typed = new StringBuilder();
            foreach ((string key, char plain, char shifted) in Typing)
                if (Down(key)) typed.Append(shift ? shifted : plain);
            if (Down("Backspace")) typed.Append('\b');
            return typed.ToString();
        }

        private void Once(string message)
        {
            if (_said.Add(message)) _log.Warn(message);
        }
    }
}
