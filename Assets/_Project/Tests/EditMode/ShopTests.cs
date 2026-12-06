using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ResortEmpire.Core;
using ResortEmpire.Editor;

namespace ResortEmpire.Tests
{
    /// <summary>
    /// OUR-20 Shop: Coins are spent between waves on seat upgrades (UI doc S5: 3 → 5 → 7, Build doc §4.8 upgrade_cost
    /// 500 / 1,200), Managers (UI doc S5 "Hire Bartender — 800 Coins") and area unlocks (Build doc: Pool 1,200,
    /// Bungalows 2,500). Never during a wave (WR6). Short of Coins nothing changes, and the offer stays.
    /// </summary>
    public class ShopTests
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

        private ResortGame NewGame(int coins)
        {
            _config.coins.startingCoins = coins;
            var game = new ResortGame(_config);
            Assert.AreEqual(coins, game.Coins);
            return game;
        }

        /// <summary>Plays the next wave untouched, completes it and claims its rewards (back to AWAITING_WAVE).</summary>
        private static void PlayAndClaim(ResortGame game)
        {
            if (game.IsVipOffered) game.DeclineVip();
            if (game.IsUnlockOffered) game.SkipUnlock();
            Assert.IsTrue(game.StartWave());
            for (int i = 0; i < 100_000 && game.Phase == GamePhase.WaveActive; i++) game.Tick(0.1);
            Assert.IsTrue(game.FinishResolving());
            Assert.IsTrue(game.ClaimRewards());
        }

        private static (int Coins, int Level, bool Manager, int Buildings) Snapshot(ResortGame game, BuildingId building) =>
            (game.Coins, game.GetBuilding(building)?.Level ?? 0, game.GetBuilding(building)?.HasManager ?? false, game.Buildings.Count);

        [Test]
        public void ThePricesComeFromTheConfig()
        {
            foreach (BuildingDefinition building in _config.buildings)
            {
                CollectionAssert.AreEqual(new[] { 3, 5, 7 }, building.levels.Select(l => l.seats), $"{building.building}: UI doc S5 seats.");
                CollectionAssert.AreEqual(new[] { 0, 500, 1200 }, building.levels.Select(l => l.upgradeCost), $"{building.building}: Build doc upgrade_cost.");
            }

            Assert.AreEqual(0, _config.GetBuilding(BuildingId.Reception).unlockCost, "On the island from the start.");
            Assert.AreEqual(1200, _config.GetBuilding(BuildingId.Pool).unlockCost, "Build doc §4.8: Pool 1,200.");
            Assert.AreEqual(2500, _config.GetBuilding(BuildingId.Bungalows).unlockCost, "Build doc §4.8: Bungalows 2,500.");
            Assert.AreEqual(800, _config.managers.hireCost, "UI doc S5: Hire Bartender — 800 Coins.");
            CollectionAssert.IsEmpty(GameConfigValidator.Validate(_config));

            var game = new ResortGame(_config);
            Assert.AreEqual(500, game.GetUpgradeCost(BuildingId.Restaurant));
            Assert.AreEqual(800, game.ManagerHireCost);
            Assert.AreEqual(1200, game.GetUnlockCost(BuildingId.Pool));
            Assert.AreEqual(0, game.GetUpgradeCost(BuildingId.Pool), "Not on the island yet: nothing to upgrade.");
        }

        [Test]
        public void AnUpgradeSpendsItsCoinsAndAddsSeatsUpToTheTopLevel()
        {
            var game = NewGame(2000);
            var upgraded = new List<BuildingId>();
            game.BuildingUpgraded += upgraded.Add;
            BuildingRuntime restaurant = game.GetBuilding(BuildingId.Restaurant);
            Assert.AreEqual(3, restaurant.Seats);

            Assert.AreEqual(UpgradeResult.Upgraded, game.UpgradeBuilding(BuildingId.Restaurant));
            Assert.AreEqual(5, restaurant.Seats);
            Assert.AreEqual(1500, game.Coins);
            Assert.AreEqual(1200, game.GetUpgradeCost(BuildingId.Restaurant), "The next level costs more.");

            Assert.AreEqual(UpgradeResult.Upgraded, game.UpgradeBuilding(BuildingId.Restaurant));
            Assert.AreEqual(7, restaurant.Seats);
            Assert.AreEqual(300, game.Coins);

            Assert.AreEqual(UpgradeResult.MaxLevel, game.UpgradeBuilding(BuildingId.Restaurant));
            Assert.AreEqual(0, game.GetUpgradeCost(BuildingId.Restaurant));
            Assert.AreEqual(300, game.Coins, "MAX LEVEL costs nothing.");
            CollectionAssert.AreEqual(new[] { BuildingId.Restaurant, BuildingId.Restaurant }, upgraded);
            Assert.AreEqual(3, game.GetBuilding(BuildingId.Reception).Seats, "Only the bought building grows.");
        }

        [Test]
        public void TheNextWaveUsesTheNewSeats()
        {
            _config.waves[0].food = 30; // a crowded Food wave, so the Restaurant (no Worker) fills every seat it has
            var game = NewGame(500);
            Assert.AreEqual(UpgradeResult.Upgraded, game.UpgradeBuilding(BuildingId.Restaurant));
            Assert.IsTrue(game.StartWave());

            int mostSeated = 0;
            for (int i = 0; i < 100_000 && game.Phase == GamePhase.WaveActive; i++)
            {
                game.Tick(0.1);
                mostSeated = System.Math.Max(mostSeated, game.GetSeatedCount(BuildingId.Restaurant));
            }

            Assert.AreEqual(5, mostSeated, "The Restaurant seats 5 guests at once, not 3.");
        }

        [Test]
        public void ShortOfCoinsNothingChanges()
        {
            var game = NewGame(499);
            var before = Snapshot(game, BuildingId.Restaurant);

            Assert.IsFalse(game.CanUpgrade(BuildingId.Restaurant));
            Assert.AreEqual(UpgradeResult.NotEnoughCoins, game.UpgradeBuilding(BuildingId.Restaurant));
            Assert.AreEqual(ManagerHireResult.NotEnoughCoins, game.HireManager(BuildingId.Restaurant));

            Assert.AreEqual(before, Snapshot(game, BuildingId.Restaurant));
            Assert.AreEqual(UpgradeResult.NotEnoughCoins, game.CheckUpgrade(BuildingId.BeachBar), "Every building alike.");
        }

        [Test]
        public void ExactlyEnoughCoinsIsEnough()
        {
            var game = NewGame(800);
            Assert.AreEqual(ManagerHireResult.Hired, game.HireManager(BuildingId.Restaurant));
            Assert.AreEqual(0, game.Coins);
            Assert.IsTrue(game.GetBuilding(BuildingId.Restaurant).HasManager);
        }

        [Test]
        public void NothingIsBoughtDuringAWave()
        {
            _config.wave.incomingDuration = 5f; // the boat this time
            var game = NewGame(100_000);
            Assert.IsTrue(game.StartWave());
            Assert.AreEqual(GamePhase.WaveIncoming, game.Phase);
            AssertNothingCanBeBought(game, "WAVE_INCOMING");

            game.Tick(6);
            Assert.AreEqual(GamePhase.WaveActive, game.Phase);
            AssertNothingCanBeBought(game, "WAVE_ACTIVE");

            for (int i = 0; i < 100_000 && game.Phase == GamePhase.WaveActive; i++) game.Tick(0.1);
            Assert.AreEqual(GamePhase.WaveResolving, game.Phase);
            AssertNothingCanBeBought(game, "WAVE_RESOLVING");

            Assert.IsTrue(game.FinishResolving());
            Assert.AreEqual(GamePhase.WaveComplete, game.Phase);
            AssertNothingCanBeBought(game, "WAVE_COMPLETE");

            Assert.IsTrue(game.ClaimRewards());
            Assert.AreEqual(UpgradeResult.Upgraded, game.UpgradeBuilding(BuildingId.Restaurant), "Back in AWAITING_WAVE it works.");
        }

        private static void AssertNothingCanBeBought(ResortGame game, string phase)
        {
            var before = Snapshot(game, BuildingId.Restaurant);
            Assert.AreEqual(UpgradeResult.NotAllowedNow, game.UpgradeBuilding(BuildingId.Restaurant), $"{phase}: no upgrade (WR6).");
            Assert.AreEqual(ManagerHireResult.NotAllowedNow, game.HireManager(BuildingId.Restaurant), $"{phase}: no hiring.");
            Assert.AreEqual(before, Snapshot(game, BuildingId.Restaurant), $"{phase}: nothing spent.");
        }

        [Test]
        public void NothingIsBoughtAfterTheLastWave()
        {
            var game = NewGame(0);
            while (game.HasNextWave) PlayAndClaim(game);

            Assert.AreEqual(GamePhase.AwaitingWave, game.Phase);
            Assert.AreEqual(UpgradeResult.NotAllowedNow, game.CheckUpgrade(BuildingId.Restaurant), "ALL WAVES PLAYED: nothing to buy for.");
            Assert.AreEqual(ManagerHireResult.NotAllowedNow, game.CheckHireManager(BuildingId.Restaurant));
        }

        [Test]
        public void ABuildingNotOnTheIslandCannotBeUpgraded()
        {
            var game = NewGame(100_000);
            Assert.AreEqual(UpgradeResult.NotOnIsland, game.UpgradeBuilding(BuildingId.Pool));
            Assert.AreEqual(100_000, game.Coins);
        }

        [Test]
        public void TheUnlockCostsItsCoinsAndWaitsWhenThePlayerIsShort()
        {
            var game = NewGame(0);
            for (int i = 0; i < 3; i++) PlayAndClaim(game);
            Assert.IsTrue(game.IsUnlockOffered, "Wave 3 reached: the Pool is offered.");

            // One Coin short (the price is this test's own copy of the config): the offer stays, the unlock waits.
            int coins = game.Coins;
            _config.GetBuilding(BuildingId.Pool).unlockCost = coins + 1;

            Assert.IsFalse(game.CanUnlock(BuildingId.Pool));
            Assert.IsTrue(game.CanOfferUnlock(BuildingId.Pool), "The card still shows, with what is missing.");
            Assert.AreEqual(UnlockResult.NotEnoughCoins, game.UnlockBuilding(BuildingId.Pool));
            Assert.IsFalse(game.IsOnIsland(BuildingId.Pool));
            Assert.AreEqual(coins, game.Coins);
            Assert.IsTrue(game.IsUnlockOffered, "Refused, not answered: the offer stays.");

            // One more wave's Coins and it's affordable from the construction site, for its price.
            game.SkipUnlock();
            PlayAndClaim(game);
            Assert.IsFalse(game.IsUnlockOffered);
            Assert.IsTrue(game.CanUnlock(BuildingId.Pool));
            coins = game.Coins;
            Assert.AreEqual(UnlockResult.Unlocked, game.UnlockBuilding(BuildingId.Pool));
            Assert.AreEqual(coins - _config.GetBuilding(BuildingId.Pool).unlockCost, game.Coins);
        }

        [Test]
        public void AnAlreadyHiredManagerCostsNothingMore()
        {
            var game = NewGame(1000);
            Assert.AreEqual(ManagerHireResult.Hired, game.HireManager(BuildingId.BeachBar));
            Assert.AreEqual(200, game.Coins);
            Assert.AreEqual(ManagerHireResult.AlreadyHired, game.HireManager(BuildingId.BeachBar));
            Assert.AreEqual(200, game.Coins);
        }

        [Test]
        public void WithZeroPricesEverythingIsFree()
        {
            foreach (BuildingDefinition building in _config.buildings)
            {
                building.unlockCost = 0;
                foreach (BuildingLevel level in building.levels) level.upgradeCost = 0;
            }

            _config.managers.hireCost = 0;
            var game = NewGame(0);

            Assert.AreEqual(UpgradeResult.Upgraded, game.UpgradeBuilding(BuildingId.Reception));
            Assert.AreEqual(ManagerHireResult.Hired, game.HireManager(BuildingId.Reception));
            Assert.AreEqual(0, game.Coins);
        }

        [Test]
        public void TheValidatorRejectsNegativeOrMisleadingPrices()
        {
            _config.managers.hireCost = -1;
            StringAssert.Contains("hireCost", Errors());
            _config.managers.hireCost = 800;

            _config.GetBuilding(BuildingId.Restaurant).levels[1].upgradeCost = -5;
            StringAssert.Contains("Restaurant level 2: upgradeCost", Errors());
            _config.GetBuilding(BuildingId.Restaurant).levels[1].upgradeCost = 500;

            _config.GetBuilding(BuildingId.Restaurant).levels[0].upgradeCost = 100;
            StringAssert.Contains("every building starts at level 1", Errors());
            _config.GetBuilding(BuildingId.Restaurant).levels[0].upgradeCost = 0;

            _config.GetBuilding(BuildingId.Pool).unlockCost = -1;
            StringAssert.Contains("Pool: unlockCost", Errors());
            _config.GetBuilding(BuildingId.Pool).unlockCost = 1200;

            _config.GetBuilding(BuildingId.Reception).unlockCost = 100;
            StringAssert.Contains("on the island from the start", Errors());
            _config.GetBuilding(BuildingId.Reception).unlockCost = 0;

            CollectionAssert.IsEmpty(GameConfigValidator.Validate(_config));
        }

        private string Errors() => string.Join("\n", GameConfigValidator.Validate(_config));
    }
}
