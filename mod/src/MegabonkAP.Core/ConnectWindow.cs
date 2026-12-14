using System;

namespace MegabonkAP.Core
{
    /// <summary>
    /// The window for typing the server, the slot name and the password in the game, instead of
    /// in the settings file. It reads the keys, hands them to a ConnectForm, puts the form's text
    /// on a Screen of its own, and asks for a new connection when the player confirms.
    ///
    /// While it is open the game's menus are kept from reacting to the same keys, as far as the
    /// game lets them be (EventSystem.sendNavigationEvents); that is put back when it closes, also
    /// when it closes because something went wrong. It only opens in the menus.
    ///
    /// Toggle() and Pump() must be called from the game's own thread. Pump() may be called
    /// several times in a frame and acts once.
    /// </summary>
    public sealed class ConnectWindow
    {
        /// <summary>What to connect to.</summary>
        public sealed record Target(string Server, string Slot, string Password);

        /// <summary>How the connection stands: connected, still trying, and the last thing that went wrong.</summary>
        public sealed record State(bool Connected, bool Busy, string? Problem);

        private readonly ILog _log;
        private readonly Keyboard _keys;
        private readonly Screen _screen;
        private readonly ConnectForm _form = new();
        private readonly Func<bool> _inMenu;
        private readonly Func<Target> _current;
        private readonly Action<Target> _connect;
        private readonly Func<State> _state;
        private readonly Action<string> _say;
        private readonly string? _key;
        private readonly Func<DateTime> _now;

        private int _lastFrame = -1;
        private DateTime _lastTurn;
        private bool _navigationHeld;       // the menus' keys were switched off by this window
        private bool _waiting;              // a connection was asked for and has not come to anything yet
        private DateTime? _closeAt;
        private int _failures;

        /// <summary>
        /// inMenu: whether the game is in its menus. current: the settings as they are. connect:
        /// take these settings and connect with them; it must return at once. state: how that is
        /// going. say: a line for the player outside the window. key: the key that opens and
        /// closes the window, for the window's last line.
        /// </summary>
        public ConnectWindow(ILog log, Keyboard keys, Screen screen, Func<bool> inMenu, Func<Target> current,
            Action<Target> connect, Func<State> state, Action<string> say, string? key = null, Func<DateTime>? now = null)
        {
            _log = log;
            _keys = keys;
            _screen = screen;
            _inMenu = inMenu;
            _current = current;
            _connect = connect;
            _state = state;
            _say = say;
            _key = key;
            _now = now ?? (() => DateTime.UtcNow);
        }

        public bool Open => _form.Open;

        /// <summary>The form itself, for tests.</summary>
        public ConnectForm Form => _form;

        /// <summary>The key was pressed: open the window, or close it.</summary>
        public void Toggle()
        {
            if (_failures >= 3) return;
            try
            {
                if (_form.Open) { Close(); return; }
                if (!_inMenu())
                {
                    _say("The connection window opens in the menus, not during a run.");
                    return;
                }
                Target now = _current();
                _form.Show(now.Server, now.Slot, now.Password);
                _waiting = false;
                _closeAt = null;
                Draw();
            }
            catch (Exception problem) { Failed(problem); }
        }

        public void Pump()
        {
            if (!_form.Open || _failures >= 3) return;
            try
            {
                if (!NewFrame()) return;
                if (!_inMenu()) { Close(); return; }            // a run began under it

                if (_keys.Navigation == true)
                {
                    _keys.Navigation = false;
                    _navigationHeld = true;
                }
                if (!ReadKeys()) return;                        // closed
                Follow();
                if (_form.Open) Draw();
            }
            catch (Exception problem) { Failed(problem); }
        }

        /// <summary>False when the keys closed the window.</summary>
        private bool ReadKeys()
        {
            string typed = _keys.Typed();
            bool control = _keys.Held("LeftControl") || _keys.Held("RightControl");
            bool shift = _keys.Held("LeftShift") || _keys.Held("RightShift");

            // Ctrl alone does not stop the typing: AltGr, which some keyboards need for @ and the like, counts as Ctrl
            if ((control && _keys.Down("V")) || _keys.Down("JoystickButton2")) _form.Paste(_keys.Clipboard());
            else _form.Type(typed);

            if (_keys.Down("Tab")) { if (shift) _form.Previous(); else _form.Next(); }
            if (_keys.Down("DownArrow") || _keys.Down("JoystickButton3")) _form.Next();
            if (_keys.Down("UpArrow")) _form.Previous();
            if (_keys.Down("Delete")) _form.Clear();

            if (_keys.Down("Escape") || _keys.Down("JoystickButton1"))
            {
                Close();
                return false;
            }
            if (_keys.Down("Return") || _keys.Down("KeypadEnter") || _keys.Down("JoystickButton0")) Submit();
            return true;
        }

        private void Submit()
        {
            if (_waiting || !_form.Ready()) return;
            var target = new Target(_form.ServerText, _form.SlotText, _form.PasswordText);
            _form.Say($"Connecting to {target.Server} as {target.Slot}...");
            _waiting = true;
            _closeAt = null;
            _connect(target);
        }

        /// <summary>Say how the connection that was asked for turned out; a moment after it worked, close.</summary>
        private void Follow()
        {
            DateTime now = _now();
            if (_waiting)
            {
                State state = _state();
                if (state.Busy) return;
                _waiting = false;
                if (state.Connected)
                {
                    _form.Say($"Connected as {_form.SlotText}. These settings are saved.");
                    _closeAt = now.AddSeconds(2);
                }
                else _form.Say(state.Problem ?? "Could not connect. BepInEx/LogOutput.log may say why.", bad: true);
            }
            if (_closeAt != null && now >= _closeAt) Close();
        }

        private void Draw() => _screen.Text = _form.Render(caret: _now().Millisecond < 500, key: _key);

        private void Close()
        {
            _form.Close();
            _waiting = false;
            _closeAt = null;
            _screen.Text = "";
            if (!_navigationHeld) return;
            _navigationHeld = false;
            _keys.Navigation = true;
        }

        /// <summary>
        /// True once per frame. Several of the game's methods give the mod a turn in the same
        /// frame, and what was typed in a frame must be taken once.
        /// </summary>
        private bool NewFrame()
        {
            int? frame = _keys.Frame();
            if (frame != null)
            {
                if (frame.Value == _lastFrame) return false;
                _lastFrame = frame.Value;
                return true;
            }
            DateTime now = _now();                      // no frame count: turns closer than this are one frame
            if (Math.Abs((now - _lastTurn).TotalMilliseconds) < 4) return false;
            _lastTurn = now;
            return true;
        }

        private void Failed(Exception problem)
        {
            _failures++;
            try { Close(); }
            catch (Exception) { _form.Close(); }
            Exception cause = problem.GetBaseException();
            _log.Warn($"Connection window: {cause.GetType().Name}: {cause.Message}."
                + (_failures >= 3 ? " It is switched off after three failures; use the settings file." : " It was closed."));
        }
    }
}
