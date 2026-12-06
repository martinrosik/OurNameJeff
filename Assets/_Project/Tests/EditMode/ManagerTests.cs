using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ResortEmpire.Core;
using ResortEmpire.Editor;

namespace ResortEmpire.Tests
{
    /// <summary>
    /// Managers (GDD §7.2, Build doc §5): one named specialist per building that multiplies its service speed
    /// (manager_multiplier ×1.2), with or without a Worker. Never a requirement. Hired between waves only, for Coins.
    /// </summary>
    public class ManagerTests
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
            _config.coins.startingCoins = PlentyOfCoins; // these tests are about hiring, not saving up: prices are in ShopTests
        }

        [TearDown]
        public void DestroyConfig() => UnityEngine.Object.DestroyImmediate(_config);

        /// <summary>Plays the next wave untouched until everyone is served.</summary>
        private static WaveResult PlayWave(ResortGame game)
        {
            Assert.IsTrue(game.StartWave());
            for (int i = 0; i < 100_000 && game.Phase == GamePhase.WaveActive; i++) game.Tick(0.1);
            Assert.AreEqual(GamePhase.WaveResolving, game.Phase);
            return game.LastWaveResult;
        }

        private static void PlayAndContinue(ResortGame game)
        {
            PlayWave(game);
            Assert.IsTrue(game.FinishResolving());
            Assert.IsTrue(game.ContinueAfterWave());
        }

        [Test]
        public void EveryBuildingHasItsManagerInTheConfig()
        {
            var titles = _config.buildings.ToDictionary(b => b.building, b => b.managerTitle);
            Assert.AreEqual("Receptionist", titles[BuildingId.Reception]);
            Assert.AreEqual("Chef", titles[BuildingId.Restaurant]);
            Assert.AreEqual("Bartender", titles[BuildingId.BeachBar]);
            Assert.AreEqual("Lifeguard", titles[BuildingId.Pool]);
            Assert.AreEqual("Bellhop", titles[BuildingId.Bungalows]);
            Assert.AreEqual(1.2f, _config.managers.serviceMultiplier, 1e-6, "Build doc manager_multiplier ×1.2 (e.g.).");
            CollectionAssert.IsEmpty(GameConfigValidator.Validate(_config));
        }

        [Test]
        public void ANewGameHasNoManagersButCanHireThemBeforeTheFirstWave()
        {
            var game = new ResortGame(_config);

            Assert.AreEqual(0, game.ManagerCount);
            Assert.IsTrue(game.Buildings.All(b => !b.HasManager));
            Assert.IsTrue(game.CanHireManager(BuildingId.Restaurant));
            Assert.AreEqual(ManagerHireResult.BuildingNotOnIsland, game.HireManager(BuildingId.Pool), "Not before the Pool is unlocked.");
        }

        [Test]
        public void HiringAManagerPutsItOnTheBuildingForItsCost()
        {
            var game = new ResortGame(_config);
            int energy = game.Energy;
            var hired = new List<BuildingId>();
            game.ManagerHired += hired.Add;

            Assert.AreEqual(ManagerHireResult.Hired, game.HireManager(BuildingId.Restaurant));

            Assert.IsTrue(game.GetBuilding(BuildingId.Restaurant).HasManager);
            Assert.AreEqual("Chef", game.GetBuilding(BuildingId.Restaurant).ManagerTitle);
            Assert.AreEqual(1, game.ManagerCount);
            CollectionAssert.AreEqual(new[] { BuildingId.Restaurant }, hired);
            Assert.AreEqual(PlentyOfCoins - _config.managers.hireCost, game.Coins, "Paid in Coins (UI doc S5: 800).");
            Assert.AreEqual(energy, game.Energy, "Never Energy.");
            Assert.AreEqual(2, game.WorkerCount, "A Manager is not a Worker.");
            Assert.AreEqual(ManagerHireResult.AlreadyHired, game.HireManager(BuildingId.Restaurant), "One per building.");
        }

        [Test]
        public void AManagerMakesTheBuildingServeFasterWithOrWithoutAWorker()
        {
            var game = new ResortGame(_config);
            double staffed = game.GetServiceSeconds(BuildingId.Reception);
            double empty = game.GetServiceSeconds(BuildingId.Restaurant);

            game.HireManager(BuildingId.Reception);
            game.HireManager(BuildingId.Restaurant);

            double multiplier = _config.managers.serviceMultiplier; // 1.2 stored as a float
            Assert.AreEqual(10.0, game.GetServiceSeconds(BuildingId.Reception), 1e-4, "12 s with a Worker becomes 10 s.");
            Assert.AreEqual(staffed / multiplier, game.GetServiceSeconds(BuildingId.Reception), 1e-6);
            Assert.AreEqual(empty / multiplier, game.GetServiceSeconds(BuildingId.Restaurant), 1e-6, "Without a Worker it helps too.");
            Assert.Greater(game.GetServiceSeconds(BuildingId.Restaurant), game.GetServiceSeconds(BuildingId.Reception), "A Worker still matters more.");
        }

        [Test]
        public void AManagerServesTheWaveFasterAndNoWorse()
        {
            var without = new ResortGame(_config);
            WaveResult plain = PlayWave(without);

            var with = new ResortGame(_config);
            with.HireManager(BuildingId.Restaurant); // the building without a Worker
            WaveResult managed = PlayWave(with);

            Assert.AreEqual(plain.UnitsServed, managed.UnitsServed, "Everyone is served either way.");
            Assert.Less(managed.Duration, plain.Duration, "The slow building finishes sooner.");
            Assert.GreaterOrEqual(managed.Satisfaction, plain.Satisfaction - 1e-6, "Faster service never lowers satisfaction.");
        }

        [Test]
        public void NoHiringDuringAWave()
        {
            var game = new ResortGame(_config);
            Assert.IsTrue(game.StartWave());

            Assert.IsFalse(game.CanHireManager(BuildingId.Restaurant));
            Assert.AreEqual(ManagerHireResult.NotAllowedNow, game.HireManager(BuildingId.Restaurant));
            Assert.IsFalse(game.GetBuilding(BuildingId.Restaurant).HasManager);
        }

        [Test]
        public void TheManagerStaysForTheNextWavesAndWorkerMoves()
        {
            var game = new ResortGame(_config);
            game.HireManager(BuildingId.BeachBar);

            Assert.AreEqual(WorkerMoveResult.Moved, game.MoveWorker(BuildingId.BeachBar, BuildingId.Restaurant));
            PlayAndContinue(game);

            Assert.IsTrue(game.GetBuilding(BuildingId.BeachBar).HasManager, "Managers stay put; only Workers move.");
            Assert.IsFalse(game.GetBuilding(BuildingId.Restaurant).HasManager);
            Assert.IsTrue(game.CanHireManager(BuildingId.Restaurant), "Hiring works again between waves.");
        }

        [Test]
        public void AnUnlockedBuildingCanHireItsManager()
        {
            var game = new ResortGame(_config);
            for (int i = 0; i < 3; i++) PlayAndContinue(game);
            game.UnlockBuilding(BuildingId.Pool);

            Assert.AreEqual(ManagerHireResult.Hired, game.HireManager(BuildingId.Pool));
            Assert.AreEqual("Lifeguard", game.GetBuilding(BuildingId.Pool).ManagerTitle);
        }

        [Test]
        public void ManagersCanBeTurnedOff()
        {
            _config.managers.enabled = false;
            var game = new ResortGame(_config);

            Assert.IsFalse(game.CanHireManager(BuildingId.Restaurant));
            Assert.AreEqual(ManagerHireResult.NoManagerHere, game.HireManager(BuildingId.Restaurant));
        }

        [Test]
        public void TheValidatorRejectsAManagerThatSlowsABuildingDown()
        {
            _config.managers.serviceMultiplier = 0.8f;

            List<string> errors = GameConfigValidator.Validate(_config);
            Assert.IsTrue(errors.Any(e => e.Contains("serviceMultiplier")), string.Join("\n", errors));
        }

        [Test]
        public void TheTutorialPracticeWaveHasNoManagers()
        {
            var tutorial = UnityEngine.ScriptableObject.CreateInstance<TutorialConfig>();
            tutorial.practiceWave = new WaveDefinition { guests = 9, rooms = 9, drinks = 9, food = 9 };
            GameConfig practice = tutorial.CreatePracticeConfig(_config);
            try
            {
                Assert.IsFalse(new ResortGame(practice).CanHireManager(BuildingId.Restaurant));
                Assert.IsTrue(_config.managers.enabled, "The prototype config keeps them.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(practice);
                UnityEngine.Object.DestroyImmediate(tutorial);
            }
        }
    }
}
