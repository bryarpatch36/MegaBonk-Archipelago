using System;
using System.Collections.Generic;

namespace MegabonkAP.Core
{
    /// <summary>Where the mod writes what it is doing. The plugin sends it to BepInEx's log.</summary>
    public interface ILog
    {
        void Info(string message);
        void Warn(string message);
    }

    /// <summary>
    /// A hint the server holds for this slot: an item, who it is for, the check it sits on and
    /// whose check that is. Mine: the slot connected as.
    /// </summary>
    public sealed record ServerHint(string Item, string Receiver, string Location, string Finder,
        bool Found, bool ItemIsMine, bool LocationIsMine);

    /// <summary>The Archipelago server as the tracker sees it. ArchipelagoLink is the real one.</summary>
    public interface IServerLink
    {
        bool Connected { get; }

        /// <summary>Names the seed and slot connected to, or null before the first connection.</summary>
        string? Session { get; }

        /// <summary>Names of every item received so far, one entry per copy.</summary>
        IReadOnlyList<string> ReceivedItems { get; }

        /// <summary>True when the server already counts this check as done.</summary>
        bool IsChecked(string check);

        /// <summary>Names of every check the server counts as done.</summary>
        IReadOnlyCollection<string> CheckedNames { get; }

        /// <summary>How many checks this seed has.</summary>
        int TotalChecks { get; }

        /// <summary>True when this seed has the check at all (an option may have switched it off).</summary>
        bool Exists(string check);

        /// <summary>Send checks. Returns the ones the server took; the rest stay owed.</summary>
        IReadOnlyCollection<string> Send(IEnumerable<string> checks);

        void SendGoal();
        void SendDeath(string cause);

        /// <summary>An option of the slot as generated ("goal", "death_link", ...), or null.</summary>
        object? SlotValue(string option);

        /// <summary>
        /// How many of the received items have been acted on (traps carried out), as the server
        /// remembers it for this slot: read once after connecting. Null until it has been read.
        /// </summary>
        int? ItemsActedOn { get; }

        /// <summary>Have the server remember how many received items have been acted on. The number only ever goes up.</summary>
        void SetItemsActedOn(int count);

        /// <summary>
        /// Every hint the server holds for this slot, found ones included, as it last said. Null
        /// until it has said so on this connection.
        /// </summary>
        IReadOnlyList<ServerHint>? Hints { get; }

        /// <summary>Raised after connecting and whenever an item or a hint arrives. May come from another thread.</summary>
        event Action? Changed;

        /// <summary>Another player died (DeathLink): who, and why. May come from another thread.</summary>
        event Action<string, string>? DeathReceived;
    }
}
