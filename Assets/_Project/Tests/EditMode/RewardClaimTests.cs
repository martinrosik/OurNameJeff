using NUnit.Framework;
using ResortEmpire.Core;
using ResortEmpire.Editor;

namespace ResortEmpire.Tests
{
    /// <summary>
    /// Claiming rewards (UI doc S4 "Hlavné CTA: Claim Rewards", Build doc §4.3 "WAVE_COMPLETE —player: Claim→"): Wave
    /// Complete shows what the wave earned (Coins, Energy, Resort Value, the VIPs' on top), and only the player's claim
    /// adds it, exactly once. Then the game goes on as before: the VIP and unlock offers, AWAITING_WAVE.
    /// </summary>
    public class RewardClaimTests
    {
        private GameConfig _config;

        [SetUp]
        public void CreateConfig()
        {
            _config = PrototypeConfigDefaults.Create();
            _config.wave.incomingDuration = 0f; // skip the boat
        }

        [TearDown]
        public void DestroyConfig() => UnityEngine.Object.DestroyImmediate(_config);

        /// <summary>Plays the next wave untouched and completes it: WAVE_COMPLETE with the result shown.</summary>
        private static WaveResult CompleteWave(ResortGame game)
        {
            Assert.IsTrue(game.StartWave());
            for (int i = 0; i < 100_000 && game.Phase != GamePhase.WaveResolving; i++) game.Tick(0.1);
            Assert.AreEqual(GamePhase.WaveResolving, game.Phase, "The wave ends once everyone is served.");
            Assert.IsTrue(game.FinishResolving());
            Assert.AreEqual(GamePhase.WaveComplete, game.Phase);
            return game.LastWaveResult;
        }

        private static (int Coins, int Energy, int ResortValue) Balances(ResortGame game) =>
            (game.Coins, game.Energy, game.ResortValue);

        [Test]
        public void WaveCompleteShowsTheRewardsButAddsNothing()
        {
            var game = new ResortGame(_config);
            var before = Balances(game);

            WaveResult result = CompleteWave(game);

            Assert.Greater(result.CoinsGain, 0, "Wave 1 played untouched earns Coins,");
            Assert.Greater(result.TotalEnergyGain, 0, "Energy");
            Assert.Greater(result.TotalResortValueGain, 0, "and Resort Value.");
            Assert.AreEqual(before, Balances(game), "Shown on the card, not added yet.");
        }

        [Test]
        public void TheClaimAddsAllThreeRewardsAndReturnsToTheIsland()
        {
            var game = new ResortGame(_config);
            var before = Balances(game);
            WaveResult result = CompleteWave(game);

            Assert.IsTrue(game.ClaimRewards());

            Assert.AreEqual(before.Coins + result.CoinsGain, game.Coins);
            Assert.AreEqual(before.Energy + result.TotalEnergyGain, game.Energy);
            Assert.AreEqual(before.ResortValue + result.TotalResortValueGain, game.ResortValue);
            Assert.AreEqual(GamePhase.AwaitingWave, game.Phase, "Back to the island with the next forecast.");
            Assert.AreEqual(1, game.CompletedWaves, "The claim doesn't count the wave again.");
        }

        [Test]
        public void ASecondClaimAddsNothing()
        {
            var game = new ResortGame(_config);
            CompleteWave(game);
            Assert.IsTrue(game.ClaimRewards());
            var claimed = Balances(game);

            Assert.IsFalse(game.ClaimRewards());
            Assert.IsFalse(game.ContinueAfterWave());
            Assert.AreEqual(claimed, Balances(game));
        }

        [Test]
        public void ClaimingIsRefusedOutsideWaveComplete()
        {
            var game = new ResortGame(_config);
            var before = Balances(game);
            Assert.IsFalse(game.ClaimRewards(), "AWAITING_WAVE: nothing to claim yet.");

            Assert.IsTrue(game.StartWave());
            game.Tick(1);
            Assert.AreEqual(GamePhase.WaveActive, game.Phase);
            Assert.IsFalse(game.ClaimRewards(), "Not during the wave.");

            for (int i = 0; i < 100_000 && game.Phase == GamePhase.WaveActive; i++) game.Tick(0.1);
            Assert.AreEqual(GamePhase.WaveResolving, game.Phase);
            Assert.IsFalse(game.ClaimRewards(), "Not while the guests walk back to the boat.");

            Assert.AreEqual(GamePhase.WaveResolving, game.Phase, "A refused claim changes nothing.");
            Assert.AreEqual(before, Balances(game));
        }

        [Test]
        public void TheRewardsWaitOnWaveCompleteForAsLongAsThePlayerLikes()
        {
            var game = new ResortGame(_config);
            var before = Balances(game);
            WaveResult result = CompleteWave(game);

            game.Tick(100_000); // the player leaves the card open: nothing progresses, nothing is lost

            Assert.AreEqual(GamePhase.WaveComplete, game.Phase);
            Assert.AreEqual(before, Balances(game));
            Assert.IsTrue(game.ClaimRewards());
            Assert.AreEqual(before.Coins + result.CoinsGain, game.Coins, "Never punish absence: the whole reward is still there.");
        }

        [Test]
        public void TheVipGroupsRewardsComeWithTheSameClaim()
        {
            _config.vip.enabled = true;
            _config.vip.firstWave = 1; // the VIP group asks to join wave 1
            var game = new ResortGame(_config);
            Assert.IsTrue(game.AcceptVip());
            var before = Balances(game);

            WaveResult result = CompleteWave(game);
            Assert.IsNotNull(result.Vip);
            Assert.AreEqual(before, Balances(game), "The VIPs' reward waits for the claim too.");

            Assert.IsTrue(game.ClaimRewards());
            Assert.AreEqual(before.Coins + result.CoinsGain, game.Coins);
            Assert.AreEqual(before.Energy + result.EnergyGain + result.Vip.EnergyGain, game.Energy);
            Assert.AreEqual(before.ResortValue + result.ResortValueGain + result.Vip.ResortValueGain, game.ResortValue);
        }

        [Test]
        public void TheNextWavesOffersComeAfterTheClaim()
        {
            var game = new ResortGame(_config);
            for (int wave = 1; wave <= 3; wave++)
            {
                if (game.IsVipOffered) game.DeclineVip();
                CompleteWave(game);
                Assert.IsFalse(game.IsVipOffered, $"Wave {wave}: nothing else is offered over Wave Complete.");
                Assert.IsFalse(game.IsUnlockOffered, $"Wave {wave}: nothing else is offered over Wave Complete.");
                Assert.IsTrue(game.ClaimRewards());
            }

            Assert.IsTrue(game.IsUnlockOffered, "The Pool (after wave 3) is offered once wave 3's rewards are claimed.");
            Assert.AreEqual(BuildingId.Pool, game.UnlockOffer.building);
        }

        [Test]
        public void TheLastWavesRewardsAreClaimedBeforeAllWavesPlayed()
        {
            var game = new ResortGame(_config);
            var expected = Balances(game);
            while (game.HasNextWave)
            {
                if (game.IsVipOffered) game.DeclineVip();
                if (game.IsUnlockOffered) game.SkipUnlock();
                WaveResult result = CompleteWave(game);
                expected = (expected.Coins + result.CoinsGain, expected.Energy + result.TotalEnergyGain,
                    expected.ResortValue + result.TotalResortValueGain);
                Assert.IsTrue(game.ClaimRewards(), $"Wave {result.WaveNumber}.");
                Assert.AreEqual(expected, Balances(game), $"After wave {result.WaveNumber}.");
            }

            Assert.AreEqual(_config.waves.Count, game.CompletedWaves);
            Assert.AreEqual(GamePhase.AwaitingWave, game.Phase, "ALL WAVES PLAYED shows after the last claim.");
            Assert.IsFalse(game.ClaimRewards());
            Assert.AreEqual(expected, Balances(game));
        }

        [Test]
        public void ContinueAfterWaveIsTheSameClaim()
        {
            var game = new ResortGame(_config);
            var before = Balances(game);
            WaveResult result = CompleteWave(game);

            Assert.IsTrue(game.ContinueAfterWave(), "Older code that leaves Wave Complete still pays the wave.");

            Assert.AreEqual(before.Coins + result.CoinsGain, game.Coins);
            Assert.AreEqual(before.Energy + result.TotalEnergyGain, game.Energy);
            Assert.AreEqual(before.ResortValue + result.TotalResortValueGain, game.ResortValue);
            Assert.AreEqual(GamePhase.AwaitingWave, game.Phase);
        }
    }
}
