using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ResortEmpire.Core;
using ResortEmpire.Editor;

namespace ResortEmpire.Tests
{
    /// <summary>
    /// Energy (GDD §7.5, Build doc §4.6): an optional boost, never a gate.
    /// <list type="number">
    /// <item>Earned by finishing a wave, and [MVP] by serving a VIP visit, by its rating.</item>
    /// <item>Spent on Speed Up at an overloaded building: it serves faster for a while.</item>
    /// <item>After the set time the building is back to normal, and it gets no second Speed Up in that wave.</item>
    /// <item>5 stars stay reachable without spending any Energy (HR2, WR8).</item>
    /// </list>
    /// </summary>
    public class EnergyTests
    {
        private GameConfig _config;

        private EnergySettings Energy => _config.energy;

        [SetUp]
        public void CreateConfig()
        {
            _config = PrototypeConfigDefaults.Create();
            _config.wave.incomingDuration = 0f; // skip the boat so Tick(t) is wave time t
            _config.wave.suddenRushEnabled = false; // the plain waves of the table
            _config.vip.enabled = false;
        }

        [TearDown]
        public void DestroyConfig() => UnityEngine.Object.DestroyImmediate(_config);

        private ResortGame NewGame(int startingEnergy = 0)
        {
            Energy.startingEnergy = startingEnergy;
            return new ResortGame(_config);
        }

        /// <summary>
        /// Wave 1 with far more Food than the Restaurant (no Worker, about 36 s a guest on 3 seats) can serve: its queue
        /// grows past the bottleneck threshold within seconds. Rooms and Drinks stay small.
        /// </summary>
        private void OverloadFoodInWave1(int food = 30)
        {
            _config.waves[0].food = food;
            _config.waves[0].rooms = 4;
            _config.waves[0].drinks = 4;
        }

        /// <summary>Ticks in small steps until <paramref name="condition"/> holds; fails if it never does.</summary>
        private static void TickUntil(ResortGame game, Func<bool> condition, string what, double step = 0.1, int maxSteps = 100_000)
        {
            for (int i = 0; i < maxSteps && !condition(); i++) game.Tick(step);
            Assert.IsTrue(condition(), what);
        }

        /// <summary>Starts wave 1 and ticks until the Restaurant is overloaded (BOTTLENECK).</summary>
        private static void StartUntilFoodOverloaded(ResortGame game)
        {
            Assert.IsTrue(game.StartWave());
            TickUntil(game, () => game.GetBuildingState(BuildingId.Restaurant) == NeedState.Bottleneck, "The Restaurant gets overloaded.");
        }

        /// <summary>Plays the started wave to WAVE_RESOLVING.</summary>
        private static WaveResult FinishWave(ResortGame game)
        {
            for (int i = 0; i < 100_000 && game.Phase == GamePhase.WaveActive; i++) game.Tick(0.1);
            Assert.AreEqual(GamePhase.WaveResolving, game.Phase, "The wave ends once everyone is served.");
            return game.LastWaveResult;
        }

        // 1. Earning Energy

        [Test]
        public void ANewGameStartsWithTheStartingEnergy()
        {
            Assert.AreEqual(0, NewGame().Energy, "Energy comes from finished waves, not from the start.");
            Assert.AreEqual(5, NewGame(startingEnergy: 5).Energy);
        }

        [TestCase(WaveRating.OneStar, 0)]
        [TestCase(WaveRating.TwoStars, 1)]
        [TestCase(WaveRating.ThreeStars, 2)]
        [TestCase(WaveRating.FourStars, 3)]
        [TestCase(WaveRating.FiveStars, 5)]
        [TestCase(WaveRating.Perfect, 5)]
        public void AWaveDropsEnergyByItsRating(WaveRating rating, int expected)
        {
            Assert.AreEqual(expected, Energy.GetGain(rating), "Build doc §4.6: drop [0, 1, 2, 3, 5]; Perfect pays like 5 stars.");
        }

        [Test]
        public void TheDropIsNeverNegativeEvenIfTheConfigSaysSo()
        {
            Energy.gainPerRating = new[] { -3, 1, 2, 3, 5, 5 };
            Assert.AreEqual(0, Energy.GetGain(WaveRating.OneStar));

            Energy.gainPerRating = new[] { 1, 2 };
            Assert.AreEqual(0, Energy.GetGain(WaveRating.Perfect), "A missing value pays nothing.");
        }

        [Test]
        public void FinishingAWaveAddsItsEnergy()
        {
            ResortGame game = NewGame();
            Assert.IsTrue(game.StartWave());
            WaveResult result = FinishWave(game);

            Assert.AreEqual(Energy.GetGain(result.Rating), result.EnergyGain);
            Assert.Greater(result.EnergyGain, 0, "Wave 1 played untouched still earns Energy.");
            Assert.AreEqual(0, game.Energy, "Paid with the result, not before.");

            Assert.IsTrue(game.FinishResolving());
            Assert.AreEqual(0, game.Energy, "Shown on Wave Complete, added by Claim Rewards.");
            Assert.IsTrue(game.ClaimRewards());
            Assert.AreEqual(result.EnergyGain, game.Energy);
        }

        [Test]
        public void EnergyAddsUpOverWavesWithNoCap()
        {
            Energy.gainPerRating = new[] { 40, 40, 40, 40, 40, 40 };
            ResortGame game = NewGame(startingEnergy: 30);

            for (int wave = 0; wave < 3; wave++)
            {
                Assert.IsTrue(game.StartWave());
                FinishWave(game);
                Assert.IsTrue(game.FinishResolving());
                Assert.IsTrue(game.ContinueAfterWave());
            }

            Assert.AreEqual(30 + 3 * 40, game.Energy, "No cap in the prototype (Build doc §4.6).");
        }

        [Test]
        public void EnergyNeverGrowsWithTimeAlone()
        {
            ResortGame game = NewGame(startingEnergy: 4);
            game.Tick(10_000); // AWAITING_WAVE: nothing runs
            Assert.AreEqual(4, game.Energy, "No regeneration over time (GDD §7.5).");
        }

        [Test]
        public void ServingAVipGroupAddsTheVipEnergy()
        {
            _config.vip.enabled = true;
            _config.vip.firstWave = 1; // the VIP group asks to join wave 1
            ResortGame game = NewGame();

            Assert.IsTrue(game.AcceptVip());
            Assert.IsTrue(game.StartWave());
            WaveResult result = FinishWave(game);

            Assert.IsNotNull(result.Vip);
            Assert.AreEqual(Energy.GetGain(result.Rating), result.EnergyGain, "The wave pays the wave table.");
            Assert.AreEqual(_config.vip.GetEnergyGain(result.Vip.Rating), result.Vip.EnergyGain, "The VIPs pay the VIP table on top.");
            Assert.IsTrue(game.FinishResolving());
            Assert.IsTrue(game.ClaimRewards());
            Assert.AreEqual(result.EnergyGain + result.Vip.EnergyGain, game.Energy);
        }

        [Test]
        public void TheVipTablePaysMoreThanAnOrdinaryWave()
        {
            foreach (WaveRating rating in Enum.GetValues(typeof(WaveRating)))
            {
                Assert.GreaterOrEqual(_config.vip.GetEnergyGain(rating), Energy.GetGain(rating), $"{rating}: a VIP is a spike reward.");
            }
        }

        // 2. Speed Up on an overloaded building

        [Test]
        public void SpeedUpOnlyWorksDuringTheWaveOnAnOverloadedBuilding()
        {
            OverloadFoodInWave1();
            ResortGame game = NewGame(startingEnergy: 10);

            Assert.AreEqual(SpeedUpResult.NotAllowedNow, game.SpeedUp(BuildingId.Restaurant), "Not before the wave.");

            Assert.IsTrue(game.StartWave());
            game.Tick(1);
            Assert.AreEqual(NeedState.Ok, game.GetBuildingState(BuildingId.Restaurant));
            Assert.IsFalse(game.CanSpeedUp(BuildingId.Restaurant));
            Assert.AreEqual(SpeedUpResult.NotOverloaded, game.SpeedUp(BuildingId.Restaurant), "Not on a building that copes.");
            Assert.AreEqual(SpeedUpResult.NotOverloaded, game.SpeedUp(BuildingId.Reception));

            TickUntil(game, () => game.GetBuildingState(BuildingId.Restaurant) == NeedState.Bottleneck, "The Restaurant gets overloaded.");
            Assert.IsTrue(game.CanSpeedUp(BuildingId.Restaurant));
            Assert.AreEqual(10, game.Energy, "Asking costs nothing.");
        }

        [Test]
        public void SpeedUpStillWorksWhileTheBuildingIsCatchingUpButStillOverloaded()
        {
            OverloadFoodInWave1(food: 20); // a staffed Restaurant (~0.25/s) is faster than 20 Food over 90 s (~0.22/s)
            ResortGame game = NewGame(startingEnergy: 10);
            StartUntilFoodOverloaded(game);

            // A Worker moves in: "catching up", but the queue is still over the threshold.
            Assert.AreEqual(WorkerMoveResult.Moved, game.MoveWorker(BuildingId.Reception, BuildingId.Restaurant));
            Assert.AreEqual(NeedState.Recovering, game.GetBuildingState(BuildingId.Restaurant));
            Assert.Greater(game.GetNeedStatus(NeedId.Food).Waiting, _config.wave.bottleneckThreshold);

            Assert.AreEqual(SpeedUpResult.Started, game.SpeedUp(BuildingId.Restaurant));
        }

        [Test]
        public void WithoutEnoughEnergyNothingChangesAndTheBuildingKeepsServing()
        {
            OverloadFoodInWave1();
            ResortGame game = NewGame(startingEnergy: Energy.speedUpCost - 1);
            StartUntilFoodOverloaded(game);
            double slow = game.GetServiceSeconds(BuildingId.Restaurant);
            int served = game.GetNeedStatus(NeedId.Food).Served;

            Assert.IsFalse(game.CanSpeedUp(BuildingId.Restaurant));
            Assert.AreEqual(SpeedUpResult.NotEnoughEnergy, game.SpeedUp(BuildingId.Restaurant));
            Assert.AreEqual(Energy.speedUpCost - 1, game.Energy, "Nothing is spent.");
            Assert.AreEqual(slow, game.GetServiceSeconds(BuildingId.Restaurant), 1e-9);
            Assert.IsFalse(game.HasUsedSpeedUp(BuildingId.Restaurant), "The building can still have its Speed Up later.");

            game.Tick(40);
            Assert.Greater(game.GetNeedStatus(NeedId.Food).Served, served, "HR1: the building keeps serving without Energy.");
        }

        [Test]
        public void SpeedUpSpendsItsCostAndHalvesTheServiceTimeAtOnce()
        {
            OverloadFoodInWave1();
            ResortGame game = NewGame(startingEnergy: 10);
            StartUntilFoodOverloaded(game);
            double before = game.GetServiceSeconds(BuildingId.Restaurant);
            double speedBefore = game.CurrentWave.GetServiceSpeed(NeedId.Food);
            BuildingId? started = null;
            game.SpeedUpStarted += building => started = building;

            Assert.AreEqual(SpeedUpResult.Started, game.SpeedUp(BuildingId.Restaurant));

            Assert.AreEqual(10 - Energy.speedUpCost, game.Energy);
            Assert.AreEqual(BuildingId.Restaurant, started);
            Assert.IsTrue(game.IsSpeedUpActive(BuildingId.Restaurant));
            Assert.AreEqual(before * (1 - Energy.speedUpReduction), game.GetServiceSeconds(BuildingId.Restaurant), 1e-6, "energy_speed_reduction_pct 0.50: half the service time.");
            Assert.AreEqual(speedBefore * 2, game.CurrentWave.GetServiceSpeed(NeedId.Food), 1e-9, "Also for the guests already seated.");
            Assert.AreEqual(_config.buildings[1].GetLevel(1).seats, game.GetBuilding(BuildingId.Restaurant).Seats, "HR7: seats never change.");
            Assert.IsFalse(game.IsSpeedUpActive(BuildingId.Reception), "Only that building.");
        }

        // 3. The set time, then hidden for the rest of the wave

        [Test]
        public void SpeedUpEndsAfterItsDurationAndTheBuildingGetsNoSecondOneThisWave()
        {
            OverloadFoodInWave1(food: 60); // still overloaded when the Speed Up runs out
            ResortGame game = NewGame(startingEnergy: 20);
            StartUntilFoodOverloaded(game);
            double normal = game.GetServiceSeconds(BuildingId.Restaurant);
            int ended = 0;
            game.SpeedUpEnded += building =>
            {
                Assert.AreEqual(BuildingId.Restaurant, building);
                ended++;
            };

            Assert.AreEqual(SpeedUpResult.Started, game.SpeedUp(BuildingId.Restaurant));
            game.Tick(Energy.speedUpDuration - 0.1);
            Assert.IsTrue(game.IsSpeedUpActive(BuildingId.Restaurant), "Still running just before its time is up.");
            Assert.AreEqual(0.1, game.CurrentWave.GetSpeedUpRemaining(NeedId.Food), 1e-6);
            Assert.AreEqual(0, ended);

            game.Tick(0.2);
            Assert.IsFalse(game.IsSpeedUpActive(BuildingId.Restaurant), "Over after speedUpDuration seconds of wave time.");
            Assert.AreEqual(1, ended);
            Assert.AreEqual(normal, game.GetServiceSeconds(BuildingId.Restaurant), 1e-9, "Back to its normal speed.");

            Assert.AreEqual(NeedState.Bottleneck, game.GetBuildingState(BuildingId.Restaurant), "Still overloaded...");
            Assert.IsTrue(game.HasUsedSpeedUp(BuildingId.Restaurant));
            Assert.IsFalse(game.CanSpeedUp(BuildingId.Restaurant), "...but no button until the wave ends.");
            Assert.AreEqual(SpeedUpResult.AlreadyUsed, game.SpeedUp(BuildingId.Restaurant));
            Assert.AreEqual(20 - Energy.speedUpCost, game.Energy, "One Speed Up spent, not two.");
        }

        [Test]
        public void ASecondTapWhileItRunsDoesNothing()
        {
            OverloadFoodInWave1();
            ResortGame game = NewGame(startingEnergy: 20);
            StartUntilFoodOverloaded(game);

            Assert.AreEqual(SpeedUpResult.Started, game.SpeedUp(BuildingId.Restaurant));
            Assert.AreEqual(SpeedUpResult.AlreadyUsed, game.SpeedUp(BuildingId.Restaurant));
            Assert.AreEqual(20 - Energy.speedUpCost, game.Energy);
        }

        [Test]
        public void EachBuildingGetsItsOwnSpeedUp()
        {
            OverloadFoodInWave1();
            _config.waves[0].drinks = 60; // more than the staffed Beach Bar's ~22 per arrival phase
            ResortGame game = NewGame(startingEnergy: 2 * Energy.speedUpCost);
            StartUntilFoodOverloaded(game);
            TickUntil(game, () => game.GetBuildingState(BuildingId.BeachBar) == NeedState.Bottleneck, "The Beach Bar gets overloaded too.");

            Assert.AreEqual(SpeedUpResult.Started, game.SpeedUp(BuildingId.Restaurant));
            Assert.AreEqual(SpeedUpResult.Started, game.SpeedUp(BuildingId.BeachBar), "Once per building per wave, not once per wave.");
            Assert.AreEqual(0, game.Energy);
        }

        [Test]
        public void TheNextWaveOffersSpeedUpAgain()
        {
            OverloadFoodInWave1();
            _config.waves[1].food = 40;
            ResortGame game = NewGame(startingEnergy: 20);
            StartUntilFoodOverloaded(game);
            Assert.AreEqual(SpeedUpResult.Started, game.SpeedUp(BuildingId.Restaurant));
            FinishWave(game);
            Assert.IsFalse(game.IsSpeedUpActive(BuildingId.Restaurant), "Nothing runs after the wave.");
            game.FinishResolving();
            game.ContinueAfterWave();

            Assert.IsTrue(game.StartWave());
            Assert.IsFalse(game.HasUsedSpeedUp(BuildingId.Restaurant), "A new wave, a new Speed Up.");
            TickUntil(game, () => game.GetBuildingState(BuildingId.Restaurant) == NeedState.Bottleneck, "The Restaurant gets overloaded in wave 2.");
            Assert.AreEqual(SpeedUpResult.Started, game.SpeedUp(BuildingId.Restaurant));
        }

        [Test]
        public void SpeedUpHelpsTheOverloadedBuilding()
        {
            OverloadFoodInWave1();
            ResortGame boosted = NewGame(startingEnergy: 10);
            ResortGame plain = NewGame(startingEnergy: 10);
            StartUntilFoodOverloaded(boosted);
            StartUntilFoodOverloaded(plain);
            Assert.AreEqual(boosted.WaveTime, plain.WaveTime, 1e-9);

            boosted.SpeedUp(BuildingId.Restaurant);
            boosted.Tick(Energy.speedUpDuration);
            plain.Tick(Energy.speedUpDuration);
            Assert.Greater(boosted.GetNeedStatus(NeedId.Food).Served, plain.GetNeedStatus(NeedId.Food).Served, "More Food served while it ran.");

            WaveResult withBoost = FinishWave(boosted);
            WaveResult without = FinishWave(plain);
            Assert.Greater(withBoost.Satisfaction, without.Satisfaction, "Guests waited less.");
            Assert.LessOrEqual(withBoost.Duration, without.Duration);
        }

        [Test]
        public void TheResultDoesNotDependOnTheFrameRate()
        {
            OverloadFoodInWave1();
            ResortGame smooth = NewGame(startingEnergy: 10);
            ResortGame choppy = NewGame(startingEnergy: 10);
            foreach (ResortGame game in new[] { smooth, choppy })
            {
                Assert.IsTrue(game.StartWave());
                game.Tick(30); // one big step: about 7 Food waiting by now
                Assert.AreEqual(SpeedUpResult.Started, game.SpeedUp(BuildingId.Restaurant));
            }

            for (int i = 0; i < 100_000 && smooth.Phase == GamePhase.WaveActive; i++) smooth.Tick(1.0 / 60);
            for (int i = 0; i < 100_000 && choppy.Phase == GamePhase.WaveActive; i++) choppy.Tick(0.7);

            CollectionAssert.AreEqual(
                smooth.CurrentWave.GetDelays(NeedId.Food).Select(d => Math.Round(d, 5)).ToList(),
                choppy.CurrentWave.GetDelays(NeedId.Food).Select(d => Math.Round(d, 5)).ToList(),
                "The Speed Up's end is an event, not a frame.");
            Assert.AreEqual(smooth.LastWaveResult.Satisfaction, choppy.LastWaveResult.Satisfaction, 1e-6);
        }

        // 4. 5 stars without Energy (HR2, WR8)

        /// <summary>
        /// A player who never spends Energy but moves Workers: every half second, a Worker goes from the staffed building
        /// with the least work (queue + seated) to the building without one that has the most, when that has more.
        /// Plays every wave of the config (Sudden rush on) and returns each wave's rating.
        /// </summary>
        private List<WaveRating> PlayAllWavesWithoutEnergy(int buildingLevel, int startingEnergy = 0)
        {
            _config.wave.suddenRushEnabled = true; // wave 2's rush, as in the game
            ResortGame game = NewGame(startingEnergy);
            foreach (BuildingRuntime building in game.Buildings) building.Level = buildingLevel;
            game.SpeedUpStarted += _ => Assert.Fail("This player never spends Energy.");

            var ratings = new List<WaveRating>();
            while (game.HasNextWave)
            {
                Assert.IsTrue(game.StartWave());
                while (game.Phase == GamePhase.WaveActive)
                {
                    MoveWorkerToTheMostWork(game);
                    game.Tick(0.5);
                }

                ratings.Add(game.LastWaveResult.Rating);
                game.FinishResolving();
                game.ContinueAfterWave();
            }

            return ratings;
        }

        private static void MoveWorkerToTheMostWork(ResortGame game)
        {
            BuildingRuntime needy = null, spare = null;
            int needyWork = 0, spareWork = int.MaxValue;
            foreach (BuildingRuntime building in game.Buildings)
            {
                NeedStatus status = game.GetNeedStatus(building.Need);
                int work = status.Waiting + status.Seated;
                if (!building.HasWorker && work > needyWork) (needy, needyWork) = (building, work);
                if (building.HasWorker && work < spareWork) (spare, spareWork) = (building, work);
            }

            if (needy != null && spare != null && spareWork < needyWork) game.MoveWorker(spare.Id, needy.Id);
        }

        [Test]
        public void HR2_AFullyUpgradedResortReachesFiveStarsInEveryWaveWithoutEnergy()
        {
            int topLevel = _config.buildings[0].levels.Count;
            List<WaveRating> ratings = PlayAllWavesWithoutEnergy(topLevel);

            Assert.AreEqual(_config.waves.Count, ratings.Count);
            for (int i = 0; i < ratings.Count; i++)
            {
                Assert.GreaterOrEqual(ratings[i], WaveRating.FiveStars, $"WR8: wave {i + 1} at level {topLevel} without Energy got {ratings[i]}.");
            }
        }

        [Test]
        public void HR2_TheStartingBuildingsReachFiveStarsWithoutEnergyUntilUpgradesAreNeeded()
        {
            // From wave 6 the needs are over a level-1 building's ceiling: upgrades are the answer there (Build doc §4.8),
            // and those come in a later sprint.
            List<WaveRating> ratings = PlayAllWavesWithoutEnergy(buildingLevel: 1);
            for (int i = 0; i < 5; i++)
            {
                Assert.GreaterOrEqual(ratings[i], WaveRating.FiveStars, $"Wave {i + 1} at level 1 without Energy got {ratings[i]}.");
            }
        }

        [Test]
        public void HR2_UnspentEnergyNeverChangesTheRating()
        {
            CollectionAssert.AreEqual(
                PlayAllWavesWithoutEnergy(buildingLevel: 1, startingEnergy: 0),
                PlayAllWavesWithoutEnergy(buildingLevel: 1, startingEnergy: 1000),
                "The rating counts only how long guests waited; having Energy changes nothing.");
        }

        // Config checks

        // Sudden rush card: "Use Energy to serve faster" (Build doc §4.6)

        /// <summary>Wave 1 with a certain Sudden rush, ticked until it starts.</summary>
        private static void StartUntilSuddenRush(ResortGame game)
        {
            Assert.IsTrue(game.StartWave());
            TickUntil(game, () => game.CurrentWave.SuddenRush != null, "The Sudden rush starts.");
        }

        private void EnableSuddenRushInWave1()
        {
            _config.wave.suddenRushEnabled = true;
            _config.wave.suddenRushWave = 1;
            _config.wave.suddenRushChance = 1f;
        }

        [Test]
        public void TheSuddenRushCardSpeedsUpTheRushBuildingBeforeItsQueueIsLong()
        {
            EnableSuddenRushInWave1();
            ResortGame game = NewGame(startingEnergy: 10);
            StartUntilSuddenRush(game);
            BuildingId building = game.CurrentWave.SuddenRush.Building;

            Assert.AreNotEqual(NeedState.Bottleneck, game.GetBuildingState(building), "The rush has only just started.");
            Assert.IsFalse(game.CanSpeedUp(building), "The island's SPEED UP waits for an overloaded building...");
            Assert.IsTrue(game.CanSpeedUpSuddenRush, "...the card offers it as soon as the rush starts.");

            Assert.AreEqual(SpeedUpResult.Started, game.SpeedUpSuddenRush());
            Assert.AreEqual(10 - Energy.speedUpCost, game.Energy);
            Assert.IsTrue(game.IsSpeedUpActive(building));

            Assert.IsFalse(game.CanSpeedUpSuddenRush, "The same one Speed Up per building per wave.");
            Assert.AreEqual(SpeedUpResult.AlreadyUsed, game.SpeedUpSuddenRush());
            Assert.AreEqual(10 - Energy.speedUpCost, game.Energy);
        }

        [Test]
        public void TheSuddenRushCardNeedsTheEnergyAndARush()
        {
            EnableSuddenRushInWave1();
            ResortGame poor = NewGame(startingEnergy: Energy.speedUpCost - 1);
            StartUntilSuddenRush(poor);
            Assert.IsFalse(poor.CanSpeedUpSuddenRush);
            Assert.AreEqual(SpeedUpResult.NotEnoughEnergy, poor.SpeedUpSuddenRush());
            Assert.AreEqual(Energy.speedUpCost - 1, poor.Energy);

            _config.wave.suddenRushEnabled = false;
            ResortGame calm = NewGame(startingEnergy: 10);
            Assert.IsTrue(calm.StartWave());
            calm.Tick(5);
            Assert.IsFalse(calm.CanSpeedUpSuddenRush, "No rush, no card.");
            Assert.AreEqual(SpeedUpResult.NotAllowedNow, calm.SpeedUpSuddenRush());
            Assert.AreEqual(10, calm.Energy);
        }

        [Test]
        public void ThePrototypeConfigIsValid()
        {
            CollectionAssert.IsEmpty(GameConfigValidator.Validate(_config));
        }

        [Test]
        public void TheValidatorCatchesBrokenEnergySettings()
        {
            Energy.speedUpCost = 0;
            Energy.speedUpDuration = 0f;
            Energy.gainPerRating = new[] { 0, 1, 2, 3, -5, 5 };
            _config.vip.enabled = true; // VIP settings are only checked while VIPs are on
            _config.vip.energyGainPerRating = new[] { 1, 2 };

            List<string> errors = GameConfigValidator.Validate(_config);
            Assert.IsTrue(errors.Any(e => e.Contains("speedUpCost")), string.Join("\n", errors));
            Assert.IsTrue(errors.Any(e => e.Contains("speedUpDuration")));
            Assert.IsTrue(errors.Any(e => e.Contains("Energy: gainPerRating value 5")));
            Assert.IsTrue(errors.Any(e => e.Contains("VIP: energyGainPerRating needs 6 values")));
        }
    }
}
