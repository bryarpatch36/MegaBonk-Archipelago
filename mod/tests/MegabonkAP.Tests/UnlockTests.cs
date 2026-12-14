using System;
using MegabonkAP.Core;
using MegabonkAP.Tests.FakeGame;
using Xunit;

namespace MegabonkAP.Tests
{
    /// <summary>What counts as unlocked whatever the save says: the rule, on the tracker alone.</summary>
    public class UnlockRuleTests
    {
        private readonly CheckList _list = CheckList.Load();
        private readonly FakeLink _link = new();
        private readonly ListLog _log = new();

        private Tracker Start(params string[] items)
        {
            var tracker = new Tracker(_list, _link, _log);
            _link.Give(items);
            return tracker;
        }

        [Fact]
        public void NothingIsUnlockedBeforeTheServerHasSaidWhatIsHeld()
        {
            _link.Connected = false;
            var tracker = new Tracker(_list, _link, _log);
            Assert.False(tracker.Unlocking);
            _link.Connected = true;
            _link.Give("Character - Fox");
            Assert.True(tracker.Unlocking);
        }

        [Fact]
        public void TheSettingSwitchesItOff()
        {
            Tracker tracker = Start("Character - Fox");
            tracker.Unlock = false;
            Assert.False(tracker.Unlocking);
        }

        [Fact]
        public void WhatIsHeldIsUsableAndNothingElse()
        {
            Tracker tracker = Start("Character - Fox", "Weapon - Sword", "Damage Tome", "Progressive Forest Tier", "Graveyard Access");
            Assert.True(tracker.Usable("character", "Fox"));
            Assert.False(tracker.Usable("character", "Calcium"));
            Assert.True(tracker.Usable("weapon", "Sword"));
            Assert.False(tracker.Usable("weapon", "Bone"));
            Assert.True(tracker.Usable("tome", "Damage"));
            Assert.False(tracker.Usable("tome", "Health"));
            Assert.True(tracker.Usable("map", "Forest"));
            Assert.False(tracker.Usable("map", "Desert"));
            Assert.True(tracker.Usable("map", "Graveyard"));
        }

        [Fact]
        public void ThingsTheWorldDoesNotKnowAreNotItsToUnlock()
        {
            Tracker tracker = Start("Character - Fox");
            Assert.Null(tracker.Usable("character", "SomeNewCharacter"));
            Assert.Null(tracker.Usable("weapon", "Test"));
            Assert.Null(tracker.Usable("tome", "Bounce"));
            Assert.Null(tracker.Usable("map", "Hell"));
            Assert.Null(tracker.TierUsable("Hell", 1));
        }

        [Fact]
        public void ACharactersOwnWeaponComesWithTheCharacter()
        {
            Tracker tracker = Start("Character - Fox");
            Assert.False(tracker.Usable("weapon", "FireStaff"));        // no character chosen yet
            Assert.Null(tracker.CharacterRefusal("Fox"));
            Assert.True(tracker.Usable("weapon", "FireStaff"));
        }

        [Fact]
        public void ATierIsUsableWithAsManyTierItemsAsItsNumber()
        {
            Tracker tracker = Start("Progressive Forest Tier", "Progressive Forest Tier");
            Assert.True(tracker.TierUsable("Forest", 1));
            Assert.True(tracker.TierUsable("Forest", 2));
            Assert.False(tracker.TierUsable("Forest", 3));
            Assert.False(tracker.TierUsable("Desert", 1));
        }

        [Fact]
        public void AskingSaysNothingToThePlayer()
        {
            Tracker tracker = Start("Character - Fox");
            int lines = _log.Lines.Count, notes = tracker.Look().Notes.Count;
            Assert.False(tracker.Usable("character", "Calcium"));
            Assert.False(tracker.Usable("map", "Desert"));
            Assert.False(tracker.TierUsable("Forest", 1));
            Assert.Equal(lines, _log.Lines.Count);
            Assert.Equal(notes, tracker.Look().Notes.Count);
        }

        [Fact]
        public void WithTheLocksOffEverythingOfTheWorldIsUsable()
        {
            Tracker tracker = Start("Character - Fox");
            tracker.Lock = false;
            Assert.True(tracker.Usable("character", "Calcium"));
            Assert.True(tracker.Usable("weapon", "Bone"));
            Assert.True(tracker.Usable("map", "Desert"));
            Assert.True(tracker.TierUsable("Desert", 3));
            Assert.Null(tracker.Usable("tome", "Bounce"));
        }
    }

    /// <summary>The game's questions about a save, answered through the reader, against stand-ins for the game's classes.</summary>
    [Collection("fake game")]
    public class UnlockTests
    {
        private readonly CheckList _list = CheckList.Load();
        private readonly FakeLink _link = new();
        private readonly ListLog _log = new();
        private readonly Tracker _tracker;
        private readonly GameReader _reader;
        private DateTime _now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        private readonly CharacterData _fox = new() { eCharacter = ECharacter.Fox, requirement = new MyAchievement { internalName = "a_fox" } };
        private readonly CharacterData _calcium = new() { eCharacter = ECharacter.Calcium, requirement = new MyAchievement { internalName = "a_calcium" } };
        private readonly WeaponData _sword = new() { eWeapon = EWeapon.Sword, requirement = new MyAchievement { internalName = "a_sword" } };
        private readonly WeaponData _bone = new() { eWeapon = EWeapon.Bone };
        private readonly TomeData _damage = new() { eTome = ETome.Damage };
        private readonly TomeData _bounce = new() { eTome = ETome.Bounce, requirement = new MyAchievement { internalName = "a_bounce" } };
        private readonly MapData _forest = new() { eMap = EMap.Forest };
        private readonly MapData _desert = new() { eMap = EMap.Desert, requirement = new MyAchievement { internalName = "a_desert" } };
        private readonly MapData _hell = new() { eMap = EMap.Hell, requirement = new MyAchievement { internalName = "a_hell" } };

        public UnlockTests()
        {
            _tracker = new Tracker(_list, _link, _log);
            _reader = NewReader();
            var data = new DataManager();
            data.unsortedCharacterData.Add(_fox);
            data.unsortedCharacterData.Add(_calcium);
            data.unsortedWeapons.Add(_sword);
            data.unsortedWeapons.Add(_bone);
            data.unsortedTomes.Add(_damage);
            data.unsortedTomes.Add(_bounce);
            data.maps.Add(_forest);
            data.maps.Add(_desert);
            data.maps.Add(_hell);
            DataManager.Instance = data;
            MyAchievements.SwitchedOff.Clear();
            MyAchievements.Asked = 0;
        }

        private GameReader NewReader(Func<string, Type?>? find = null)
        {
            var finder = new TypeFinder(() => new[] { typeof(GameManager).Assembly });
            return new GameReader(_tracker, _log, find ?? finder.Find) { AchievementsGuarded = true, Now = () => _now };
        }

        private void Hold(params string[] items) => _link.Give(items);

        // ---- bought

        [Fact]
        public void WhatIsHeldCountsAsBought()
        {
            Hold("Character - Fox", "Weapon - Sword", "Damage Tome", "Progressive Desert Tier");
            Assert.True(_reader.Purchased(_fox, game: false));
            Assert.True(_reader.Purchased(_sword, game: false));
            Assert.True(_reader.Purchased(_damage, game: false));
            Assert.True(_reader.Purchased(_desert, game: false));
        }

        [Fact]
        public void WhatIsNotHeldKeepsTheGamesAnswer()
        {
            Hold("Character - Fox");
            Assert.False(_reader.Purchased(_calcium, game: false));
            Assert.False(_reader.Purchased(_bone, game: false));
            Assert.True(_reader.Purchased(_calcium, game: true));       // the save has it: never taken away
        }

        [Fact]
        public void ThingsThatAreNotOfTheWorldKeepTheGamesAnswer()
        {
            Hold("Character - Fox");
            _tracker.Lock = false;                                      // everything of the world is usable now
            Assert.True(_reader.Purchased(_bone, game: false));
            Assert.False(_reader.Purchased(_bounce, game: false));      // a tome the world does not have
            Assert.False(_reader.Purchased(_hell, game: false));
            Assert.False(_reader.Purchased(new HatData { name = "Crown" }, game: false));
            Assert.False(_reader.Purchased(new ItemData { name = "Key" }, game: false));
            Assert.False(_reader.Purchased(null, game: false));
        }

        [Fact]
        public void NothingIsAnsweredBeforeTheServerHasSpokenOrWithTheSettingOff()
        {
            _link.Connected = false;
            var tracker = new Tracker(_list, _link, _log) { Lock = false };
            var reader = new GameReader(tracker, _log, new TypeFinder(() => new[] { typeof(GameManager).Assembly }).Find) { AchievementsGuarded = true };
            Assert.False(reader.Purchased(_fox, game: false));
            Assert.False(reader.Available(_fox, game: false));
            Assert.False(reader.AchievementUnlocked(_fox.requirement, game: false));
            Assert.True(reader.BlackedOut(_fox, game: true));

            Hold("Character - Fox");
            _tracker.Unlock = false;
            Assert.False(_reader.Purchased(_fox, game: false));
            Assert.False(_reader.AchievementUnlocked(_fox.requirement, game: false));
            Assert.True(_reader.BlackedOut(_fox, game: true));
        }

        [Fact]
        public void AThingHandedOverAsSomethingUnlockableIsAskedForItsRealType()
        {
            Hold("Weapon - Sword");
            Assert.True(_reader.Purchased(new IUpgradable(_sword), game: false));
            Assert.False(_reader.Purchased(new IUpgradable(_bone), game: false));
            Assert.False(_reader.Purchased(new IUpgradable(new HatData()), game: false));
        }

        [Fact]
        public void TheLogSaysOncePerThingWhichAnswerWasChanged()
        {
            Hold("Character - Fox");
            _reader.Purchased(_fox, game: false);
            _reader.Purchased(_fox, game: false);
            Assert.Equal(1, _log.Count("your save has not unlocked Fox (character); the game's IsPurchased was answered with yes"));
        }

        // ---- achievements

        [Fact]
        public void TheRequirementOfSomethingHeldCountsAsDone()
        {
            Hold("Character - Fox", "Progressive Desert Tier");
            Assert.True(_reader.AchievementUnlocked(_fox.requirement, game: false));
            Assert.True(_reader.AchievementUnlocked(_desert.requirement, game: false));
            Assert.True(_log.Has("the game's IsUnlocked, for its requirement a_desert was answered with yes"));
        }

        [Fact]
        public void EveryOtherAchievementKeepsTheGamesAnswer()
        {
            Hold("Character - Fox");
            Assert.False(_reader.AchievementUnlocked(_calcium.requirement, game: false));       // not held
            Assert.False(_reader.AchievementUnlocked(_bounce.requirement, game: false));        // not of the world
            Assert.False(_reader.AchievementUnlocked(_hell.requirement, game: false));
            Assert.False(_reader.AchievementUnlocked(new MyAchievement { internalName = "a_kill_1000" }, game: false));
            Assert.False(_reader.AchievementUnlocked(null, game: false));
            Assert.True(_reader.AchievementUnlocked(_calcium.requirement, game: true));
        }

        [Fact]
        public void AnAchievementFollowsTheItemsAsTheyArrive()
        {
            Hold("Character - Fox");
            Assert.False(_reader.AchievementUnlocked(_sword.requirement, game: false));
            Hold("Weapon - Sword");
            Assert.True(_reader.AchievementUnlocked(_sword.requirement, game: false));
        }

        [Fact]
        public void WithoutTheRecordKeepingWatchedNoAchievementIsAnswered()
        {
            Hold("Character - Fox");
            _reader.AchievementsGuarded = false;
            Assert.False(_reader.AchievementUnlocked(_fox.requirement, game: false));
            Assert.True(_reader.Purchased(_fox, game: false));          // not an achievement: still answered
        }

        [Fact]
        public void WhileTheGameKeepsItsRecordsItGetsItsOwnAnswers()
        {
            Hold("Character - Fox");
            _reader.Bookkeeping(begins: true);
            Assert.False(_reader.AchievementUnlocked(_fox.requirement, game: false));
            Assert.False(_reader.Purchased(_fox, game: false));
            Assert.False(_reader.Available(_fox, game: false));
            Assert.True(_reader.BlackedOut(_fox, game: true));
            _reader.Bookkeeping(begins: true);                          // one inside another
            _reader.Bookkeeping(begins: false);
            Assert.False(_reader.AchievementUnlocked(_fox.requirement, game: false));
            _reader.Bookkeeping(begins: false);
            Assert.True(_reader.AchievementUnlocked(_fox.requirement, game: false));
            _reader.Bookkeeping(begins: false);                         // an end without a beginning changes nothing
            Assert.True(_reader.AchievementUnlocked(_fox.requirement, game: false));
        }

        [Fact]
        public void ARecordKeepingWhoseEndWasNeverSeenDoesNotSwitchTheAnswersOffForGood()
        {
            Hold("Character - Fox");
            _reader.Bookkeeping(begins: true);
            _now = _now.AddSeconds(4);
            Assert.False(_reader.Purchased(_fox, game: false));
            _now = _now.AddSeconds(2);
            Assert.True(_reader.Purchased(_fox, game: false));
        }

        [Fact]
        public void TheRequirementsAreReadOnceTheGameHasLoadedThem()
        {
            Hold("Character - Fox");
            DataManager.Instance = null;
            Assert.False(_reader.AchievementUnlocked(_fox.requirement, game: false));
            DataManager.Instance = new DataManager();                   // there, but its lists are still empty
            _now = _now.AddSeconds(3);
            Assert.False(_reader.AchievementUnlocked(_fox.requirement, game: false));
            DataManager.Instance.unsortedCharacterData.Add(_fox);
            Assert.False(_reader.AchievementUnlocked(_fox.requirement, game: false));       // not looked at again so soon
            _now = _now.AddSeconds(3);
            Assert.True(_reader.AchievementUnlocked(_fox.requirement, game: false));
            Assert.Equal(1, _log.Count("1 of the game's achievements are the requirement of a character, weapon, tome or map (1 read)"));
        }

        // ---- available in a run

        [Fact]
        public void WhatIsHeldIsAvailableUnlessThePlayerSwitchedItOff()
        {
            Hold("Weapon - Sword", "Damage Tome");
            Assert.True(_reader.Available(_sword, game: false));
            MyAchievements.SwitchedOff.Add(_damage);
            Assert.False(_reader.Available(_damage, game: false));
            Assert.True(_log.Has("Damage (tome) stays unavailable: the game says it is switched off"));
            Assert.False(_reader.Available(_bone, game: false));
            Assert.True(_reader.Available(_bone, game: true));
        }

        [Fact]
        public void TheTogglerIsOnlyAskedAboutWhatWouldBeAnswered()
        {
            Hold("Weapon - Sword");
            _reader.Available(_bone, game: false);
            _reader.Available(new HatData(), game: false);
            _reader.Available(_sword, game: true);
            Assert.Equal(0, MyAchievements.Asked);
            _reader.Available(_sword, game: false);
            Assert.Equal(1, MyAchievements.Asked);
        }

        [Fact]
        public void WhenTheTogglerCannotBeAskedTheGamesAnswerStands()
        {
            Hold("Weapon - Sword");
            var finder = new TypeFinder(() => new[] { typeof(GameManager).Assembly });
            GameReader reader = NewReader(name => name == "MyAchievements" ? null : finder.Find(name));
            Assert.False(reader.Available(_sword, game: false));
            Assert.True(_log.Has("the game's Toggler cannot be asked"));
            Assert.True(reader.Purchased(_sword, game: false));
        }

        // ---- the character select

        [Fact]
        public void AHeldCharacterIsNotBlackedOut()
        {
            Hold("Character - Fox");
            Assert.False(_reader.BlackedOut(_fox, game: true));
            Assert.True(_log.Has("the game's IsBlackedOutInCharacterSelectionScreen was answered with no"));
            Assert.True(_reader.BlackedOut(_calcium, game: true));
            Assert.False(_reader.BlackedOut(_calcium, game: false));
            Assert.True(_reader.BlackedOut(null, game: true));
        }

        // ---- tiers

        private SelectionGroupToggleSingleButtonTier Tier(MapData? map, int tier, bool open = false)
        {
            var button = new SelectionGroupToggleSingleButtonTier
                { runConfig = map == null ? null : new RunConfig { mapData = map, mapTierIndex = tier - 1 } };
            button.CanSelect(open);
            return button;
        }

        [Fact]
        public void ATierTheItemsAllowIsMadeChoosable()
        {
            Hold("Progressive Forest Tier", "Progressive Forest Tier");
            var window = new MapStatsWindow { tierButtons = new[] { Tier(_forest, 1, open: true), Tier(_forest, 2), Tier(_forest, 3) } };
            _reader.TiersRefreshed(window);
            Assert.True(window.tierButtons[0].canSelect);
            Assert.True(window.tierButtons[1].canSelect);
            Assert.False(window.tierButtons[2].canSelect);
            Assert.Equal(1, _log.Count("your save has not reached Forest Tier 2; its button was made choosable"));
        }

        [Fact]
        public void ATierIsNeverClosed()
        {
            Hold("Character - Fox");                                    // no tier item at all
            var window = new MapStatsWindow { tierButtons = new[] { Tier(_forest, 1, open: true), Tier(_forest, 2, open: true) } };
            _reader.TiersRefreshed(window);
            Assert.True(window.tierButtons[0].canSelect);               // the locks refuse it when it is picked; the menu is the game's
            Assert.True(window.tierButtons[1].canSelect);
        }

        [Fact]
        public void ATierButtonWithoutItsRunSettingsIsLeftAlone()
        {
            Hold("Progressive Forest Tier", "Progressive Forest Tier", "Progressive Forest Tier");
            var window = new MapStatsWindow { tierButtons = new[] { Tier(_forest, 1, open: true), Tier(null, 2), Tier(_hell, 3) } };
            _reader.TiersRefreshed(window);
            Assert.False(window.tierButtons[1].canSelect);
            Assert.False(window.tierButtons[2].canSelect);              // not a map of the world
            Assert.True(_log.Has("has no run settings on its button"));
        }

        [Fact]
        public void TiersStayAsTheSaveHasThemWithTheSettingOff()
        {
            Hold("Progressive Forest Tier", "Progressive Forest Tier");
            _tracker.Unlock = false;
            var window = new MapStatsWindow { tierButtons = new[] { Tier(_forest, 1, open: true), Tier(_forest, 2) } };
            _reader.TiersRefreshed(window);
            Assert.False(window.tierButtons[1].canSelect);
            _reader.TiersRefreshed(null);
        }
    }
}
