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
        public void TheSeedCanSetHowSoonAndHowFarApartTrapsCome()
        {
            _link.Slot["trap_delay"] = 30L;
            _link.Slot["trap_gap"] = 60L;
            Tracker tracker = Start("Trap - Slow", "Trap - Freeze");
            tracker.RunStarted("Fox", "Forest", 1);
            Wait(Tracker.TrapDelay.TotalSeconds + 1);
            Assert.Null(tracker.NextTrap());                        // the usual 10 seconds are not enough here
            Wait(20);
            Tracker.Trap first = tracker.NextTrap()!;
            tracker.TrapDone(first);
            Wait(Tracker.TrapGap.TotalSeconds + 1);
            Assert.Null(tracker.NextTrap());
            Wait(45);
            Assert.Equal("Trap - Freeze", tracker.NextTrap()!.Item);
            Assert.True(_log.Has("Trap settings of this seed: trap_delay 30, trap_gap 60."));
        }

        [Fact]
        public void TrapSettingsAreTheUsualOnesForASeedOlderThanTheOptionsAndStayWithinBounds()
        {
            Tracker tracker = Start();
            Assert.Equal(10, tracker.TrapSetting("slow_seconds"));
            Assert.Equal(3, tracker.TrapSetting("freeze_seconds"));
            Assert.Equal(6, tracker.TrapSetting("pack_size"));
            Assert.Equal(20, tracker.TrapSetting("swarm_size"));
            Assert.Equal(7, tracker.TrapSetting("no such setting", 7));

            _link.Slot["trap_slow_seconds"] = 9999L;                // a YAML cannot ask for this, a hand-made seed could
            _link.Slot["trap_pack_size"] = 0L;
            _link.Slot["trap_freeze_seconds"] = "soon";
            Assert.Equal(60, tracker.TrapSetting("slow_seconds"));
            Assert.Equal(1, tracker.TrapSetting("pack_size"));
            Assert.Equal(3, tracker.TrapSetting("freeze_seconds"));
        }

        [Fact]
        public void ALostConnectionInARunKeepsTheSeedsTrapSettings()
        {
            _link.Slot["trap_poison_seconds"] = 20L;
            Tracker tracker = Start();
            Assert.Equal(20, tracker.TrapSetting("poison_seconds"));
            _link.Connected = false;
            Assert.Equal(20, tracker.TrapSetting("poison_seconds"));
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

    /// <summary>What a trap asks the game for, against stand-ins for the game's classes.</summary>
    [Collection("fake game")]
    public class TrapSpringTests
    {
        private readonly CheckList _list = CheckList.Load();
        private readonly FakeLink _link = new();
        private readonly ListLog _log = new();
        private readonly Tracker _tracker;
        private readonly GameReader _reader;
        private readonly FakeGame.MyPlayer _player = new();
        private DateTime _now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        public TrapSpringTests()
        {
            _tracker = new Tracker(_list, _link, _log, null, () => _now);
            var finder = new TypeFinder(() => new[] { typeof(FakeGame.GameManager).Assembly });
            _reader = new GameReader(_tracker, _log, finder.Find) { Now = () => _now };
            FakeGame.GameManager.Instance = new FakeGame.GameManager { player = _player };
            FakeGame.MapController.runConfig = null;
            FakeGame.MapController.inventory = null;
            FakeGame.EnemyManager.Instance = new FakeGame.EnemyManager();
            FakeGame.EnemyManager.Instance.summonerController.stageSummoner.currentEnemies.Add(FakeGame.EEnemy.Goblin);
            FakeGame.DataManager.Instance = new FakeGame.DataManager();
        }

        /// <summary>Give the items, start a run and let the mod take its turns until every trap that is due has been carried out.</summary>
        private void Play(params string[] traps)
        {
            _link.Give(new[] { "Character - Fox", "Progressive Forest Tier" }.Concat(traps).ToArray());
            _tracker.RunStarted("Fox", "Forest", 1);
            for (int i = 0; i < traps.Length; i++)
            {
                _now = _now.AddSeconds(400);                        // past any delay or gap a seed can ask for
                _reader.Frame();
            }
        }

        [Fact]
        public void TheThreeAfflictionsLastAsLongAsUsual()
        {
            Play("Trap - Slow", "Trap - Freeze", "Trap - Poison");
            Assert.Equal(new[] { "slow 10", "freeze 3", "poison 8" }, _player.inventory.statusEffects.Calls);
            Assert.True(_log.Has("Trap sprung: Trap - Poison."));
        }

        [Fact]
        public void TheSeedCanSetHowLongAnAfflictionLasts()
        {
            _link.Slot["trap_slow_seconds"] = 25L;
            _link.Slot["trap_freeze_seconds"] = 1L;
            Play("Trap - Slow", "Trap - Freeze");
            Assert.Equal(new[] { "slow 25", "freeze 1" }, _player.inventory.statusEffects.Calls);
        }

        [Fact]
        public void AnElitePackIsAsLargeAsTheSeedSays()
        {
            Play("Trap - Elite Pack");
            Assert.Equal(6, FakeGame.EnemyManager.Instance!.Spawned.Count);
            Assert.DoesNotContain(FakeGame.EnemyManager.Instance.Spawned, e => e.flag != FakeGame.EEnemyFlag.Elite || !e.forced);

            FakeGame.EnemyManager.Instance.Spawned.Clear();
            _link.Slot["trap_pack_size"] = 11L;
            _link.Give("Trap - Elite Pack");
            _now = _now.AddSeconds(400);
            _reader.Frame();
            Assert.Equal(11, FakeGame.EnemyManager.Instance.Spawned.Count);
        }

        [Fact]
        public void ASwarmOnAStageWithoutOneIsACrowdOfTheSizeTheSeedSays()
        {
            _link.Slot["trap_swarm_size"] = 33L;
            Play("Trap - Swarm");
            Assert.Equal(33, FakeGame.EnemyManager.Instance!.Spawned.Count);
            Assert.DoesNotContain(FakeGame.EnemyManager.Instance.Spawned, e => e.flag != FakeGame.EEnemyFlag.None);
            Assert.True(_log.Has("so a crowd of 33 was called up instead"));
        }
    }
}
