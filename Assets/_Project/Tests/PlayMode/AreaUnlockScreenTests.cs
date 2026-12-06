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
    /// Unlock puts it on the island with its Worker; Later leaves a construction site that offers it again when tapped.
    /// </summary>
    public class AreaUnlockScreenTests
    {
        private GameController _controller;
        private GreyboxUI _ui;
        private IslandView _island;
        private bool _savedSuddenRush;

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
            Game.Config.wave.suddenRushEnabled = false;
        }

        [TearDown]
        public void RestoreConfig()
        {
            if (_controller != null) _controller.Game.Config.wave.suddenRushEnabled = _savedSuddenRush;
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
            Assert.AreEqual("Cost: Free", _ui.AreaUnlock.CostText);
            BuildingView pool = _island.GetView(BuildingId.Pool);
            Assert.IsTrue(pool.IsConstructionSite, "Until unlocked the Pool is a construction site.");

            _ui.AreaUnlock.UnlockButton.onClick.Invoke();
            yield return null;
            yield return null;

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
    }
}
