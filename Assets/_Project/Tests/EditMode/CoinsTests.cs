using System.Linq;
using NUnit.Framework;
using ResortEmpire.Core;
using ResortEmpire.Editor;

namespace ResortEmpire.Tests
{
    /// <summary>
    /// Earning Coins (Build doc §4.8 "Príjem z vlny"): a finished wave pays units served × coins_per_unit 16 × the rating's
    /// multiplier (1★ 0.4 · 2★ 0.6 · 3★ 0.8 · 4★ 1.0 · 5★ 1.2 · Perfect 1.3). Every unit counts, the Sudden rush's and the
    /// VIPs' too. Even 1 star pays. Coins never change during a wave (no passive income); Claim Rewards adds them.
    /// </summary>
    public class CoinsTests
    {
        private GameConfig _config;

        private CoinsSettings Settings => _config.coins;

        [SetUp]
        public void CreateConfig()
        {
            _config = PrototypeConfigDefaults.Create();
            _config.wave.incomingDuration = 0f; // skip the boat so Tick(t) is wave time t
        }

        [TearDown]
        public void DestroyConfig() => UnityEngine.Object.DestroyImmediate(_config);

        /// <summary>Plays the next wave untouched until everyone is served (WAVE_RESOLVING).</summary>
        private static WaveResult PlayWave(ResortGame game)
        {
            Assert.IsTrue(game.StartWave());
            for (int i = 0; i < 100_000 && game.Phase == GamePhase.WaveActive; i++) game.Tick(0.1);
            Assert.AreEqual(GamePhase.WaveResolving, game.Phase, "The wave ends once everyone is served.");
            return game.LastWaveResult;
        }

        /// <summary>Plays the next wave, completes it and claims its rewards (back to AWAITING_WAVE).</summary>
        private static WaveResult PlayAndClaim(ResortGame game)
        {
            WaveResult result = PlayWave(game);
            Assert.IsTrue(game.FinishResolving());
            Assert.IsTrue(game.ClaimRewards());
            return result;
        }

        private static int ForecastUnits(WaveForecast forecast) => forecast.Demand.Sum(d => d.Units);

        [Test]
        public void ThePrototypeConfigHasTheBuildDocNumbers()
        {
            Assert.AreEqual(0, Settings.startingCoins);
            Assert.AreEqual(16, Settings.coinsPerUnit, "coins_per_unit");
            CollectionAssert.AreEqual(new[] { 0.4f, 0.6f, 0.8f, 1.0f, 1.2f, 1.3f }, Settings.ratingMultipliers, "coins_rating_mult");
            CollectionAssert.IsEmpty(GameConfigValidator.Validate(_config));
        }

        // 22 units, as in wave 1 (Rooms 8, Drinks 8, Food 6): 22 × 16 = 352 Coins at 4 stars.
        [TestCase(WaveRating.OneStar, 141)] // 140.8
        [TestCase(WaveRating.TwoStars, 211)] // 211.2
        [TestCase(WaveRating.ThreeStars, 282)] // 281.6
        [TestCase(WaveRating.FourStars, 352)]
        [TestCase(WaveRating.FiveStars, 422)] // 422.4
        [TestCase(WaveRating.Perfect, 458)] // 457.6
        public void AWavePaysUnitsTimesCoinsPerUnitTimesTheRatingMultiplier(WaveRating rating, int expected)
        {
            Assert.AreEqual(expected, Settings.GetGain(22, rating));
        }

        [Test]
        public void HalfACoinRoundsUp()
        {
            Settings.coinsPerUnit = 5;
            Settings.ratingMultipliers[0] = 0.5f;

            Assert.AreEqual(3, Settings.GetGain(1, WaveRating.OneStar), "2.5 Coins");
        }

        [Test]
        public void AFloatMultiplierDoesNotTipAWholeHalfTheWrongWay()
        {
            // 0.7f is 0.69999998807907 as a double: 5 × 0.7 must still be 3.5, which rounds up.
            Settings.coinsPerUnit = 1;
            Settings.ratingMultipliers[0] = 0.7f;

            Assert.AreEqual(4, Settings.GetGain(5, WaveRating.OneStar));
        }

        [Test]
        public void NoUnitsPayNothingAndMissingDataPaysNothing()
        {
            Assert.AreEqual(0, Settings.GetGain(0, WaveRating.Perfect));

            Settings.ratingMultipliers = new[] { 0.4f, 0.6f };
            Assert.AreEqual(0, Settings.GetGain(22, WaveRating.Perfect));

            Settings.ratingMultipliers = null;
            Assert.AreEqual(0, Settings.GetGain(22, WaveRating.Perfect));
        }

        [Test]
        public void ANewGameStartsWithTheStartingCoins()
        {
            Assert.AreEqual(0, new ResortGame(_config).Coins);

            Settings.startingCoins = 250;
            Assert.AreEqual(250, new ResortGame(_config).Coins);
        }

        [Test]
        public void AFinishedWavePaysItsCoinsOnceWhenTheRewardsAreClaimed()
        {
            var game = new ResortGame(_config);

            WaveResult result = PlayWave(game);
            Assert.AreEqual(Settings.GetGain(result.UnitsServed, result.Rating), result.CoinsGain);
            Assert.Greater(result.CoinsGain, 0);
            Assert.AreEqual(0, game.Coins, "Not before Wave Complete.");

            Assert.IsTrue(game.FinishResolving());
            Assert.AreEqual(0, game.Coins, "Shown on Wave Complete, added by Claim Rewards.");

            Assert.IsTrue(game.ClaimRewards());
            Assert.AreEqual(result.CoinsGain, game.Coins);

            Assert.IsFalse(game.ClaimRewards());
            Assert.AreEqual(result.CoinsGain, game.Coins, "A second claim doesn't pay it again.");
        }

        [Test]
        public void CoinsNeverChangeDuringAWave()
        {
            Settings.startingCoins = 100;
            var game = new ResortGame(_config);

            Assert.IsTrue(game.StartWave());
            for (int i = 0; i < 100_000 && game.Phase == GamePhase.WaveActive; i++)
            {
                game.Tick(0.1);
                Assert.AreEqual(100, game.Coins, $"No passive income (wave time {game.WaveTime:0.0} s).");
            }

            Assert.AreEqual(GamePhase.WaveResolving, game.Phase);
            Assert.AreEqual(100, game.Coins, "Paid on Claim Rewards, not while the guests walk back.");
        }

        [Test]
        public void EvenAWeakWavePaysSomeCoins()
        {
            _config.waves[0].food = 30; // a big Food demand on the empty Restaurant
            var game = new ResortGame(_config);

            WaveResult result = PlayAndClaim(game);

            Assert.Less(result.Rating, WaveRating.ThreeStars);
            Assert.AreEqual(Settings.GetGain(result.UnitsServed, result.Rating), result.CoinsGain);
            Assert.Greater(game.Coins, 0, "The worst result is 1 star, never zero, always some Coins (UI doc S4).");
        }

        [Test]
        public void ABetterRatingPaysMoreForTheSameWave()
        {
            _config.waves[0].food = 30;
            WaveResult weak = PlayWave(new ResortGame(_config));

            _config.wave.utilizationEmpty = _config.wave.utilizationStaffed; // no slow building: nobody is delayed
            WaveResult strong = PlayWave(new ResortGame(_config));

            Assert.AreEqual(weak.UnitsServed, strong.UnitsServed);
            Assert.Greater(strong.Rating, weak.Rating);
            Assert.Greater(strong.CoinsGain, weak.CoinsGain, "Skill comes in through the rating only.");
        }

        [Test]
        public void TheSuddenRushUnitsArePaidToo()
        {
            var game = new ResortGame(_config); // no random: the rush wave (wave 2) always has its rush
            PlayAndClaim(game);
            if (game.IsVipOffered) game.DeclineVip(); // a plain wave plus the rush

            int planned = ForecastUnits(game.GetNextWaveForecast());
            WaveResult result = PlayWave(game);

            Assert.AreEqual(planned + _config.wave.suddenRushUnits, result.UnitsServed, "The rush adds its units to the wave.");
            Assert.AreEqual(Settings.GetGain(result.UnitsServed, result.Rating), result.CoinsGain);
        }

        [Test]
        public void TheVipGroupsUnitsArePaidToo()
        {
            _config.wave.suddenRushEnabled = false;
            var game = new ResortGame(_config);
            PlayAndClaim(game);
            Assert.IsTrue(game.AcceptVip(), "The first VIP group asks to join wave 2.");

            int planned = ForecastUnits(game.GetNextWaveForecast());
            WaveResult result = PlayWave(game);

            Assert.Greater(result.UnitsServed, planned, "The VIPs' units come on top of the wave's.");
            Assert.AreEqual(Settings.GetGain(result.UnitsServed, result.Rating), result.CoinsGain);
        }

        [Test]
        public void TheBalanceIsTheSumOfEveryWavesPay()
        {
            var game = new ResortGame(_config);
            int paid = 0;
            while (game.HasNextWave)
            {
                if (game.IsVipOffered) game.DeclineVip();
                if (game.IsUnlockOffered) game.SkipUnlock();
                paid += PlayAndClaim(game).CoinsGain;
                Assert.AreEqual(paid, game.Coins, $"After wave {game.CompletedWaves}.");
            }

            Assert.AreEqual(_config.waves.Count, game.CompletedWaves);
        }

        [Test]
        public void TheValidatorRejectsBrokenCoinsSettings()
        {
            Settings.coinsPerUnit = 0;
            StringAssert.Contains("coinsPerUnit", string.Join("\n", GameConfigValidator.Validate(_config)));
            Settings.coinsPerUnit = 16;

            Settings.startingCoins = -1;
            StringAssert.Contains("startingCoins", string.Join("\n", GameConfigValidator.Validate(_config)));
            Settings.startingCoins = 0;

            Settings.ratingMultipliers = new[] { 0f, 0.6f, 0.8f, 1.0f, 1.2f, 1.3f };
            StringAssert.Contains("every wave pays some Coins", string.Join("\n", GameConfigValidator.Validate(_config)));

            Settings.ratingMultipliers = new[] { 0.4f, 0.6f, 0.8f, 1.0f, 0.9f, 1.3f };
            StringAssert.Contains("must not drop", string.Join("\n", GameConfigValidator.Validate(_config)));

            Settings.ratingMultipliers = new[] { 0.4f, 0.6f };
            StringAssert.Contains("needs 6 values", string.Join("\n", GameConfigValidator.Validate(_config)));

            _config.coins = null;
            CollectionAssert.Contains(GameConfigValidator.Validate(_config), "Coins settings are missing.");
        }
    }
}
