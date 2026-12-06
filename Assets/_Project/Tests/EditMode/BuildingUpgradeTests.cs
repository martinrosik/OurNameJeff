using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ResortEmpire.Core;
using ResortEmpire.Editor;
using ResortEmpire.Game;

namespace ResortEmpire.Tests
{
    /// <summary>
    /// OUR-53 (Build doc §4.8, UI doc S5): a building is upgraded between waves, one level at a time, and gets more seats
    /// (3 -> 5 -> 7) from the next wave on, for the Build doc costs (500 / 1,200 Coins). Being short of Coins is in
    /// <see cref="ShopTests"/>.
    /// </summary>
    public class BuildingUpgradeTests
    {
        private const int PlentyOfCoins = 100_000;
        private GameConfig _config;

        [SetUp]
        public void CreateConfig()
        {
            _config = PrototypeConfigDefaults.Create();
            _config.wave.incomingDuration = 0f; // skip the boat so Tick(t) is wave time t
            _config.wave.suddenRushEnabled = false;
            _config.vip.enabled = false;
            _config.coins.startingCoins = PlentyOfCoins; // upgrades cost Coins; these tests are about the levels
        }

        [TearDown]
        public void DestroyConfig() => UnityEngine.Object.DestroyImmediate(_config);

        [Test]
        public void EachUpgradeAddsSeatsUntilTheLastLevel()
        {
            var game = new ResortGame(_config);
            BuildingRuntime restaurant = game.GetBuilding(BuildingId.Restaurant);

            Assert.AreEqual(UpgradeResult.Upgraded, game.UpgradeBuilding(BuildingId.Restaurant));
            Assert.AreEqual(2, restaurant.Level);
            Assert.AreEqual(5, restaurant.Seats);

            Assert.AreEqual(UpgradeResult.Upgraded, game.UpgradeBuilding(BuildingId.Restaurant));
            Assert.AreEqual(7, restaurant.Seats);

            Assert.AreEqual(UpgradeResult.MaxLevel, game.UpgradeBuilding(BuildingId.Restaurant));
            Assert.AreEqual(3, restaurant.Level);
            Assert.AreEqual(7, restaurant.Seats);
        }

        [Test]
        public void OnlyBetweenWaves()
        {
            var game = new ResortGame(_config);
            Assert.IsTrue(game.StartWave());
            game.Tick(1);

            Assert.AreEqual(GamePhase.WaveActive, game.Phase);
            Assert.AreEqual(UpgradeResult.NotAllowedNow, game.UpgradeBuilding(BuildingId.Restaurant), "WR6: never during a wave.");
            Assert.AreEqual(1, game.GetBuilding(BuildingId.Restaurant).Level);
        }

        [Test]
        public void ABuildingThatIsNotOnTheIslandCannotBeUpgraded()
        {
            var game = new ResortGame(_config);

            Assert.AreEqual(UpgradeResult.NotOnIsland, game.UpgradeBuilding(BuildingId.Pool));
        }

        [Test]
        public void TheNextWaveUsesTheNewSeats()
        {
            _config.waves[0].food = 20; // more Food guests than the Restaurant has seats
            var game = new ResortGame(_config);
            game.UpgradeBuilding(BuildingId.Restaurant);
            Assert.IsTrue(game.StartWave());

            int mostSeated = 0;
            for (int i = 0; i < 100_000 && game.Phase == GamePhase.WaveActive; i++)
            {
                game.Tick(0.1);
                mostSeated = System.Math.Max(mostSeated, game.GetSeatedCount(BuildingId.Restaurant));
            }

            Assert.AreEqual(5, mostSeated, "Five guests are served at the same time now.");
        }

        [Test]
        public void UpgradingTheSuggestedBuildingAnswersTheSuggestion()
        {
            _config.waves[0].food = 20; // the empty Restaurant ends up in BOTTLENECK
            var game = new ResortGame(_config);
            Assert.IsTrue(game.StartWave());
            for (int i = 0; i < 100_000 && game.Phase == GamePhase.WaveActive; i++) game.Tick(0.1);
            Assert.IsTrue(game.FinishResolving());
            Assert.IsTrue(game.ContinueAfterWave());
            Assert.AreEqual(BuildingId.Restaurant, game.UpgradeSuggestion?.Id);

            Assert.AreEqual(UpgradeResult.Upgraded, game.UpgradeBuilding(BuildingId.Restaurant));

            Assert.IsNull(game.UpgradeSuggestion);
        }

        [Test]
        public void TheCostsComeFromTheBuildDocAndAreCharged()
        {
            var game = new ResortGame(_config);
            BuildingRuntime restaurant = game.GetBuilding(BuildingId.Restaurant);

            Assert.AreEqual(500, restaurant.NextLevelCost);
            Assert.AreEqual(500, game.GetUpgradeCost(BuildingId.Restaurant));
            Assert.AreEqual("Cost: 500 Coins", GameText.UpgradeCost(500, game.Coins));
            game.UpgradeBuilding(BuildingId.Restaurant);
            Assert.AreEqual(PlentyOfCoins - 500, game.Coins);
            Assert.AreEqual(1200, restaurant.NextLevelCost);
            Assert.AreEqual("Cost: 1,200 Coins \u00b7 Missing: 200 Coins", GameText.UpgradeCost(1200, 1000));
            Assert.AreEqual("Restaurant: 5 seats now!", GameText.Upgraded(game, restaurant));
            game.UpgradeBuilding(BuildingId.Restaurant);
            Assert.AreEqual(PlentyOfCoins - 1700, game.Coins);
            Assert.AreEqual(0, restaurant.NextLevelCost, "No higher level, nothing to pay.");
        }

        [Test]
        public void ShippedConfigHasTheBuildDocCosts()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfig>(PrototypeConfigDefaults.AssetPath);
            Assert.IsNotNull(asset);

            foreach (BuildingDefinition building in asset.buildings)
            {
                CollectionAssert.AreEqual(new[] { 0, 500, 1200 }, building.levels.Select(l => l.upgradeCost), $"{building.building}");
            }
        }

        [Test]
        public void TheValidatorRejectsANegativeCost()
        {
            _config.GetBuilding(BuildingId.Restaurant).levels[1].upgradeCost = -1;

            List<string> errors = GameConfigValidator.Validate(_config);
            Assert.That(errors.Any(e => e.Contains("upgradeCost must not be negative")));
        }
    }
}
