using System.Collections;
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
    /// Managers in the Game scene: a building's sheet offers "HIRE CHEF" between waves for its price; once hired, the
    /// building shows a gold "M" badge, the sheet says the Chef works there, and a toast says so. Short of Coins the
    /// button stays, greyed, with what is missing.
    /// </summary>
    public class ManagerScreenTests
    {
        private const int StartingCoins = 1000;

        private GameController _controller;
        private GreyboxUI _ui;
        private IslandView _island;
        private int _savedStartingCoins;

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
            _savedStartingCoins = Game.Config.coins.startingCoins;
            yield return NewGameWithCoins(StartingCoins);
        }

        [TearDown]
        public void RestoreConfig()
        {
            if (_controller != null) _controller.Game.Config.coins.startingCoins = _savedStartingCoins;
        }

        private IEnumerator NewGameWithCoins(int coins)
        {
            Game.Config.coins.startingCoins = coins;
            _controller.NewGame();
            if (Game.IsVipOffered) Game.DeclineVip();
            yield return null;
            Assert.AreEqual(coins, Game.Coins);
        }

        [UnityTest]
        public IEnumerator TheBuildingSheetHiresItsManager()
        {
            BuildingView restaurant = _island.GetView(BuildingId.Restaurant);
            Assert.IsFalse(restaurant.ShowsManager, "No Manager at the start.");

            _ui.OpenWorkerAllocation(BuildingId.Restaurant);
            yield return null;

            Assert.IsTrue(_ui.Workers.ShowsManagerButton);
            StringAssert.StartsWith("HIRE CHEF", _ui.Workers.ManagerButtonText);
            StringAssert.Contains("800 Coins", _ui.Workers.ManagerButtonText, "The price (UI doc S5).");
            StringAssert.Contains("1.2x faster", _ui.Workers.ManagerButtonText);
            Assert.IsTrue(_ui.Workers.ManagerButton.interactable);

            _ui.Workers.ManagerButton.onClick.Invoke();
            yield return null;
            yield return null;

            Assert.IsTrue(Game.GetBuilding(BuildingId.Restaurant).HasManager);
            Assert.IsTrue(restaurant.ShowsManager, "The gold M badge shows on the island.");
            Assert.IsTrue(_ui.Workers.IsOpen, "The sheet stays open, so the player sees the result.");
            Assert.AreEqual("Chef hired: Restaurant serves 1.2x faster.", _ui.Workers.ManagerButtonText);
            Assert.IsFalse(_ui.Workers.ManagerButton.interactable, "One per building.");
            Assert.AreEqual("Chef hired! Restaurant 1.2x faster", _ui.StateToast.Title);
            Assert.AreEqual(StartingCoins - 800, Game.Coins);
            Assert.AreEqual("200", _ui.Hud.CoinsText, "The top bar shows the Coins spent at once.");
        }

        [UnityTest]
        public IEnumerator ShortOfCoinsTheHireButtonStaysGreyedWithWhatIsMissing()
        {
            yield return NewGameWithCoins(300);

            _ui.OpenWorkerAllocation(BuildingId.Restaurant);
            yield return null;

            Assert.IsTrue(_ui.Workers.ShowsManagerButton, "Shown, so the player knows what they are saving for.");
            StringAssert.StartsWith("HIRE CHEF", _ui.Workers.ManagerButtonText);
            StringAssert.Contains("Missing: 500 Coins", _ui.Workers.ManagerButtonText);
            Assert.IsFalse(_ui.Workers.ManagerButton.interactable, "Greyed until the Coins are there.");
            Assert.IsFalse(Game.GetBuilding(BuildingId.Restaurant).HasManager);
        }

        [UnityTest]
        public IEnumerator DuringAWaveTheSheetDoesNotOfferAManager()
        {
            Assert.IsTrue(Game.StartWave());
            Game.Tick(Game.Config.wave.incomingDuration + 1);
            yield return null;

            _ui.OpenWorkerAllocation(BuildingId.Restaurant);
            yield return null;

            Assert.IsTrue(_ui.Workers.IsOpen, "Workers can still be moved.");
            Assert.IsFalse(_ui.Workers.ShowsManagerButton, "Hiring waits until the wave is over.");
        }
    }
}
