using System;
using System.Linq;
using System.Text;

namespace MegabonkAP.Core
{
    /// <summary>
    /// The connection window's three fields and what typing does to them. Only text in and text
    /// out: ConnectWindow reads the keys and puts the result on the screen.
    /// </summary>
    public sealed class ConnectForm
    {
        public const int Server = 0, Slot = 1, Password = 2;

        /// <summary>The longest a field may get.</summary>
        public const int MaxLength = 120;

        private const string Bad = "#ff8a80", Good = "#9be29b", Dim = "#b8c0cc", Head = "#f2b134";
        private static readonly string[] Labels = { "Server", "Slot", "Password" };

        private readonly string[] _values = { "", "", "" };

        public bool Open { get; private set; }

        /// <summary>The field that takes the typing.</summary>
        public int Focus { get; private set; }

        /// <summary>A line under the fields: what the last try to connect came to.</summary>
        public string Status { get; private set; } = "";

        public bool StatusBad { get; private set; }

        public string ServerText => _values[Server].Trim();
        public string SlotText => _values[Slot].Trim();
        public string PasswordText => _values[Password];

        /// <summary>Open with the settings as they are. Typing starts in the first field that is empty.</summary>
        public void Show(string? server, string? slot, string? password)
        {
            _values[Server] = server ?? "";
            _values[Slot] = slot ?? "";
            _values[Password] = password ?? "";
            Focus = ServerText.Length == 0 ? Server : SlotText.Length == 0 ? Slot : Server;
            Status = "";
            StatusBad = false;
            Open = true;
        }

        public void Close() => Open = false;

        public void Say(string status, bool bad = false)
        {
            Status = status;
            StatusBad = bad;
        }

        /// <summary>Typed text goes into the field in focus: printable characters are added, '\b' takes the last one away.</summary>
        public void Type(string? text)
        {
            if (!Open || string.IsNullOrEmpty(text)) return;
            var value = new StringBuilder(_values[Focus]);
            foreach (char c in text)
            {
                if (c == '\b') { if (value.Length > 0) value.Length--; }
                else if (c >= ' ' && c != (char)127 && value.Length < MaxLength && (Focus != Server || InAddress(c))) value.Append(c);
            }
            _values[Focus] = value.ToString();
        }

        /// <summary>
        /// Whether an address can hold this character: a host name or number, a port, ws:// or
        /// wss:// before it, [ ] round an IPv6 number. Anything else typed into the server field
        /// is a slip (the ' key sits next to Enter) and would only make the address unusable.
        /// </summary>
        private static bool InAddress(char c) => char.IsLetterOrDigit(c) || ".-:/[]_".IndexOf(c) >= 0;

        /// <summary>Add the clipboard's text to the field in focus: its first line, without the spaces around it.</summary>
        public void Paste(string? text)
        {
            string line = (text ?? "").Split('\n', '\r').FirstOrDefault(l => l.Trim().Length > 0) ?? "";
            Type(new string(line.Trim().Where(c => c != '\b').ToArray()));
        }

        public void Next() => Focus = (Focus + 1) % _values.Length;

        public void Previous() => Focus = (Focus + _values.Length - 1) % _values.Length;

        /// <summary>Empty the field in focus.</summary>
        public void Clear() => _values[Focus] = "";

        /// <summary>
        /// Whether the fields can be connected with: a server and a slot name. When not, the
        /// status line says what is missing and the focus goes there.
        /// </summary>
        public bool Ready()
        {
            if (ServerText.Length > 0 && SlotText.Length > 0) return true;
            Focus = ServerText.Length == 0 ? Server : Slot;
            Say(ServerText.Length == 0 ? "Type the server's address first, as on the room page." : "Type your slot name first: the name in your YAML.", bad: true);
            return false;
        }

        /// <summary>
        /// The window's text, in TextMeshPro's rich text. caret: whether the blinking mark is
        /// showing right now. key: the key that closes the window, for the last line.
        /// </summary>
        public string Render(bool caret = true, string? key = null)
        {
            if (!Open) return "";
            var text = new StringBuilder();
            text.Append($"<b><color={Head}>Connect to Archipelago</color></b>\n");
            for (int i = 0; i < _values.Length; i++)
            {
                string shown = i == Password ? new string('*', _values[i].Length) : Overlay.Plain(_values[i]);
                string mark = i == Focus ? $"<color={Head}>></color> " : "   ";
                text.Append($"{mark}<color={Dim}>{Labels[i]}:</color> {shown}");
                if (i == Focus) text.Append(caret ? "_" : " ");
                text.Append('\n');
            }
            if (Status.Length > 0) text.Append($"<color={(StatusBad ? Bad : Good)}>{Overlay.Plain(Status)}</color>\n");
            text.Append($"<size=75%><color={Dim}>Tab: next field  |  Enter: connect  |  Ctrl+V: paste  |  Delete: empty the field  |  "
                + (key != null ? $"{key} or " : "") + "Esc: close\n"
                + "Controller: A connect, B close, X paste, Y next field</color></size>");
            return text.ToString();
        }
    }
}
