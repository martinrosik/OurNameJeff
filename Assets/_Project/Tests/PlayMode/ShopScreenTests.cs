using System.Collections;
using NUnit.Framework;
using ResortEmpire.Core;
using ResortEmpire.Game;
using ResortEmpire.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ResortEmpire.Tests
{
    /// <summary>
    /// OUR-20 Shop in the Game scene: SHOP in the forecast panel between waves opens a card with one row per building on
    /// the island (seat upgrade and Manager, each with its price). Buying updates the Coins pill, the seats on the island
    /// and shows a toast; short of Coins the buttons stay greyed with what is missing; the wave closes the card.
    /// </summary>
    public class ShopScreenTests
    {
        private GameController _controller;
        private GreyboxUI _ui;
        private IslandView _island;
        private int _savedStartingCoins;

        private ResortGame Game => _controller.Game;
        private ShopView Shop => _ui.Shop;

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

        private IEnumerator OpenShop()
        {
            Assert.IsTrue(Shop.OpenButton.gameObject.activeInHierarchy, "SHOP shows in the forecast panel.");
            Shop.OpenButton.onClick.Invoke();
            yield return null;
            Assert.IsTrue(Shop.IsOpen);
        }

        private static string Label(Button button) => button.GetComponentInChildren<TMPro.TMP_Text>().text;

        [UnityTest]
        public IEnumerator TheShopListsTheIslandsBuildingsWithTheirPrices()
        {
            yield return NewGameWithCoins(2000);
            yield return OpenShop();

            CollectionAssert.AreEqual(new[] { BuildingId.Reception, BuildingId.Restaurant, BuildingId.BeachBar }, Shop.ShownBuildings,
                "The buildings on the island; the Pool comes once it's unlocked.");
            Assert.AreEqual("You have 2,000 Coins", Shop.BalanceText);
            Assert.AreEqual("3 seats", Shop.GetSeatsText(BuildingId.Restaurant));
            Assert.AreEqual("UPGRADE TO 5 SEATS\n<size=75%>500 Coins</size>", Label(Shop.GetUpgradeButton(BuildingId.Restaurant)));
            StringAssert.StartsWith("HIRE CHEF\n<size=75%>800 Coins", Label(Shop.GetManagerButton(BuildingId.Restaurant)));
            Assert.IsTrue(Shop.GetUpgradeButton(BuildingId.Restaurant).interactable);
            Assert.IsTrue(Shop.GetManagerButton(BuildingId.Restaurant).interactable);
        }

        [UnityTest]
        public IEnumerator BuyingAnUpgradeSpendsTheCoinsAndAddsSeatsOnTheIsland()
        {
            yield return NewGameWithCoins(2000);
            yield return OpenShop();
            BuildingView restaurant = _island.GetView(BuildingId.Restaurant);
            Assert.AreEqual(3, restaurant.ShownSeats);

            Shop.GetUpgradeButton(BuildingId.Restaurant).onClick.Invoke();
            yield return null;
            yield return null;

            Assert.AreEqual(1500, Game.Coins);
            Assert.AreEqual("1,500", _ui.Hud.CoinsText, "The top bar shows it at once.");
            Assert.AreEqual("You have 1,500 Coins", Shop.BalanceText);
            Assert.AreEqual(5, restaurant.ShownSeats, "Five seat squares on the island.");
            Assert.AreEqual("5 seats", Shop.GetSeatsText(BuildingId.Restaurant));
            Assert.AreEqual("Restaurant upgraded: 5 seats", _ui.StateToast.Title);
            Assert.IsTrue(Shop.IsOpen, "The card stays open for the next purchase.");
            StringAssert.StartsWith("UPGRADE TO 7 SEATS\n<size=75%>1,200 Coins", Label(Shop.GetUpgradeButton(BuildingId.Restaurant)));

            Shop.GetUpgradeButton(BuildingId.Restaurant).onClick.Invoke();
            yield return null;
            yield return null;

            Assert.AreEqual(300, Game.Coins);
            Assert.AreEqual(7, restaurant.ShownSeats);
            StringAssert.StartsWith("MAX LEVEL", Label(Shop.GetUpgradeButton(BuildingId.Restaurant)));
            Assert.IsFalse(Shop.GetUpgradeButton(BuildingId.Restaurant).interactable);
        }

        [UnityTest]
        public IEnumerator ShortOfCoinsTheButtonsStayGreyedWithWhatIsMissing()
        {
            yield return NewGameWithCoins(300);
            yield return OpenShop();

            Button upgrade = Shop.GetUpgradeButton(BuildingId.Restaurant);
            Button manager = Shop.GetManagerButton(BuildingId.Restaurant);
            Assert.AreEqual("UPGRADE TO 5 SEATS\n<size=75%>Missing: 200 Coins</size>", Label(upgrade));
            StringAssert.Contains("Missing: 500 Coins", Label(manager));
            Assert.IsFalse(upgrade.interactable, "Greyed, not hidden: the player sees what they are saving for.");
            Assert.IsFalse(manager.interactable);
        }

        [UnityTest]
        public IEnumerator HiringFromTheShopPutsTheManagerOnTheBuilding()
        {
            yield return NewGameWithCoins(1000);
            yield return OpenShop();

            Shop.GetManagerButton(BuildingId.BeachBar).onClick.Invoke();
            yield return null;
            yield return null;

            Assert.IsTrue(Game.GetBuilding(BuildingId.BeachBar).HasManager);
            Assert.AreEqual(200, Game.Coins);
            Assert.IsTrue(_island.GetView(BuildingId.BeachBar).ShowsManager, "The gold M badge shows on the island.");
            StringAssert.StartsWith("BARTENDER HIRED", Label(Shop.GetManagerButton(BuildingId.BeachBar)));
            Assert.IsFalse(Shop.GetManagerButton(BuildingId.BeachBar).interactable, "One per building.");
            Assert.AreEqual("3 seats + Bartender", Shop.GetSeatsText(BuildingId.BeachBar));
        }

        [UnityTest]
        public IEnumerator TheShopIsOnlyThereBetweenWaves()
        {
            yield return NewGameWithCoins(2000);
            yield return OpenShop();

            Assert.IsTrue(Game.StartWave());
            yield return null;

            Assert.IsFalse(Shop.IsOpen, "The wave closes the card (WR6).");
            Assert.IsFalse(Shop.OpenButton.gameObject.activeInHierarchy, "No SHOP during the wave.");

            Game.Tick(Game.Config.wave.incomingDuration + 1);
            yield return null;
            Assert.IsFalse(Shop.OpenButton.gameObject.activeInHierarchy);
            Assert.AreEqual(2000, Game.Coins);
        }

        [UnityTest]
        public IEnumerator CloseClosesTheCard()
        {
            yield return NewGameWithCoins(0);
            yield return OpenShop();

            Shop.Close();
            yield return null;
            Assert.IsFalse(Shop.IsOpen);
            Assert.IsTrue(Shop.OpenButton.gameObject.activeInHierarchy, "SHOP is still there.");
        }
    }
}
