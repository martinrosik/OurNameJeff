using System.Collections.Generic;
using NUnit.Framework;
using ResortEmpire.Core;
using ResortEmpire.Editor;
using ResortEmpire.Game;

namespace ResortEmpire.Tests
{
    /// <summary>
    /// OUR-51 (UI doc S5, Build doc AC6): right after Wave Complete the game suggests upgrading the worst-performing
    /// building, the one whose need was in BOTTLENECK longest. It waits before the next wave until the player answers.
    /// OUR-52: the card compares the building's seats now and after the upgrade (UI doc S5: 3 -> 5 -> 7).
    /// </summary>
    public class UpgradeSuggestionTests
    {
        private GameConfig _config;

        [SetUp]
        public void CreateConfig()
        {
            _config = PrototypeConfigDefaults.Create();
            _config.wave.incomingDuration = 0f; // skip the boat so Tick(t) is wave time t
            _config.wave.suddenRushEnabled = false;
            _config.vip.enabled = false;
        }

        [TearDown]
        public void DestroyConfig() => UnityEngine.Object.DestroyImmediate(_config);

        /// <summary>Plays wave 1 untouched until Wave Complete. A big Food demand puts the empty Restaurant in BOTTLENECK.</summary>
        private ResortGame PlayWave1ToWaveComplete(int food)
        {
            _config.waves[0].food = food;
            var game = new ResortGame(_config);
            Assert.IsTrue(game.StartWave());
            for (int i = 0; i < 100_000 && game.Phase == GamePhase.WaveActive; i++) game.Tick(0.1);
            Assert.IsTrue(game.FinishResolving());
            return game;
        }

        [Test]
        public void TheBuildingThatWasInBottleneckLongestIsSuggestedAfterContinue()
        {
            ResortGame game = PlayWave1ToWaveComplete(20);
            Assert.IsNull(game.UpgradeSuggestion, "Not on Wave Complete itself: S5 comes after it.");

            Assert.IsTrue(game.ContinueAfterWave());

            Assert.AreEqual(BuildingId.Restaurant, game.UpgradeSuggestion?.Id);
            Assert.Greater(game.LastWaveResult.Breakdown.UpgradeBottleneckSeconds, 0);
        }

        [Test]
        public void NoSuggestionWhenNoNeedWasInBottleneck()
        {
            ResortGame game = PlayWave1ToWaveComplete(_config.waves[0].food);
            game.ContinueAfterWave();

            Assert.IsNull(game.UpgradeSuggestion);
            Assert.AreEqual(0, game.LastWaveResult.Breakdown.UpgradeBottleneckSeconds);
        }

        [Test]
        public void LaterClosesTheSuggestion()
        {
            ResortGame game = PlayWave1ToWaveComplete(20);
            game.ContinueAfterWave();

            Assert.IsTrue(game.DismissUpgradeSuggestion());

            Assert.IsNull(game.UpgradeSuggestion);
            Assert.IsFalse(game.DismissUpgradeSuggestion(), "Nothing left to close.");
        }

        [Test]
        public void StartingTheWaveWithoutAnAnswerClosesTheSuggestion()
        {
            ResortGame game = PlayWave1ToWaveComplete(20);
            game.ContinueAfterWave();

            Assert.IsTrue(game.StartWave());
            Assert.IsNull(game.UpgradeSuggestion);
            for (int i = 0; i < 100_000 && game.Phase == GamePhase.WaveActive; i++) game.Tick(0.1);
            Assert.IsNull(game.UpgradeSuggestion, "Never during or after the next wave until its own Continue.");
        }

        [Test]
        public void ABuildingWithoutAHigherLevelIsNotSuggested()
        {
            _config.GetBuilding(BuildingId.Restaurant).levels = new List<BuildingLevel> { new BuildingLevel { seats = 3 } };
            ResortGame game = PlayWave1ToWaveComplete(20);
            game.ContinueAfterWave();

            Assert.IsNull(game.UpgradeSuggestion);
        }

        [Test]
        public void OUR30_TheNextUpgradeIsTheSuggestedBuilding()
        {
            ResortGame game = PlayWave1ToWaveComplete(20);
            Assert.AreEqual(BuildingId.Restaurant, game.UpgradeCandidate?.Id, "Wave Complete names it.");

            game.ContinueAfterWave();

            Assert.AreEqual(game.UpgradeCandidate, game.UpgradeSuggestion, "S5 suggests the same building.");
        }

        [Test]
        public void OUR30_NoNextUpgradeForABuildingAtItsLastLevel()
        {
            _config.waves[0].food = 30;
            _config.coins.startingCoins = 1700; // both upgrades: 500 + 1,200
            var game = new ResortGame(_config);
            Assert.AreEqual(UpgradeResult.Upgraded, game.UpgradeBuilding(BuildingId.Restaurant));
            Assert.AreEqual(UpgradeResult.Upgraded, game.UpgradeBuilding(BuildingId.Restaurant));
            Assert.IsTrue(game.StartWave());
            for (int i = 0; i < 100_000 && game.Phase == GamePhase.WaveActive; i++) game.Tick(0.1);
            Assert.IsTrue(game.FinishResolving());
            Assert.AreEqual(NeedId.Food, game.LastWaveResult.Breakdown.UpgradeNeed, "Seven seats were still too few.");

            Assert.IsNull(game.UpgradeCandidate);
            game.ContinueAfterWave();
            Assert.IsNull(game.UpgradeSuggestion);
        }

        [Test]
        public void OUR30_NoNextUpgradeAfterTheLastWave()
        {
            _config.waves[_config.waves.Count - 1].food = 40; // the last wave ends with a long Food queue
            var game = new ResortGame(_config);
            while (game.HasNextWave)
            {
                Assert.IsTrue(game.StartWave());
                for (int i = 0; i < 100_000 && game.Phase == GamePhase.WaveActive; i++) game.Tick(0.1);
                Assert.IsTrue(game.FinishResolving());
                if (game.HasNextWave) game.ContinueAfterWave();
            }
            Assert.IsNotNull(game.LastWaveResult.Breakdown.UpgradeNeed, "A queue was too long in the last wave.");

            Assert.IsNull(game.UpgradeCandidate, "No wave left to use the seats in.");
        }

        [Test]
        public void OUR52_TheNextLevelAddsSeatsUntilTheLastLevel()
        {
            var game = new ResortGame(_config);
            BuildingRuntime restaurant = game.GetBuilding(BuildingId.Restaurant);

            Assert.AreEqual(3, restaurant.Seats);
            Assert.AreEqual(5, restaurant.NextLevelSeats);
            Assert.IsTrue(restaurant.HasNextLevel);

            restaurant.Level = 2;
            Assert.AreEqual(7, restaurant.NextLevelSeats);
            Assert.IsTrue(restaurant.HasNextLevel);

            restaurant.Level = 3;
            Assert.IsFalse(restaurant.HasNextLevel);
            Assert.AreEqual(restaurant.Seats, restaurant.NextLevelSeats, "No higher level: nothing changes.");
        }

        [Test]
        public void OUR52_TheCardComparesTheSeatsNowAndAfter()
        {
            var game = new ResortGame(_config);

            Assert.AreEqual("3 seats", GameText.Seats(3));
            Assert.AreEqual("1 seat", GameText.Seats(1));
            Assert.AreEqual("+2 guests served at the same time.", GameText.UpgradeSuggestionBenefit(game.GetBuilding(BuildingId.Restaurant)));
        }

        [Test]
        public void TheCardSaysWhichBuildingAndWhy()
        {
            var game = new ResortGame(_config);

            Assert.AreEqual("Upgrade the Restaurant", GameText.UpgradeSuggestionTitle(game, BuildingId.Restaurant));
            Assert.AreEqual("Its Food queue was too long for 34 s of the wave.", GameText.UpgradeSuggestionReason(game, NeedId.Food, 33.2));
            Assert.AreEqual("Its Food queue was too long for 34 s of the wave.", GameText.UpgradeSuggestionReason(game, NeedId.Food, 34.0));
        }
    }
}
