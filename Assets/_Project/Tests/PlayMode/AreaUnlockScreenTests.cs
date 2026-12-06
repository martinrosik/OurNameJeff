using System.Collections;
using System.Linq;
using NUnit.Framework;
using ResortEmpire.Core;
using ResortEmpire.Game;
using ResortEmpire.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ResortEmpire.Tests
{
    /// <summary>
    /// Area unlock (UI doc S9) in the Game scene: after wave 3 a card offers the Pool (adds Relax, includes 1 Worker).
    /// Unlock puts it on the island with its Worker for its cost in Coins; Later leaves a construction site that offers it
    /// again when tapped. Short of Coins the card shows what is missing and UNLOCK is greyed.
    /// </summary>
    public class AreaUnlockScreenTests
    {
        private const int StartingCoins = 10_000; // these tests are about the card, not about saving up

        private GameController _controller;
        private GreyboxUI _ui;
        private IslandView _island;
        private bool _savedSuddenRush;
        private int _savedStartingCoins;
        private int _savedPoolCost;

        private ResortGame Game => _controller.Game;

        [UnitySetUp]
        public IEnumerator LoadGameScene()
        {
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return null; // Start() builds the UI
            yield return null; // first LateUpdate refreshes views

            _controller = Object.FindAnyObjectByType<GameController>();
            _ui = Object.FindAnyObjectByType<GreyboxUI>();
            _island = Object.FindAnyObjectByType<IslandView>();
            _controller.SimulationSpeed = 0f; // tests drive time themselves

            // The config is the real asset, so TearDown restores it.
            _savedSuddenRush = Game.Config.wave.suddenRushEnabled;
            _savedStartingCoins = Game.Config.coins.startingCoins;
            _savedPoolCost = Game.Config.GetBuilding(BuildingId.Pool).unlockCost;
            Game.Config.wave.suddenRushEnabled = false;
            Game.Config.coins.startingCoins = StartingCoins;
            _controller.NewGame();
            yield return null;
        }

        [TearDown]
        public void RestoreConfig()
        {
            if (_controller == null) return;
            GameConfig config = _controller.Game.Config;
            config.wave.suddenRushEnabled = _savedSuddenRush;
            config.coins.startingCoins = _savedStartingCoins;
            config.GetBuilding(BuildingId.Pool).unlockCost = _savedPoolCost;
        }

        /// <summary>Plays waves through the UI until wave <paramref name="waves"/> is complete and Continue is pressed.</summary>
        private IEnumerator PlayWaves(int waves)
        {
            for (int wave = 0; wave < waves; wave++)
            {
                if (Game.IsVipOffered) Game.DeclineVip();
                Assert.IsTrue(Game.StartWave());
                Game.Tick(Game.Config.wave.incomingDuration + Game.Config.wave.waveTimer + 600);
                yield return null;
                _island.Guests.FastForward(300f);
                yield return null;
                yield return null;
                Assert.AreEqual(GamePhase.WaveComplete, Game.Phase, $"Wave {wave + 1} is complete.");
                _ui.WaveComplete.ContinueButton.onClick.Invoke();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator BeforeWave3IsCompleteThePoolIsNowhereOnTheIsland()
        {
            yield return PlayWaves(2);

            Assert.IsFalse(_ui.AreaUnlock.IsVisible);
            Assert.IsFalse(_island.GetView(BuildingId.Pool).gameObject.activeSelf);
            Assert.IsFalse(_island.GetView(BuildingId.Bungalows).gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator AfterWave3TheCardOffersThePoolAndUnlockPutsItOnTheIsland()
        {
            yield return PlayWaves(3);

            Assert.IsTrue(_ui.AreaUnlock.IsVisible, "S9 shows after Wave Complete.");
            Assert.AreEqual(BuildingId.Pool, _ui.AreaUnlock.ShownBuilding);
            Assert.AreEqual("New Area Available: Pool", _ui.AreaUnlock.TitleText);
            Assert.AreEqual("Adds: Relax demand", _ui.AreaUnlock.AddsText);
            Assert.AreEqual("Includes: 1 Worker", _ui.AreaUnlock.IncludesText, "The card says the Worker comes with it (UI doc S9).");
            Assert.AreEqual("Cost: 1,200 Coins", _ui.AreaUnlock.CostText, "Build doc §4.8: Pool 1,200.");
            Assert.IsTrue(_ui.AreaUnlock.UnlockButton.interactable);
            BuildingView pool = _island.GetView(BuildingId.Pool);
            Assert.IsTrue(pool.IsConstructionSite, "Until unlocked the Pool is a construction site.");
            int coins = Game.Coins;

            _ui.AreaUnlock.UnlockButton.onClick.Invoke();
            yield return null;
            yield return null;

            Assert.AreEqual(coins - 1200, Game.Coins, "Paid once, in Coins.");
            Assert.AreEqual(GameText.Coins(coins - 1200), _ui.Hud.CoinsText);

            Assert.IsFalse(_ui.AreaUnlock.IsVisible);
            Assert.IsTrue(Game.IsOnIsland(BuildingId.Pool));
            Assert.IsTrue(pool.gameObject.activeSelf);
            Assert.IsFalse(pool.IsConstructionSite);
            Assert.IsTrue(pool.ShowsWorker, "The Pool's own Worker stands on it.");
            Assert.AreEqual(3, pool.ShownSeats);
            Assert.AreEqual("Pool is open! +1 Worker", _ui.StateToast.Title);
            Assert.AreEqual(_controller.Game.Config.waves[3].relax, Game.GetNextWaveForecast().GetDemand(NeedId.Relax));
        }

        [UnityTest]
        public IEnumerator TheNewWorkerBlinksForAFewSecondsAfterTheUnlock()
        {
            BuildingView reception = _island.GetView(BuildingId.Reception);
            Assert.IsFalse(reception.IsShowingNewWorker, "The starting Workers are not new.");

            yield return PlayWaves(3);
            BuildingView pool = _island.GetView(BuildingId.Pool);
            Assert.IsFalse(pool.IsShowingNewWorker, "Not before the unlock.");

            _ui.AreaUnlock.UnlockButton.onClick.Invoke();
            yield return null;
            yield return null;

            Assert.IsTrue(pool.IsShowingNewWorker, "The Pool's W blinks right after the unlock.");
            Assert.IsTrue(pool.ShowsWorker);
            Assert.AreEqual("New Worker!", pool.StatusText);
            Assert.IsFalse(reception.IsShowingNewWorker, "Only the new Worker blinks.");

            yield return new WaitForSeconds(BuildingView.NewWorkerSeconds + 0.5f);

            Assert.IsFalse(pool.IsShowingNewWorker, "It stops after a few seconds.");
            Assert.AreEqual(string.Empty, pool.StatusText, "Back to the usual staffed look.");
            Assert.IsTrue(pool.ShowsWorker);
        }

        [UnityTest]
        public IEnumerator TheBlinkStopsWhenTheNewWorkerMovesAway()
        {
            yield return PlayWaves(3);
            _ui.AreaUnlock.UnlockButton.onClick.Invoke();
            yield return null;
            BuildingView pool = _island.GetView(BuildingId.Pool);
            BuildingId empty = Game.Buildings.First(b => !b.HasWorker).Id;

            Assert.AreEqual(WorkerMoveResult.Moved, Game.MoveWorker(BuildingId.Pool, empty));
            yield return null;
            yield return null;

            Assert.IsFalse(pool.IsShowingNewWorker);
            Assert.IsFalse(pool.ShowsWorker);
            Assert.AreEqual("No Worker", pool.StatusText);
        }

        [UnityTest]
        public IEnumerator LaterLeavesAConstructionSiteThatOffersThePoolAgain()
        {
            yield return PlayWaves(3);

            _ui.AreaUnlock.LaterButton.onClick.Invoke();
            yield return null;
            yield return null;

            BuildingView pool = _island.GetView(BuildingId.Pool);
            Assert.IsFalse(_ui.AreaUnlock.IsVisible);
            Assert.IsFalse(Game.IsOnIsland(BuildingId.Pool));
            Assert.IsTrue(pool.gameObject.activeSelf, "The construction site shows on the island.");
            Assert.IsTrue(pool.IsConstructionSite);
            Assert.IsFalse(pool.ShowsWorker);
            Assert.AreEqual("Tap to unlock", pool.StatusText);

            // The second trigger: a tap on the construction site.
            _ui.OpenAreaUnlock(BuildingId.Pool);
            yield return null;
            Assert.IsTrue(_ui.AreaUnlock.IsVisible);
            Assert.AreEqual(BuildingId.Pool, _ui.AreaUnlock.ShownBuilding);

            _ui.AreaUnlock.UnlockButton.onClick.Invoke();
            yield return null;
            yield return null;
            Assert.IsTrue(Game.IsOnIsland(BuildingId.Pool));
            Assert.IsFalse(pool.IsConstructionSite);
        }

        [UnityTest]
        public IEnumerator ShortOfCoinsTheCardShowsWhatIsMissingAndTheSiteKeepsOfferingIt()
        {
            yield return PlayWaves(3);
            Game.Config.GetBuilding(BuildingId.Pool).unlockCost = Game.Coins + 400; // 400 Coins short
            yield return null;

            Assert.IsTrue(_ui.AreaUnlock.IsVisible, "Offered all the same: the player sees what they are saving for.");
            Assert.AreEqual($"Cost: {GameText.Coins(Game.Coins + 400)} Coins · Missing: 400 Coins", _ui.AreaUnlock.CostText);
            Assert.IsFalse(_ui.AreaUnlock.UnlockButton.interactable, "UNLOCK is greyed.");
            Assert.IsTrue(_ui.AreaUnlock.LaterButton.interactable, "LATER always works.");

            _ui.AreaUnlock.LaterButton.onClick.Invoke();
            yield return null;
            yield return null;

            BuildingView pool = _island.GetView(BuildingId.Pool);
            Assert.IsFalse(_ui.AreaUnlock.IsVisible);
            Assert.IsTrue(pool.IsConstructionSite);
            Assert.AreEqual("Tap to unlock", pool.StatusText, "The site still offers it.");

            _ui.OpenAreaUnlock(BuildingId.Pool);
            yield return null;
            Assert.IsTrue(_ui.AreaUnlock.IsVisible, "A tap on the site opens the card again, with what is missing.");
            StringAssert.EndsWith("Missing: 400 Coins", _ui.AreaUnlock.CostText);
            Assert.IsFalse(Game.IsOnIsland(BuildingId.Pool));
        }
    }
}
