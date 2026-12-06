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
        public void TheCardSaysWhichBuildingAndWhy()
        {
            var game = new ResortGame(_config);

            Assert.AreEqual("Upgrade the Restaurant", GameText.UpgradeSuggestionTitle(game, BuildingId.Restaurant));
            Assert.AreEqual("Its Food queue was too long for 34 s of the wave.", GameText.UpgradeSuggestionReason(game, NeedId.Food, 33.2));
            Assert.AreEqual("Its Food queue was too long for 34 s of the wave.", GameText.UpgradeSuggestionReason(game, NeedId.Food, 34.0));
        }
    }
}
