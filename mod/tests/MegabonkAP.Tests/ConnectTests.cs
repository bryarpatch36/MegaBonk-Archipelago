using System;
using System.Collections.Generic;
using System.Linq;
using MegabonkAP.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using Xunit;

namespace MegabonkAP.Tests
{
    /// <summary>The connection window's fields: what typing, pasting and moving between them does.</summary>
    public class ConnectFormTests
    {
        private static string Plain(string text) => System.Text.RegularExpressions.Regex.Replace(text, "<[^>]+>", "");

        [Fact]
        public void TypingStartsInTheFirstEmptyField()
        {
            var form = new ConnectForm();
            form.Show("archipelago.gg:38281", "", "");
            Assert.Equal(ConnectForm.Slot, form.Focus);
            form.Show("", "", "");
            Assert.Equal(ConnectForm.Server, form.Focus);
            form.Show("archipelago.gg:38281", "Bonker", "");
            Assert.Equal(ConnectForm.Server, form.Focus);              // nothing is missing: the room's address is what changes
        }

        [Fact]
        public void TypedTextGoesIntoTheFieldInFocusAndBackspaceTakesItOut()
        {
            var form = new ConnectForm();
            form.Show("", "", "");
            form.Type("archipelago.gg:5123x\b4");
            form.Next();
            form.Type("Bonker");
            form.Type("\b\b\b\b\b\b\b\b");                              // more than there is
            form.Type("Sir Oofie");
            Assert.Equal("archipelago.gg:51234", form.ServerText);
            Assert.Equal("Sir Oofie", form.SlotText);
            Assert.Equal("", form.PasswordText);
        }

        [Fact]
        public void TheServerFieldOnlyTakesWhatAnAddressCanHold()
        {
            var form = new ConnectForm();
            form.Show("", "", "");
            form.Type("localhost:38281'");                             // as typed on the real game: ' sits next to Enter
            Assert.Equal("localhost:38281", form.ServerText);
            form.Clear();
            form.Type("wss://my-room.example_1.org:443 \"#;");
            Assert.Equal("wss://my-room.example_1.org:443", form.ServerText);
            form.Clear();
            form.Paste("  [::1]:38281'  ");
            Assert.Equal("[::1]:38281", form.ServerText);
            form.Next();
            form.Type("Bonk'er #1");                                    // a slot name and a password may hold anything
            form.Next();
            form.Type("it's \"secret\"");
            Assert.Equal("Bonk'er #1", form.SlotText);
            Assert.Equal("it's \"secret\"", form.PasswordText);
        }

        [Fact]
        public void TheFieldsGoRoundBothWays()
        {
            var form = new ConnectForm();
            form.Show("a", "b", "c");
            form.Next(); form.Next();
            Assert.Equal(ConnectForm.Password, form.Focus);
            form.Next();
            Assert.Equal(ConnectForm.Server, form.Focus);
            form.Previous();
            Assert.Equal(ConnectForm.Password, form.Focus);
        }

        [Fact]
        public void ControlCharactersAreNotTypedAndAFieldHasAnEnd()
        {
            var form = new ConnectForm();
            form.Show("", "", "");
            form.Type("a\n\r\t\u0016b" + (char)127);
            Assert.Equal("ab", form.ServerText);
            form.Type(new string('x', 500));
            Assert.Equal(ConnectForm.MaxLength, form.ServerText.Length);
        }

        [Fact]
        public void PastingTakesTheFirstLineWithoutTheSpacesAroundIt()
        {
            var form = new ConnectForm();
            form.Show("", "", "");
            form.Paste("\n  archipelago.gg:51234 \r\nsomething else");
            Assert.Equal("archipelago.gg:51234", form.ServerText);
            form.Paste(null);
            Assert.Equal("archipelago.gg:51234", form.ServerText);
            form.Clear();
            Assert.Equal("", form.ServerText);
        }

        [Fact]
        public void ItWillNotConnectWithoutAServerAndASlotAndSaysWhichIsMissing()
        {
            var form = new ConnectForm();
            form.Show("archipelago.gg:38281", "  ", "");
            form.Previous();                                            // the password
            Assert.False(form.Ready());
            Assert.Equal(ConnectForm.Slot, form.Focus);
            Assert.True(form.StatusBad);
            Assert.Contains("slot name", form.Status);
            form.Type("Bonker");
            Assert.True(form.Ready());
        }

        [Fact]
        public void TheTextShowsTheFieldsMarksTheOneInFocusAndHidesThePassword()
        {
            var form = new ConnectForm();
            form.Show("archipelago.gg:38281", "Bonker", "hunter2");
            form.Next();
            string[] lines = Plain(form.Render(caret: true, key: "F9")).Split('\n');
            Assert.Equal("Connect to Archipelago", lines[0]);
            Assert.Equal("   Server: archipelago.gg:38281", lines[1]);
            Assert.Equal("> Slot: Bonker_", lines[2]);
            Assert.Equal("   Password: *******", lines[3]);
            Assert.Contains("F9 or Esc: close", lines[4]);
            Assert.DoesNotContain("hunter2", form.Render());
            Assert.Equal("> Slot: Bonker ", Plain(form.Render(caret: false)).Split('\n')[2]);
            form.Close();
            Assert.Equal("", form.Render());
        }

        [Fact]
        public void TheTrackerNamesTheKeyWhileThereIsNoConnectionAndNoRun()
        {
            CheckList list = CheckList.Load();
            var link = new FakeLink { Connected = false };
            var tracker = new Tracker(list, link, new ListLog());
            DateTime now = DateTime.UtcNow;
            Assert.Equal("Archipelago  no slot name set  F9: type the server and slot",
                Plain(Overlay.Render(tracker.Look(), list, Overlay.Compact, now, slotSet: false, connectKey: "F9")));
            Assert.Equal("Archipelago  not connected  F9: type the server and slot",
                Plain(Overlay.Render(tracker.Look(), list, Overlay.Compact, now, connectKey: "F9")));
            tracker.RunStarted("Fox", "Forest", 1);                     // the window does not open in a run
            Assert.StartsWith("Archipelago  not connected\n", Plain(Overlay.Render(tracker.Look(), list, Overlay.Compact, now, connectKey: "F9")));

            link.Connected = true;
            link.Give("Character - Fox");
            Assert.DoesNotContain("F9", Overlay.Render(tracker.Look(), list, Overlay.Compact, now, connectKey: "F9"));
        }

        [Fact]
        public void WhatIsTypedCannotFormatTheWindow()
        {
            var form = new ConnectForm();
            form.Show("", "", "");
            form.Next();                                                // a slot name may hold anything
            form.Type("<size=900%>x");
            Assert.Contains("<noparse><size=900%>x</noparse>", form.Render());
            form.Show("<b>from the settings file", "", "");             // and so may a server the file was edited to
            Assert.Contains("<noparse><b>from the settings file</noparse>", form.Render());
        }
    }

    /// <summary>Keys and typed text, read from the stand-in Unity by name.</summary>
    [Collection("fake unity")]
    public class KeyboardTests
    {
        private readonly ListLog _log = new();
        private static readonly TypeFinder Finder = new(() => new[] { typeof(GameObject).Assembly });

        public KeyboardTests()
        {
            Input.Down.Clear();
            Input.Held.Clear();
            Input.inputString = "";
            GUIUtility.systemCopyBuffer = "";
            EventSystem.current = null;
        }

        private Keyboard Make() => new(_log, Finder.Find);

        /// <summary>A keyboard in a game that has no Input.inputString.</summary>
        private Keyboard MakeWithoutText() =>
            new(_log, name => name == "UnityEngine.Input" ? typeof(InputWithoutText) : Finder.Find(name));

        [Fact]
        public void KeysAreAskedByNameAndAnUnknownNameIsNeverPressed()
        {
            Keyboard keys = Make();
            Assert.True(keys.Works);
            Input.Down.Add(KeyCode.Return);
            Input.Held.Add(KeyCode.LeftShift);
            Assert.True(keys.Down("Return"));
            Assert.True(keys.Down("return"));
            Assert.False(keys.Down("LeftShift"));
            Assert.True(keys.Held("LeftShift"));
            Assert.False(keys.Down("NoSuchKey"));
        }

        [Fact]
        public void AChordIsPressedWhenAllAreHeldAndOneWentDown()
        {
            Keyboard keys = Make();
            const string setting = "F9, JoystickButton8+JoystickButton5";
            Assert.False(keys.Pressed(setting));
            Input.Down.Add(KeyCode.JoystickButton5);
            Assert.False(keys.Pressed(setting));                        // the stick is not held
            Input.Held.Add(KeyCode.JoystickButton8);
            Assert.True(keys.Pressed(setting));
            Input.Down.Clear();
            Input.Held.Add(KeyCode.JoystickButton5);
            Assert.False(keys.Pressed(setting));                        // both held, nothing new
            Input.Down.Add(KeyCode.F9);
            Assert.True(keys.Pressed(setting));
            Assert.False(keys.Pressed("None"));
        }

        [Fact]
        public void TypedTextComesFromTheGamesOwnInputStringWithoutControlCharacters()
        {
            Keyboard keys = Make();
            Input.inputString = "aB:\b\n\u0016";
            Assert.Equal("aB:\b", keys.Typed());
            Assert.False(keys.Polling);
        }

        [Fact]
        public void WithoutAnInputStringEachKeyIsAskedForInTurn()
        {
            Keyboard keys = MakeWithoutText();
            Input.Down.UnionWith(new[] { KeyCode.A, KeyCode.Alpha1, KeyCode.Period });
            Assert.Equal("a1.", keys.Typed());
            Assert.True(keys.Polling);
            Assert.Equal(1, _log.Count("no Input.inputString"));

            Input.Down.Clear();
            Input.Held.Add(KeyCode.LeftShift);
            Input.Down.UnionWith(new[] { KeyCode.B, KeyCode.Semicolon, KeyCode.Alpha8, KeyCode.Minus });
            Assert.Equal("B*_:", string.Concat(keys.Typed().OrderBy(c => "B*_:".IndexOf(c))));

            Input.Down.Clear();
            Input.Held.Clear();
            Input.Down.Add(KeyCode.Backspace);
            Assert.Equal("\b", keys.Typed());

            Input.Held.Add(KeyCode.LeftControl);                        // Ctrl+V types no v
            Input.Down.Clear();
            Input.Down.Add(KeyCode.V);
            Assert.Equal("", keys.Typed());
        }

        [Fact]
        public void AnInputStringThatStaysEmptyIsGivenUpOnAfterAFewKeys()
        {
            Keyboard keys = Make();
            Input.Down.Add(KeyCode.A);
            Assert.Equal("", keys.Typed());
            Assert.Equal("", keys.Typed());
            Assert.Equal("a", keys.Typed());                            // the third key press with nothing typed
            Assert.True(keys.Polling);
            Assert.True(_log.Has("Input.inputString stays empty"));
        }

        [Fact]
        public void TheClipboardAndTheFrameCountAreRead()
        {
            Keyboard keys = Make();
            GUIUtility.systemCopyBuffer = "archipelago.gg:51234";
            Assert.Equal("archipelago.gg:51234", keys.Clipboard());
            Time.frameCount = 77;
            Assert.Equal(77, keys.Frame());

            var bare = new Keyboard(_log, _ => null);                   // a game with none of it
            Assert.Null(bare.Clipboard());
            Assert.Null(bare.Frame());
            Assert.False(bare.Works);
            Assert.False(bare.Down("Return"));
            Assert.Null(bare.Navigation);
            bare.Navigation = false;                                    // nothing to set: no error
            Assert.Equal(1, _log.Count("nothing can be pasted"));
        }

        [Fact]
        public void TheMenusKeysCanBeSwitchedOffAndOn()
        {
            Keyboard keys = Make();
            Assert.Null(keys.Navigation);                               // no event system yet
            EventSystem.current = new EventSystem();
            Assert.True(keys.Navigation);
            keys.Navigation = false;
            Assert.False(EventSystem.current.sendNavigationEvents);
            keys.Navigation = true;
            Assert.True(EventSystem.current.sendNavigationEvents);
        }
    }

    /// <summary>The connection window as a whole, against the stand-in Unity.</summary>
    [Collection("fake unity")]
    public class ConnectWindowTests
    {
        private readonly ListLog _log = new();
        private readonly List<ConnectWindow.Target> _asked = new();
        private readonly List<string> _said = new();
        private ConnectWindow.Target _settings = new("archipelago.gg:38281", "", "");
        private ConnectWindow.State _state = new(false, false, null);
        private bool _inMenu = true;
        private DateTime _now = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);
        private readonly Screen _screen;
        private readonly ConnectWindow _window;

        public ConnectWindowTests()
        {
            GameObject.All.Clear();
            GameObject.Broken = false;
            UnityEngine.Object.Kept.Clear();
            Input.Down.Clear();
            Input.Held.Clear();
            Input.inputString = "";
            GUIUtility.systemCopyBuffer = "";
            Time.frameCount = 1000;
            EventSystem.current = new EventSystem();

            var finder = new TypeFinder(() => new[] { typeof(GameObject).Assembly });
            _screen = new Screen(_log, finder, "MiddleCenter", 22, 760) { Title = "Connection window", Order = 30010, Opacity = 0.94f, Every = 0 };
            _window = new ConnectWindow(_log, new Keyboard(_log, finder.Find), _screen, () => _inMenu, () => _settings,
                target => { _asked.Add(target); _state = new(false, true, null); }, () => _state, _said.Add, "F9", () => _now);
        }

        /// <summary>One frame of the game: these keys went down, this was typed, and every hook gave the mod its turn.</summary>
        private void Frame(string typed = "", params KeyCode[] down)
        {
            Time.frameCount++;
            Input.Down.Clear();
            Input.Down.UnionWith(down);
            Input.inputString = typed;
            for (int hook = 0; hook < 3; hook++)                        // several of the game's methods are hooked
            {
                _window.Pump();
                _screen.Pump();
            }
        }

        private static string Shown()
        {
            GameObject? text = GameObject.All.LastOrDefault(o => o.name == "Text");
            string raw = text?.components.OfType<TextMeshProUGUI>().Single().text ?? "";
            return System.Text.RegularExpressions.Regex.Replace(raw, "<[^>]+>", "");
        }

        private static bool OnScreen() => GameObject.All.Any(o => o.name == "MegabonkAP Connection window" && o.active);

        [Fact]
        public void TheKeyOpensItWithTheSettingsAsTheyAreAndClosesItAgain()
        {
            Assert.False(_window.Open);
            _window.Toggle();
            Frame();
            Assert.True(_window.Open);
            Assert.True(OnScreen());
            Assert.Contains("   Server: archipelago.gg:38281", Shown());
            Assert.Contains("> Slot: ", Shown());                       // the empty field takes the typing
            GameObject root = GameObject.All.Single(o => o.name == "MegabonkAP Connection window");
            Assert.Equal(30010, root.components.OfType<Canvas>().Single().sortingOrder);    // in front of the tracker

            _window.Toggle();
            Frame();
            Assert.False(_window.Open);
            Assert.False(OnScreen());
        }

        [Fact]
        public void ItDoesNotOpenDuringARunAndClosesWhenOneBegins()
        {
            _inMenu = false;
            _window.Toggle();
            Assert.False(_window.Open);
            Assert.Single(_said);
            Assert.Contains("opens in the menus", _said[0]);

            _inMenu = true;
            _window.Toggle();
            Frame();
            _inMenu = false;
            Frame();
            Assert.False(_window.Open);
            Assert.True(EventSystem.current!.sendNavigationEvents);
        }

        [Fact]
        public void WhatIsTypedInAFrameIsTakenOnceHoweverManyHooksFire()
        {
            _window.Toggle();
            Frame("B");
            Frame("on");
            Frame("ker");
            Assert.Equal("Bonker", _window.Form.SlotText);
            Assert.Contains("> Slot: Bonker", Shown());
        }

        [Fact]
        public void TabAndTheArrowsMoveBetweenTheFieldsAndDeleteEmptiesOne()
        {
            _window.Toggle();
            Frame("", KeyCode.Tab);
            Assert.Equal(ConnectForm.Password, _window.Form.Focus);
            Frame("", KeyCode.UpArrow);
            Assert.Equal(ConnectForm.Slot, _window.Form.Focus);
            Frame("", KeyCode.DownArrow);
            Frame("", KeyCode.JoystickButton3);                         // Y on a controller
            Assert.Equal(ConnectForm.Server, _window.Form.Focus);
            Input.Held.Add(KeyCode.LeftShift);
            Frame("", KeyCode.Tab);
            Assert.Equal(ConnectForm.Password, _window.Form.Focus);
            Input.Held.Clear();
            Frame("", KeyCode.Tab);
            Frame("", KeyCode.Delete);
            Assert.Equal("", _window.Form.ServerText);
        }

        [Fact]
        public void CtrlVPastesAndTypesNoV()
        {
            GUIUtility.systemCopyBuffer = "Bonker\n";
            _window.Toggle();
            Input.Held.Add(KeyCode.LeftControl);
            Frame("\u0016", KeyCode.V);
            Assert.Equal("Bonker", _window.Form.SlotText);
            Input.Held.Clear();
            Frame("", KeyCode.JoystickButton2);                         // X on a controller
            Assert.Equal("BonkerBonker", _window.Form.SlotText);
        }

        [Fact]
        public void EnterAsksForAConnectionWithWhatWasTypedAndSaysHowItWent()
        {
            _window.Toggle();
            Frame("Bonker");
            Frame("\n", KeyCode.Return);
            Assert.Equal(new[] { new ConnectWindow.Target("archipelago.gg:38281", "Bonker", "") }, _asked);
            Assert.Contains("Connecting to archipelago.gg:38281 as Bonker...", Shown());

            Frame("\n", KeyCode.Return);                                // impatient: still one try
            Assert.Single(_asked);

            _state = new(false, false, "Could not connect to archipelago.gg:38281 as Bonker: InvalidSlot");
            Frame();
            Assert.Contains("Could not connect to archipelago.gg:38281 as Bonker: InvalidSlot", Shown());
            Assert.True(_window.Form.StatusBad);
            Assert.True(_window.Open);                                  // stays open to be put right

            Frame("\bs");
            Frame("", KeyCode.KeypadEnter);
            Assert.Equal("Bonkes", _asked[1].Slot);
            _state = new(true, false, null);
            Frame();
            Assert.Contains("Connected as Bonkes.", Shown());
            _now = _now.AddSeconds(3);
            Frame();
            Assert.False(_window.Open);                                 // it closes itself a moment after it worked
            Assert.False(OnScreen());
        }

        [Fact]
        public void EnterWithoutASlotNameConnectsNothing()
        {
            _window.Toggle();
            Frame("", KeyCode.JoystickButton0);                         // A on a controller
            Assert.Empty(_asked);
            Assert.Contains("Type your slot name first", Shown());
        }

        [Fact]
        public void TheMenusDoNotReactWhileItIsOpenAndDoAgainAfterEscape()
        {
            Assert.True(EventSystem.current!.sendNavigationEvents);
            _window.Toggle();
            Frame();
            Assert.False(EventSystem.current.sendNavigationEvents);

            EventSystem.current = new EventSystem();                    // a new menu scene brings a new event system
            Frame();
            Assert.False(EventSystem.current.sendNavigationEvents);

            Frame("", KeyCode.Escape);
            Assert.False(_window.Open);
            Assert.True(EventSystem.current.sendNavigationEvents);

            _window.Toggle();
            Frame();
            Frame("", KeyCode.JoystickButton1);                         // B on a controller
            Assert.False(_window.Open);
            Assert.True(EventSystem.current.sendNavigationEvents);
        }

        [Fact]
        public void MenusThatWereAlreadyHeldStillAreLeftThatWay()
        {
            EventSystem.current!.sendNavigationEvents = false;          // the game itself had switched them off
            _window.Toggle();
            Frame();
            Frame("", KeyCode.Escape);
            Assert.False(EventSystem.current.sendNavigationEvents);
        }

        [Fact]
        public void WhenSomethingBreaksItClosesAndGivesTheMenusBack()
        {
            var finder = new TypeFinder(() => new[] { typeof(GameObject).Assembly });
            int calls = 0;
            var window = new ConnectWindow(_log, new Keyboard(_log, finder.Find), _screen, () => true, () => _settings,
                _ => throw new InvalidOperationException("no settings file today"), () => _state, _said.Add, "F9", () => _now);
            for (int i = 0; i < 4; i++)
            {
                window.Toggle();
                if (!window.Open) break;
                calls++;
                Time.frameCount++;
                Input.Down.Clear();
                Input.inputString = "Bonker";
                window.Pump();
                Assert.False(EventSystem.current!.sendNavigationEvents);
                Time.frameCount++;
                Input.inputString = "";
                Input.Down.Add(KeyCode.Return);
                window.Pump();
                Assert.False(window.Open);
                Assert.True(EventSystem.current.sendNavigationEvents);
            }
            Assert.Equal(3, calls);                                     // after three failures the key does nothing
            Assert.Equal(1, _log.Count("switched off after three failures"));
            Assert.True(_log.Has("Connection window: InvalidOperationException: no settings file today."));
        }

        [Fact]
        public void WithoutAFrameCountTurnsCloseTogetherAreOneFrame()
        {
            var finder = new TypeFinder(() => new[] { typeof(GameObject).Assembly });
            var window = new ConnectWindow(_log, new Keyboard(_log, name => name == "UnityEngine.Time" ? null : finder.Find(name)),
                _screen, () => true, () => _settings, _asked.Add, () => _state, _said.Add, "F9", () => _now);
            window.Toggle();
            Input.inputString = "ab";
            window.Pump();
            window.Pump();
            window.Pump();
            Assert.Equal("ab", window.Form.SlotText);
            _now = _now.AddMilliseconds(20);
            window.Pump();
            Assert.Equal("abab", window.Form.SlotText);
        }
    }
}
