using System;
using System.Linq;
using MegabonkAP.Core;
using Xunit;

namespace MegabonkAP.Tests
{
    /// <summary>The hints the server holds for the slot: which are kept, which are announced, and how they are shown.</summary>
    public class HintTests
    {
        private readonly CheckList _list = CheckList.Load();
        private readonly FakeLink _link = new();
        private readonly ListLog _log = new();
        private DateTime _now = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

        private static ServerHint Mine(string item, string location, bool found = false) =>
            new(item, "Bonker", location, "Bonker", found, ItemIsMine: true, LocationIsMine: true);

        private static ServerHint Away(string item, string finder, string location, bool found = false) =>
            new(item, "Bonker", location, finder, found, ItemIsMine: true, LocationIsMine: false);

        private static ServerHint Theirs(string item, string receiver, string location, bool found = false) =>
            new(item, receiver, location, "Bonker", found, ItemIsMine: false, LocationIsMine: true);

        private Tracker Start(params ServerHint[] already)
        {
            _link.HintList?.AddRange(already);
            var tracker = new Tracker(_list, _link, _log, null, () => _now);
            _link.Give("Character - Fox", "Progressive Forest Tier");
            return tracker;
        }

        private string Show(Tracker tracker, int mode) =>
            System.Text.RegularExpressions.Regex.Replace(Overlay.Render(tracker.Look(), _list, mode, _now), "<[^>]+>", "");

        private static string[] Notes(Tracker tracker) => tracker.Look().Notes.Select(n => n.Text).ToArray();

        [Fact]
        public void HintsAlreadyThereAreTakenOverWithoutAWord()
        {
            Tracker tracker = Start(Away("Weapon - Sword", "Alice", "Chest 4"), Theirs("Hookshot", "Alice", "Fox - Reach Level 30"));
            Assert.Equal(2, tracker.Look().Hints.Count);
            Assert.DoesNotContain(Notes(tracker), n => n.StartsWith("Hint"));
            Assert.False(_log.Has("Hint:"));
        }

        [Fact]
        public void ANewHintIsSaidOnceAndKept()
        {
            Tracker tracker = Start();
            _link.Hint(Away("Weapon - Sword", "Alice", "Chest 4"));
            _link.Announce();                                       // the server says the same again
            tracker.Flush();
            Assert.Equal(new[] { "Hint: your Weapon - Sword is in Alice's world, at 'Chest 4'." },
                Notes(tracker).Where(n => n.StartsWith("Hint")).ToArray());
            Assert.Equal(1, _log.Count("Hint: your Weapon - Sword"));
            Assert.Single(tracker.Look().Hints);
        }

        [Fact]
        public void AHintSaysWhoseItemItIsAndWhoseCheck()
        {
            Assert.Equal("your Damage Tome is on your own check 'Fox - Complete a Run'.",
                Tracker.HintText(Mine("Damage Tome", "Fox - Complete a Run")));
            Assert.Equal("Alice's Hookshot is on your check 'Fox - Reach Level 30'.",
                Tracker.HintText(Theirs("Hookshot", "Alice", "Fox - Reach Level 30")));
            Assert.Equal("your Weapon - Sword is in Alice's world, at 'Chest 4'.",
                Tracker.HintText(Away("Weapon - Sword", "Alice", "Chest 4")));
        }

        [Fact]
        public void AFoundHintIsNotKeptAndFindingOneTakesItAway()
        {
            Tracker tracker = Start(Away("Weapon - Sword", "Alice", "Chest 4", found: true));
            Assert.Empty(tracker.Look().Hints);

            _link.Hint(Away("Damage Tome", "Alice", "Chest 9"));
            Assert.Single(tracker.Look().Hints);
            _link.Hint(Away("Damage Tome", "Alice", "Chest 9", found: true));
            Assert.Empty(tracker.Look().Hints);
            Assert.Equal(1, Notes(tracker).Count(n => n.StartsWith("Hint")));       // finding it is not news
        }

        [Fact]
        public void AHintForACheckThisSlotHasDoneIsNotShownEvenBeforeTheServerSaysFound()
        {
            Tracker tracker = Start(Theirs("Hookshot", "Alice", "Fox - Complete a Run"), Theirs("Boots", "Alice", "Fox - Reach Level 30"));
            Assert.Equal(2, tracker.Look().Hints.Count);
            tracker.RunStarted("Fox", "Forest", 1);
            tracker.RunWon();
            Assert.Contains("Fox - Complete a Run", _link.Sent);
            tracker.Flush();
            Assert.Equal(new[] { "Fox - Reach Level 30" }, tracker.Look().Hints.Select(h => h.Location).ToArray());
        }

        [Fact]
        public void ChecksThisPlayerCanDoComeFirst()
        {
            Tracker tracker = Start(Away("Weapon - Sword", "Alice", "Chest 4"), Theirs("Hookshot", "Alice", "Fox - Reach Level 30"),
                Away("Damage Tome", "Bob", "Shrine"), Mine("Health Tome", "Fox - Complete a Run"));
            Assert.Equal(new[] { "Fox - Reach Level 30", "Fox - Complete a Run", "Chest 4", "Shrine" },
                tracker.Look().Hints.Select(h => h.Location).ToArray());
        }

        [Fact]
        public void BeforeTheServerHasAnsweredNothingIsShownAndTheAnswerIsNotNews()
        {
            _link.HintList = null;
            Tracker tracker = Start();
            Assert.Empty(tracker.Look().Hints);
            _link.HintList = new() { Away("Weapon - Sword", "Alice", "Chest 4") };
            _link.Announce();
            Assert.Single(tracker.Look().Hints);
            Assert.DoesNotContain(Notes(tracker), n => n.StartsWith("Hint"));
        }

        [Fact]
        public void ALostConnectionKeepsTheHintsAndWhatCameMeanwhileIsNews()
        {
            Tracker tracker = Start(Away("Weapon - Sword", "Alice", "Chest 4"));
            _link.Connected = false;
            _link.Announce();
            tracker.Flush();
            Assert.Single(tracker.Look().Hints);

            _link.HintList!.Add(Away("Damage Tome", "Bob", "Shrine"));
            _link.Connected = true;
            _link.Announce();
            Assert.Equal(2, tracker.Look().Hints.Count);
            Assert.Equal(new[] { "Hint: your Damage Tome is in Bob's world, at 'Shrine'." },
                Notes(tracker).Where(n => n.StartsWith("Hint")).ToArray());
        }

        [Fact]
        public void AnotherSeedsHintsAreDroppedAndItsOwnAreTakenOverQuietly()
        {
            Tracker tracker = Start(Away("Weapon - Sword", "Alice", "Chest 4"));
            _link.Session = "seed-b:1";
            _link.HintList = new() { Away("Damage Tome", "Carol", "Vault") };
            _link.Announce();
            Assert.Equal(new[] { "Vault" }, tracker.Look().Hints.Select(h => h.Location).ToArray());
            Assert.DoesNotContain(Notes(tracker), n => n.StartsWith("Hint"));
        }

        [Fact]
        public void TheCompactViewCountsTheHintsAndTheFullViewListsThem()
        {
            Tracker tracker = Start(Away("Weapon - Sword", "Alice", "Chest 4"), Theirs("Hookshot", "Alice", "Fox - Reach Level 30"),
                Mine("Health Tome", "Fox - Complete a Run"));
            _now = _now.AddMinutes(1);                              // the "Connected" note has gone
            Assert.Contains("\nHints: 3 open", Show(tracker, Overlay.Compact));
            Assert.Contains("\nHints:\n"
                + "  Alice's Hookshot at your Fox - Reach Level 30\n"
                + "  Health Tome at your Fox - Complete a Run\n"
                + "  Weapon - Sword at Alice's Chest 4", Show(tracker, Overlay.Full));
        }

        [Fact]
        public void WithoutHintsTheOverlaySaysNothingAboutThem()
        {
            Tracker tracker = Start();
            Assert.DoesNotContain("Hints", Show(tracker, Overlay.Compact));
            Assert.DoesNotContain("Hints", Show(tracker, Overlay.Full));
        }

        [Fact]
        public void TheFullViewListsAFewAndCountsTheRest()
        {
            Tracker tracker = Start(Enumerable.Range(1, Overlay.HintLines + 3).Select(i => Away("Weapon - Sword", "Alice", $"Chest {i}")).ToArray());
            string full = Show(tracker, Overlay.Full);
            Assert.Contains($"Chest {Overlay.HintLines}\n", full);
            Assert.DoesNotContain($"Chest {Overlay.HintLines + 1}", full);
            Assert.Contains("\n  and 3 more", full);
        }

        [Fact]
        public void NamesFromOtherPlayersCannotFormatTheOverlay()
        {
            Tracker tracker = Start();
            _link.Hint(Away("Weapon - Sword", "<size=900%>Mallory", "Chest</nop</noparse>arse><b>"));
            string raw = Overlay.Render(tracker.Look(), _list, Overlay.Full, _now);
            Assert.Contains("<noparse><size=900%>Mallory</noparse>", raw);
            Assert.Contains("<noparse>Chest<b></noparse>", raw);
            Assert.Equal(raw.Split("<noparse>").Length, raw.Split("</noparse>").Length);    // nothing closes early
            Assert.Equal("plain", Overlay.Plain("plain"));
        }
    }
}
