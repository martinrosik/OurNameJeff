using System.Linq;
using NUnit.Framework;
using ResortEmpire.Core;
using ResortEmpire.Editor;
using UnityEngine;

namespace ResortEmpire.Tests
{
    /// <summary>
    /// VIP guests (OUR-10, OUR-15): now and then a VIP group asks to join the next wave. Accepted, the group arrives during
    /// that wave, on top of its ordinary guests (whose demand stays the same). Each VIP wants every need on the island, is
    /// judged with shorter patience and the group pays its own, higher reward on top of the wave's. Declining has no penalty.
    /// </summary>
    public class VipGuestTests
    {
        private GameConfig _config;

        private sealed class FixedRandom : System.Random
        {
            private readonly double _value;
            public FixedRandom(double value) => _value = value;
            public override double NextDouble() => _value;
            protected override double Sample() => _value;
        }

        [SetUp]
        public void CreateConfig()
        {
            _config = PrototypeConfigDefaults.Create();
            _config.wave.incomingDuration = 0f;
        }

        [TearDown]
        public void DestroyConfig() => Object.DestroyImmediate(_config);

        private static void FinishWave(ResortGame game)
        {
            game.Tick(5000);
            Assert.AreEqual(GamePhase.WaveResolving, game.Phase);
            game.FinishResolving();
        }

        private static void PlayWave(ResortGame game)
        {
            Assert.IsTrue(game.StartWave());
            FinishWave(game);
            game.ContinueAfterWave();
        }

        /// <summary>AWAITING_WAVE before wave 2, where the first VIP offer waits for an answer.</summary>
        private ResortGame BeforeWave2(System.Random random = null)
        {
            var game = new ResortGame(_config, random);
            Assert.IsFalse(game.IsVipOffered, "No VIP in wave 1.");
            PlayWave(game);
            Assert.AreEqual(1, game.CompletedWaves);
            return game;
        }

        private ResortGame Wave2WithVips()
        {
            ResortGame game = BeforeWave2();
            Assert.IsTrue(game.AcceptVip());
            Assert.IsTrue(game.StartWave());
            return game;
        }

        [Test]
        public void PrototypeConfigIsValid() => CollectionAssert.IsEmpty(GameConfigValidator.Validate(_config));

        [Test]
        public void AVipGroupAsksToJoinWave2()
        {
            ResortGame game = BeforeWave2();
            Assert.IsTrue(game.IsVipOffered);
            Assert.IsNull(game.VipAccepted);
            Assert.IsFalse(game.HasVipsNextWave);
            CollectionAssert.AreEquivalent(game.GetNextWaveForecast().Demand.Select(d => d.Need), game.GetVipNeeds(), "Each VIP wants every need.");
        }

        [Test]
        public void AcceptedVipsJoinTheWaveOnTopOfItsGuests()
        {
            ResortGame game = BeforeWave2();
            WaveForecast wave2 = game.GetForecast(1);
            Assert.IsTrue(game.AcceptVip());
            Assert.IsFalse(game.DeclineVip(), "Only one answer.");
            Assert.IsTrue(game.HasVipsNextWave);

            Assert.IsTrue(game.StartWave());
            WaveSimulation wave = game.CurrentWave;
            Assert.AreEqual(1, wave.WaveIndex, "It is wave 2, not a wave of its own.");
            Assert.AreEqual(_config.vip.groupSize, wave.VipGuestCount);
            Assert.AreEqual(wave2.Guests, wave.GuestCount, "The ordinary guests stay the same.");
            foreach (NeedDemand demand in wave2.Demand)
            {
                Assert.AreEqual(demand.Units + _config.vip.groupSize, wave.GetTotal(demand.Need), $"{demand.Need}: the VIPs come on top.");
                Assert.AreEqual(_config.vip.groupSize, wave.GetVipUnits(demand.Need).Count);
            }

            FinishWave(game);
            Assert.AreEqual(2, game.CompletedWaves, "The wave counts as wave 2.");
            game.ContinueAfterWave();
            Assert.AreEqual(2, game.GetNextWaveForecast().WaveIndex);
        }

        [Test]
        public void TheVipsArriveAsAGroupDuringTheWave()
        {
            ResortGame game = Wave2WithVips();
            WaveSimulation wave = game.CurrentWave;
            Assert.AreEqual(_config.vip.arrivalTime, wave.VipArrivalTime, 1e-6);
            foreach (NeedId need in wave.Needs)
            {
                foreach (int unit in wave.GetVipUnits(need))
                {
                    double time = wave.GetArrivalTime(need, unit);
                    Assert.GreaterOrEqual(time, _config.vip.arrivalTime - 1e-6);
                    Assert.Less(time, _config.vip.arrivalTime + _config.vip.arrivalSpread + 1e-6);
                }
            }
        }

        [Test]
        public void EachVipIsOneGuestWhoVisitsEveryBuilding()
        {
            ResortGame game = Wave2WithVips();
            WaveSimulation wave = game.CurrentWave;
            GuestPlan plan = GuestPlan.Build(wave);

            PlannedGuest[] vips = plan.Guests.Where(g => g.IsVip).ToArray();
            Assert.AreEqual(_config.vip.groupSize, vips.Length);
            foreach (PlannedGuest vip in vips)
            {
                Assert.AreEqual(wave.Needs.Count(), vip.Count);
                foreach (GuestVisit visit in vip.Visits) Assert.IsTrue(wave.IsVipUnit(visit.Need, visit.Unit));
            }

            foreach (PlannedGuest guest in plan.Guests.Where(g => !g.IsVip))
            {
                foreach (GuestVisit visit in guest.Visits) Assert.IsFalse(wave.IsVipUnit(visit.Need, visit.Unit), "Ordinary guests carry no VIP unit.");
            }

            foreach (NeedId need in wave.Needs) Assert.AreEqual(wave.GetTotal(need), plan.CountVisits(need));
            Assert.AreEqual(wave.GuestCount + _config.vip.groupSize, plan.Guests.Count);
        }

        [Test]
        public void TheVipsStayVipsThroughASuddenRush()
        {
            ResortGame game = Wave2WithVips(); // wave 2 always has a Sudden rush
            Assert.IsTrue(game.CurrentWave.HasRushPlanned);
            int[] before = game.CurrentWave.Needs.Select(n => game.CurrentWave.GetVipUnits(n).Count).ToArray();
            game.Tick(_config.wave.suddenRushTime + 1);
            Assert.IsNotNull(game.CurrentWave.SuddenRush);
            int[] after = game.CurrentWave.Needs.Select(n => game.CurrentWave.GetVipUnits(n).Count).ToArray();
            CollectionAssert.AreEqual(before, after);
        }

        [Test]
        public void DecliningPlaysTheWaveWithoutVipsAndWithNoPenalty()
        {
            ResortGame game = BeforeWave2();
            Assert.IsTrue(game.DeclineVip());
            int before = game.ResortValue;
            game.StartWave();
            Assert.IsFalse(game.CurrentWave.HasVips);
            FinishWave(game);
            Assert.IsTrue(game.ClaimRewards());
            Assert.IsNull(game.LastWaveResult.Vip);
            Assert.AreEqual(before + _config.resortValue.GetGain(game.LastWaveResult.Rating), game.ResortValue, "No penalty.");
        }

        [Test]
        public void StartingWithoutAnAnswerCountsAsDeclined()
        {
            ResortGame game = BeforeWave2();
            game.StartWave();
            Assert.IsFalse(game.CurrentWave.HasVips);
            Assert.IsFalse(game.AcceptVip(), "No accepting once the wave runs.");
        }

        [Test]
        public void VipsAreJudgedMoreStrictly()
        {
            SatisfactionSettings settings = _config.satisfaction;
            SatisfactionSettings vip = _config.vip.GetPatience(settings);
            const double delay = 8.0; // full marks for an ordinary guest, already late for a VIP
            Assert.AreEqual(100.0, WaveSatisfaction.GetUnitContribution(delay, settings), 1e-6);
            Assert.Less(WaveSatisfaction.GetUnitContribution(delay, vip), 100.0);

            // The same late visit pulls Wave Satisfaction down more when a VIP made it.
            var ordinary = new[] { (NeedId.Rooms, 0.0, false), (NeedId.Food, delay, false) };
            var withVip = new[] { (NeedId.Rooms, 0.0, false), (NeedId.Food, delay, true) };
            Assert.Less(WaveSatisfaction.Calculate(withVip, settings, vip), WaveSatisfaction.Calculate(ordinary, settings, vip));
        }

        [Test]
        public void TheGroupPaysItsOwnHigherRewardOnTopOfTheWave()
        {
            ResortGame game = Wave2WithVips();
            int value = game.ResortValue;
            int energy = game.Energy;
            FinishWave(game);
            Assert.IsTrue(game.ClaimRewards());

            WaveResult result = game.LastWaveResult;
            Assert.IsNotNull(result.Vip);
            Assert.AreEqual(_config.vip.groupSize, result.Vip.Guests);
            Assert.AreEqual(_config.resortValue.GetGain(result.Rating), result.ResortValueGain, "The wave pays its own table.");
            Assert.AreEqual(_config.vip.GetGain(result.Vip.Rating), result.Vip.ResortValueGain);
            Assert.AreEqual(_config.vip.GetEnergyGain(result.Vip.Rating), result.Vip.EnergyGain);
            Assert.AreEqual(value + result.ResortValueGain + result.Vip.ResortValueGain, game.ResortValue);
            Assert.AreEqual(energy + result.EnergyGain + result.Vip.EnergyGain, game.Energy);

            for (var rating = WaveRating.ThreeStars; rating <= WaveRating.Perfect; rating++)
            {
                Assert.Greater(_config.vip.GetGain(rating), _config.resortValue.GetGain(rating), $"VIP reward at {rating}");
            }
        }

        [Test]
        public void AVipGroupComesOnlyNowAndThen()
        {
            Assert.IsTrue(ResortGame.HasVip(_config, 4, new FixedRandom(0.1)));
            Assert.IsFalse(ResortGame.HasVip(_config, 4, new FixedRandom(0.9)));
            Assert.IsFalse(ResortGame.HasVip(_config, 4, null));

            // The last offer was for wave 2 (index 1): not for waves 3 and 4, maybe for wave 5.
            var always = new FixedRandom(0.0);
            Assert.IsFalse(ResortGame.HasVip(_config, 2, always, lastOfferWave: 1));
            Assert.IsFalse(ResortGame.HasVip(_config, 3, always, lastOfferWave: 1));
            Assert.IsTrue(ResortGame.HasVip(_config, 4, always, lastOfferWave: 1));

            // A whole game with every group accepted: never two offers closer than wavesBetween, and all 8 waves play.
            var game = new ResortGame(_config, always);
            int last = -100;
            int groups = 0;
            while (game.HasNextWave)
            {
                if (game.IsVipOffered)
                {
                    Assert.Greater(game.CompletedWaves - last, _config.vip.wavesBetween, $"Wave {game.CompletedWaves + 1}");
                    last = game.CompletedWaves;
                    game.AcceptVip();
                    groups++;
                }

                PlayWave(game);
            }

            Assert.AreEqual(_config.waves.Count, game.CompletedWaves);
            Assert.Greater(groups, 0);
        }

        [Test]
        public void DisabledOrInThePracticeWaveThereAreNoVips()
        {
            _config.vip.enabled = false;
            Assert.IsFalse(ResortGame.HasVip(_config, 1, null));
            _config.vip.enabled = true;

            var tutorial = ScriptableObject.CreateInstance<TutorialConfig>();
            GameConfig practice = tutorial.CreatePracticeConfig(_config);
            Assert.IsFalse(practice.vip.enabled);
            Assert.IsTrue(_config.vip.enabled, "The base config stays unchanged.");
            Object.DestroyImmediate(practice);
            Object.DestroyImmediate(tutorial);
        }
    }
}
