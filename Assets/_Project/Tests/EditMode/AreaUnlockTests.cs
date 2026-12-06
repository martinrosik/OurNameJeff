using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ResortEmpire.Core;
using ResortEmpire.Editor;

namespace ResortEmpire.Tests
{
    /// <summary>
    /// Area unlock (UI doc S9, Build doc §4.8): the Pool is offered after wave 3 and the Bungalows after wave 6. Each comes
    /// with one Worker and adds its need from the next wave; an area that isn't unlocked never spawns its need (WR9).
    /// Between waves only (WR6), for the area's cost in Coins (the prices are checked in ShopTests).
    /// </summary>
    public class AreaUnlockTests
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
            _config.coins.startingCoins = PlentyOfCoins; // these tests are about unlocking, not saving up: prices are in ShopTests
        }

        [TearDown]
        public void DestroyConfig() => UnityEngine.Object.DestroyImmediate(_config);

        /// <summary>Plays the next wave untouched, completes it and presses Continue (back to AWAITING_WAVE).</summary>
        private static void PlayAndContinue(ResortGame game)
        {
            Assert.IsTrue(game.StartWave());
            for (int i = 0; i < 100_000 && game.Phase == GamePhase.WaveActive; i++) game.Tick(0.1);
            Assert.IsTrue(game.FinishResolving());
            Assert.IsTrue(game.ContinueAfterWave());
            Assert.AreEqual(GamePhase.AwaitingWave, game.Phase);
        }

        private static void PlayWaves(ResortGame game, int count)
        {
            for (int i = 0; i < count; i++) PlayAndContinue(game);
        }

        [Test]
        public void TheConfigUnlocksThePoolAfterWave3AndTheBungalowsAfterWave6()
        {
            Assert.AreEqual(3, _config.GetBuilding(BuildingId.Pool).unlockAfterWave);
            Assert.AreEqual(NeedId.Relax, _config.GetBuilding(BuildingId.Pool).need);
            Assert.AreEqual(6, _config.GetBuilding(BuildingId.Bungalows).unlockAfterWave);
            Assert.AreEqual(NeedId.OceanView, _config.GetBuilding(BuildingId.Bungalows).need);
            CollectionAssert.IsEmpty(GameConfigValidator.Validate(_config));
        }

        [Test]
        public void ANewGameStartsWithTheThreeStartingBuildingsOnly()
        {
            var game = new ResortGame(_config);

            CollectionAssert.AreEqual(
                new[] { BuildingId.Reception, BuildingId.Restaurant, BuildingId.BeachBar },
                game.Buildings.Select(b => b.Id));
            Assert.IsFalse(game.IsOnIsland(BuildingId.Pool));
            Assert.IsFalse(game.IsOnIsland(BuildingId.Bungalows));
            Assert.AreEqual(NeedState.Locked, game.GetNeedState(NeedId.Relax));
            Assert.AreEqual(NeedState.Locked, game.GetNeedState(NeedId.OceanView));
            Assert.IsFalse(game.IsUnlockOffered);
            Assert.IsFalse(game.IsUnlockReached(BuildingId.Pool));
        }

        [Test]
        public void ThePoolIsNotOfferedBeforeWave3IsComplete()
        {
            var game = new ResortGame(_config);
            PlayWaves(game, 2);

            Assert.IsFalse(game.IsUnlockOffered);
            Assert.IsFalse(game.CanUnlock(BuildingId.Pool));
            Assert.AreEqual(UnlockResult.NotReachedYet, game.UnlockBuilding(BuildingId.Pool));
            Assert.IsFalse(game.IsOnIsland(BuildingId.Pool));
        }

        [Test]
        public void AfterWave3ThePoolIsOfferedBeforeTheNextWave()
        {
            var game = new ResortGame(_config);
            PlayWaves(game, 3);

            Assert.AreEqual(GamePhase.AwaitingWave, game.Phase);
            Assert.IsTrue(game.IsUnlockOffered);
            Assert.AreEqual(BuildingId.Pool, game.UnlockOffer.building);
            Assert.IsTrue(game.CanUnlock(BuildingId.Pool));
            Assert.IsFalse(game.CanUnlock(BuildingId.Bungalows), "The Bungalows wait for wave 6.");
        }

        [Test]
        public void UnlockingThePoolAddsItWithItsOwnWorkerForItsCost()
        {
            var game = new ResortGame(_config);
            PlayWaves(game, 3);
            int workersBefore = game.WorkerCount;
            int coins = game.Coins;
            var unlocked = new List<BuildingId>();
            game.BuildingUnlocked += unlocked.Add;

            Assert.AreEqual(UnlockResult.Unlocked, game.UnlockBuilding(BuildingId.Pool));

            Assert.IsTrue(game.IsOnIsland(BuildingId.Pool));
            Assert.IsTrue(game.GetBuilding(BuildingId.Pool).HasWorker, "The Worker comes with the area and stands on it.");
            Assert.AreEqual(workersBefore + 1, game.WorkerCount);
            Assert.AreEqual(game.Buildings.Count - 1, game.WorkerCount, "Still one fewer Worker than buildings.");
            Assert.AreEqual(_config.GetBuilding(BuildingId.Pool).GetLevel(1).seats, game.GetBuilding(BuildingId.Pool).Seats);
            CollectionAssert.AreEqual(new[] { BuildingId.Pool }, unlocked);
            Assert.IsFalse(game.IsUnlockOffered, "The offer closes once it's unlocked.");
            Assert.AreEqual(NeedState.Ok, game.GetNeedState(NeedId.Relax));
            Assert.AreEqual(UnlockResult.AlreadyOnIsland, game.UnlockBuilding(BuildingId.Pool));
            Assert.AreEqual(coins - _config.GetBuilding(BuildingId.Pool).unlockCost, game.Coins, "Paid once, in Coins (1,200).");
        }

        [Test]
        public void AnUnlockedPoolBringsRelaxIntoTheNextWave()
        {
            var game = new ResortGame(_config);
            PlayWaves(game, 3);
            game.UnlockBuilding(BuildingId.Pool);

            WaveForecast wave4 = game.GetNextWaveForecast();
            Assert.AreEqual(_config.waves[3].relax, wave4.GetDemand(NeedId.Relax), "Wave 4 debuts Relax at the table's (soft) volume.");

            Assert.IsTrue(game.StartWave());
            Assert.AreEqual(_config.waves[3].relax, game.GetNeedStatus(NeedId.Relax).Total);
        }

        [Test]
        public void WR9_LaterLeavesAConstructionSiteAndRelaxNeverSpawns()
        {
            var game = new ResortGame(_config);
            PlayWaves(game, 3);

            Assert.IsTrue(game.SkipUnlock());

            Assert.IsFalse(game.IsUnlockOffered);
            Assert.IsFalse(game.IsOnIsland(BuildingId.Pool));
            Assert.IsTrue(game.IsUnlockReached(BuildingId.Pool), "The island shows its construction site.");
            Assert.IsTrue(game.CanUnlock(BuildingId.Pool), "A tap on the site can still unlock it.");
            Assert.AreEqual(0, game.GetNextWaveForecast().GetDemand(NeedId.Relax));

            Assert.IsTrue(game.StartWave());
            Assert.AreEqual(0, game.GetNeedStatus(NeedId.Relax).Total, "WR9: no building, no Relax guests.");
            Assert.IsTrue(game.IsUnlockReached(BuildingId.Pool), "The site stays during the wave.");
        }

        [Test]
        public void StartingTheWaveWithoutAnAnswerLeavesItForLater()
        {
            var game = new ResortGame(_config);
            PlayWaves(game, 3);

            PlayAndContinue(game);

            Assert.IsFalse(game.IsOnIsland(BuildingId.Pool));
            Assert.IsFalse(game.IsUnlockOffered, "Not offered again after every wave: the construction site is.");
            Assert.IsTrue(game.CanUnlock(BuildingId.Pool));
            Assert.AreEqual(UnlockResult.Unlocked, game.UnlockBuilding(BuildingId.Pool), "Unlockable later from the site.");
        }

        [Test]
        public void WR6_NoUnlockDuringAWave()
        {
            var game = new ResortGame(_config);
            PlayWaves(game, 3);
            game.SkipUnlock();
            Assert.IsTrue(game.StartWave());

            Assert.IsFalse(game.CanUnlock(BuildingId.Pool));
            Assert.AreEqual(UnlockResult.NotAllowedNow, game.UnlockBuilding(BuildingId.Pool));
            Assert.IsFalse(game.IsOnIsland(BuildingId.Pool));
        }

        [Test]
        public void AfterWave6TheBungalowsAreOfferedAndBringOceanView()
        {
            var game = new ResortGame(_config);
            PlayWaves(game, 3);
            game.UnlockBuilding(BuildingId.Pool);
            PlayWaves(game, 3);

            Assert.AreEqual(BuildingId.Bungalows, game.UnlockOffer?.building);
            Assert.AreEqual(UnlockResult.Unlocked, game.UnlockBuilding(BuildingId.Bungalows));

            CollectionAssert.AreEqual(
                _config.buildings.Select(b => b.building),
                game.Buildings.Select(b => b.Id),
                "The island lists its buildings in config order, whatever the unlock order.");
            Assert.AreEqual(4, game.WorkerCount);
            Assert.AreEqual(_config.waves[6].oceanView, game.GetNextWaveForecast().GetDemand(NeedId.OceanView));
        }

        [Test]
        public void EveryWaveIsStillHarderThanTheOneBeforeWithBothUnlocks()
        {
            var game = new ResortGame(_config);
            game.UnlockBuilding(BuildingId.Pool); // not yet: the wave isn't reached
            Assert.IsFalse(game.IsOnIsland(BuildingId.Pool));

            PlayWaves(game, 3);
            game.UnlockBuilding(BuildingId.Pool);
            PlayWaves(game, 3);
            game.UnlockBuilding(BuildingId.Bungalows);

            for (int i = 1; i < _config.waves.Count; i++)
            {
                Assert.Greater(
                    WaveProgression.GetTotalDemand(game.GetForecast(i)),
                    WaveProgression.GetTotalDemand(game.GetForecast(i - 1)),
                    $"Wave {i + 1}");
            }
        }

        [Test]
        public void TheValidatorRejectsAnUnlockThatStartsWithAWorker()
        {
            _config.GetBuilding(BuildingId.Pool).staffedAtStart = true;

            List<string> errors = GameConfigValidator.Validate(_config);
            Assert.IsTrue(errors.Any(e => e.Contains("Pool") && e.Contains("Worker")), string.Join("\n", errors));
        }

        [Test]
        public void TheValidatorRejectsAnUnlockAfterTheLastWave()
        {
            _config.GetBuilding(BuildingId.Bungalows).unlockAfterWave = _config.waves.Count;

            List<string> errors = GameConfigValidator.Validate(_config);
            Assert.IsTrue(errors.Any(e => e.Contains("Bungalows") && e.Contains("never reached")), string.Join("\n", errors));
        }

        [Test]
        public void TheTutorialPracticeWavePlaysTheStartingIslandOnly()
        {
            var tutorial = UnityEngine.ScriptableObject.CreateInstance<TutorialConfig>();
            tutorial.practiceWave = new WaveDefinition { guests = 9, rooms = 9, drinks = 9, food = 9 };
            GameConfig practice = tutorial.CreatePracticeConfig(_config);
            try
            {
                Assert.IsTrue(practice.buildings.All(b => b.IsOnIslandAtStart));
                CollectionAssert.IsEmpty(GameConfigValidator.Validate(practice));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(practice);
                UnityEngine.Object.DestroyImmediate(tutorial);
            }
        }
    }
}
