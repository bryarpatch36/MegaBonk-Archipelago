using System;
using System.Linq;
using MegabonkAP.Core;
using Xunit;

namespace MegabonkAP.Tests
{
    /// <summary>Which trap is due when, and that each is carried out exactly once.</summary>
    public class TrapTests
    {
        private readonly CheckList _list = CheckList.Load();
        private readonly FakeLink _link = new();
        private readonly ListLog _log = new();
        private DateTime _now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        private Tracker Start(params string[] items)
        {
            var tracker = new Tracker(_list, _link, _log, null, () => _now);
            _link.Give(new[] { "Character - Fox", "Progressive Forest Tier" }.Concat(items).ToArray());
            return tracker;
        }

        private void Wait(double seconds) => _now = _now.AddSeconds(seconds);

        [Fact]
        public void EveryTrapItemOfTheWorldHasAnEffectTheModKnows()
        {
            string[] known = { "miniboss", "swarm", "pack", "poison", "slow", "freeze" };
            Assert.Equal(6, _list.Traps.Count);
            foreach (string effect in _list.Traps.Values) Assert.Contains(effect, known);
        }

        [Fact]
        public void ATrapWaitsForARunAndThenForTheRunToGetGoing()
        {
            Tracker tracker = Start("Trap - Slow");
            Assert.Null(tracker.NextTrap());                        // in the menus
            Assert.Equal(1, tracker.Look().TrapsWaiting);

            tracker.RunStarted("Fox", "Forest", 1);
            Assert.Null(tracker.NextTrap());                        // the run has only just begun
            Wait(Tracker.TrapDelay.TotalSeconds + 1);
            Tracker.Trap? trap = tracker.NextTrap();
            Assert.NotNull(trap);
            Assert.Equal("Trap - Slow", trap!.Item);
            Assert.Equal("slow", trap.Effect);
            Assert.Equal(3, trap.Position);                         // its place among everything received
        }

        [Fact]
        public void TrapsComeInTheOrderTheyArrivedOnceEachAndApart()
        {
            Tracker tracker = Start("Trap - Slow", "Weapon - Axe", "Trap - Freeze");
            tracker.RunStarted("Fox", "Forest", 1);
            Wait(Tracker.TrapDelay.TotalSeconds + 1);

            Tracker.Trap first = tracker.NextTrap()!;
            Assert.Equal("Trap - Slow", first.Item);
            tracker.TrapDone(first);
            Assert.Null(tracker.NextTrap());                        // the pause between two traps
            Assert.True(_log.Has("Trap sprung: Trap - Slow."));

            Wait(Tracker.TrapGap.TotalSeconds + 1);
            Tracker.Trap second = tracker.NextTrap()!;
            Assert.Equal("Trap - Freeze", second.Item);
            tracker.TrapDone(second);

            Wait(Tracker.TrapGap.TotalSeconds + 1);
            Assert.Null(tracker.NextTrap());
            Assert.Equal(0, tracker.Look().TrapsWaiting);
            Assert.Equal(5, _link.Kept);                            // the server remembers how far this got
        }

        [Fact]
        public void TrapsCarriedOutOnAnotherComputerDoNotComeBack()
        {
            _link.Kept = 4;                                         // Slow (3) and Freeze (4) were done elsewhere
            Tracker tracker = Start("Trap - Slow", "Trap - Freeze", "Trap - Poison");
            tracker.RunStarted("Fox", "Forest", 1);
            Wait(Tracker.TrapDelay.TotalSeconds + 1);
            Tracker.Trap trap = tracker.NextTrap()!;
            Assert.Equal("Trap - Poison", trap.Item);
            Assert.Equal(1, tracker.Look().TrapsWaiting);
        }

        [Fact]
        public void ATrapTheGameCouldNotCarryOutIsSpentAllTheSame()
        {
            Tracker tracker = Start("Trap - Swarm");
            tracker.RunStarted("Fox", "Forest", 1);
            Wait(Tracker.TrapDelay.TotalSeconds + 1);
            Tracker.Trap trap = tracker.NextTrap()!;
            tracker.TrapDone(trap, "SummonerController has no EventSwarm()");
            Wait(Tracker.TrapGap.TotalSeconds + 1);
            Assert.Null(tracker.NextTrap());
            Assert.True(_log.Has("Trap - Swarm did nothing: SummonerController has no EventSwarm()"));
        }

        [Fact]
        public void NoTrapIsCarriedOutBeforeTheServerHasSaidHowFarAnEarlierStartGot()
        {
            _link.Kept = null;                                      // the server has not answered yet
            Tracker tracker = Start("Trap - Slow");
            tracker.RunStarted("Fox", "Forest", 1);
            Wait(Tracker.TrapDelay.TotalSeconds + 1);
            Assert.Null(tracker.NextTrap());

            _link.Kept = 0;
            _link.Announce();
            Assert.NotNull(tracker.NextTrap());
        }
    }
}
