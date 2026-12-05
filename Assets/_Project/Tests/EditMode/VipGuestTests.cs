using NUnit.Framework;
using ResortEmpire.Core;
using ResortEmpire.Editor;
using UnityEngine;

namespace ResortEmpire.Tests
{
    /// <summary>
    /// VIP guests (OUR-10, OUR-15): now and then a VIP group asks to visit before an ordinary wave. Accepted, it plays as
    /// a bonus wave of its own and the ordinary waves stay exactly as they were. Each VIP wants every need on the island,
    /// is judged with shorter patience and pays the higher VIP reward. Declining has no penalty.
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

        private static void PlayWave(ResortGame game)
        {
            Assert.IsTrue(game.StartWave());
            game.Tick(5000);
            Assert.AreEqual(GamePhase.WaveResolving, game.Phase);
            game.FinishResolving();
            game.ContinueAfterWave();
        }

        /// <summary>AWAITING_WAVE before wave 2, where the first VIP offer waits for an answer.</summary>
        private ResortGame BeforeWave2(System.Random random = null)
        {
            var game = new ResortGame(_config, random);
            Assert.IsFalse(game.IsVipOffered, "No VIP before wave 1.");
            PlayWave(game);
            Assert.AreEqual(1, game.CompletedWaves);
            return game;
        }

        [Test]
        public void PrototypeConfigIsValid() => CollectionAssert.IsEmpty(GameConfigValidator.Validate(_config));

        [Test]
        public void AVipGroupAsksToVisitBeforeWave2()
        {
            ResortGame game = BeforeWave2();
            Assert.IsTrue(game.IsVipOffered);
            Assert.IsNull(game.VipAccepted);
            Assert.IsFalse(game.IsVipVisitNext);
        }

        [Test]
        public void TheGroupWantsEveryNeedOnTheIsland()
        {
            ResortGame game = BeforeWave2();
            WaveForecast visit = game.GetVipForecast();
            Assert.IsTrue(visit.IsVip);
            Assert.AreEqual(_config.vip.groupSize, visit.Guests);
            Assert.AreEqual(_config.buildings.Count, visit.Demand.Count);
            foreach (NeedDemand demand in visit.Demand) Assert.AreEqual(_config.vip.groupSize, demand.Units);
        }

        [Test]
        public void AnAcceptedVisitIsABonusWaveAndTheOrdinaryWaveStaysNext()
        {
            ResortGame game = BeforeWave2();
            WaveForecast wave2 = game.GetForecast(1);
            Assert.IsTrue(game.AcceptVip());
            Assert.IsFalse(game.DeclineVip(), "Only one answer.");
            Assert.IsTrue(game.GetNextWaveForecast().IsVip, "The forecast shows the VIP visit next.");

            Assert.IsTrue(game.StartWave());
            Assert.IsTrue(game.CurrentWave.IsVip);
            Assert.IsFalse(game.CurrentWave.HasRushPlanned, "No Sudden rush in a VIP visit.");
            Assert.AreEqual(_config.vip.waveTimer, game.CurrentWave.WaveTimer, 1e-6);

            game.Tick(5000);
            game.FinishResolving();
            Assert.IsTrue(game.LastWaveResult.IsVip);
            Assert.AreEqual(1, game.CompletedWaves, "A VIP visit isn't one of the ordinary waves.");

            game.ContinueAfterWave();
            Assert.IsFalse(game.IsVipOffered, "No second offer right after the visit.");
            WaveForecast next = game.GetNextWaveForecast();
            Assert.IsFalse(next.IsVip);
            Assert.AreEqual(1, next.WaveIndex);
            foreach (NeedDemand demand in wave2.Demand) Assert.AreEqual(demand.Units, next.GetDemand(demand.Need), "Wave 2 is unchanged.");
        }

        [Test]
        public void EveryGuestOfTheVisitIsAVipWhoVisitsEveryBuilding()
        {
            ResortGame game = BeforeWave2();
            game.AcceptVip();
            game.StartWave();
            GuestPlan plan = GuestPlan.Build(game.CurrentWave);
            Assert.AreEqual(_config.vip.groupSize, plan.Guests.Count);
            foreach (PlannedGuest guest in plan.Guests)
            {
                Assert.IsTrue(guest.IsVip);
                Assert.AreEqual(_config.buildings.Count, guest.Count);
            }
        }

        [Test]
        public void DecliningPlaysTheOrdinaryWaveWithNoPenalty()
        {
            ResortGame game = BeforeWave2();
            Assert.IsTrue(game.DeclineVip());
            int before = game.ResortValue;
            game.StartWave();
            Assert.IsFalse(game.CurrentWave.IsVip);
            Assert.AreEqual(1, game.CurrentWave.WaveIndex);
            game.Tick(5000);
            game.FinishResolving();
            Assert.AreEqual(before + _config.resortValue.GetGain(game.LastWaveResult.Rating), game.ResortValue, "No penalty.");
        }

        [Test]
        public void StartingWithoutAnAnswerCountsAsDeclined()
        {
            ResortGame game = BeforeWave2();
            game.StartWave();
            Assert.IsFalse(game.CurrentWave.IsVip);
            Assert.IsFalse(game.AcceptVip(), "No accepting once the wave runs.");
        }

        [Test]
        public void AVipVisitIsJudgedMoreStrictly()
        {
            SatisfactionSettings settings = _config.satisfaction;
            SatisfactionSettings vip = _config.vip.GetPatience(settings);
            const double delay = 8.0; // full marks for an ordinary guest, already late for a VIP
            Assert.AreEqual(100.0, WaveSatisfaction.GetUnitContribution(delay, settings), 1e-6);
            Assert.Less(WaveSatisfaction.GetUnitContribution(delay, vip), 100.0);

            ResortGame game = BeforeWave2();
            game.AcceptVip();
            game.StartWave();
            Assert.AreEqual(_config.vip.patienceGrace, game.GetSatisfactionSettings(game.CurrentWave).patienceGrace);
        }

        [Test]
        public void AVipVisitPaysTheHigherVipReward()
        {
            ResortGame game = BeforeWave2();
            game.AcceptVip();
            int before = game.ResortValue;
            game.StartWave();
            game.Tick(5000);
            game.FinishResolving();

            WaveResult result = game.LastWaveResult;
            Assert.AreEqual(_config.vip.GetGain(result.Rating), result.ResortValueGain);
            Assert.AreEqual(before + result.ResortValueGain, game.ResortValue);
            for (var rating = WaveRating.ThreeStars; rating <= WaveRating.Perfect; rating++)
            {
                Assert.Greater(_config.vip.GetGain(rating), _config.resortValue.GetGain(rating), $"VIP reward at {rating}");
            }
        }

        [Test]
        public void AVipComesOnlyNowAndThen()
        {
            Assert.IsTrue(ResortGame.HasVip(_config, 4, new FixedRandom(0.1)));
            Assert.IsFalse(ResortGame.HasVip(_config, 4, new FixedRandom(0.9)));
            Assert.IsFalse(ResortGame.HasVip(_config, 4, null));

            // The last offer came before wave 2 (index 1): not before waves 3 and 4, maybe before wave 5.
            var always = new FixedRandom(0.0);
            Assert.IsFalse(ResortGame.HasVip(_config, 2, always, lastOfferWave: 1));
            Assert.IsFalse(ResortGame.HasVip(_config, 3, always, lastOfferWave: 1));
            Assert.IsTrue(ResortGame.HasVip(_config, 4, always, lastOfferWave: 1));

            // Over a whole game with every visit accepted: never two offers closer than wavesBetween, and all 8 waves play.
            var game = new ResortGame(_config, always);
            int last = -100;
            int visits = 0;
            while (game.HasNextWave)
            {
                if (game.IsVipOffered)
                {
                    Assert.Greater(game.CompletedWaves - last, _config.vip.wavesBetween, $"Before wave {game.CompletedWaves + 1}");
                    last = game.CompletedWaves;
                    game.AcceptVip();
                    visits++;
                }

                PlayWave(game);
            }

            Assert.AreEqual(_config.waves.Count, game.CompletedWaves);
            Assert.Greater(visits, 0);
        }

        [Test]
        public void DisabledOrInThePracticeWaveThereIsNoVip()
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
