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
    /// Energy in the Game scene: the count in the top bar, SPEED UP over an overloaded building (gone for the rest of the
    /// wave once used), "Use Energy" on the Sudden rush card, and the Energy a wave earned on Wave Complete. Time is driven with Tick() so tests run fast.
    /// </summary>
    public class EnergyScreenTests
    {
        private GameController _controller;
        private GreyboxUI _ui;
        private IslandView _island;

        private float _savedServiceTime;
        private bool _savedSuddenRush;
        private int _savedSuddenRushWave;
        private int _savedStartingEnergy;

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
            Assert.IsNotNull(_controller);
            Assert.IsNotNull(_ui);
            Assert.IsNotNull(_island);
            _controller.SimulationSpeed = 0f; // tests drive time themselves

            // The config is the real asset: TearDown puts every value back.
            GameConfig config = Game.Config;
            _savedServiceTime = config.wave.serviceTime;
            _savedSuddenRush = config.wave.suddenRushEnabled;
            _savedSuddenRushWave = config.wave.suddenRushWave;
            _savedStartingEnergy = config.energy.startingEnergy;
            config.wave.suddenRushEnabled = false;
        }

        [TearDown]
        public void RestoreConfig()
        {
            if (_controller == null) return;
            GameConfig config = _controller.Game.Config;
            config.wave.serviceTime = _savedServiceTime;
            config.wave.suddenRushEnabled = _savedSuddenRush;
            config.wave.suddenRushWave = _savedSuddenRushWave;
            config.energy.startingEnergy = _savedStartingEnergy;
        }

        /// <summary>A new game that starts with <paramref name="energy"/> Energy.</summary>
        private IEnumerator NewGameWithEnergy(int energy)
        {
            Game.Config.energy.startingEnergy = energy;
            _controller.NewGame();
            yield return null;
            Assert.AreEqual(energy, Game.Energy);
        }

        /// <summary>
        /// Wave 1 with a Sudden rush on the Restaurant (no Worker) and nobody served, played to 55 s: its queue grows past
        /// the threshold (BOTTLENECK). Reception and Beach Bar have short queues.
        /// </summary>
        private IEnumerator StartWaveWithOverloadedRestaurant()
        {
            Game.Config.wave.serviceTime = 1_000_000f; // nobody is served: the queues only grow
            Game.Config.wave.suddenRushEnabled = true;
            Game.Config.wave.suddenRushWave = 1;
            Assert.IsTrue(Game.StartWave());
            Game.Tick(Game.Config.wave.incomingDuration);
            // Play in step with the walking guests until the island shows the Restaurant's queue (its warning comes with it).
            BuildingView restaurant = _island.GetView(BuildingId.Restaurant);
            while (Game.WaveTime < 55 || (restaurant.ShownState != NeedState.Bottleneck && Game.WaveTime < 120))
            {
                Game.Tick(0.05);
                _island.Guests.FastForward(0.05f);
                _island.Refresh();
            }

            yield return null;
            yield return null;
            Assert.AreEqual(NeedState.Bottleneck, Game.GetBuildingState(BuildingId.Restaurant));
            Assert.AreEqual(NeedState.Ok, Game.GetBuildingState(BuildingId.Reception));
        }

        [UnityTest]
        public IEnumerator TheTopBarShowsEnergyLeftOfResortValue()
        {
            yield return null;

            Assert.IsTrue(_ui.Hud.EnergyPill.gameObject.activeInHierarchy);
            Assert.AreEqual(Game.Energy.ToString(), _ui.Hud.EnergyText);

            var energy = new Vector3[4];
            var value = new Vector3[4];
            _ui.Hud.EnergyPill.GetWorldCorners(energy);
            _ui.Hud.ResortValuePill.GetWorldCorners(value);
            Assert.Greater(energy[2].y, Screen.height * 0.9f, "In the top bar.");
            Assert.LessOrEqual(energy[2].x, value[0].x, "Left of Resort Value, not on top of it.");
        }

        [UnityTest]
        public IEnumerator SpeedUpShowsOverTheOverloadedBuildingAndRunsOnTap()
        {
            yield return NewGameWithEnergy(10);
            yield return StartWaveWithOverloadedRestaurant();

            SpeedUpView speedUps = _ui.SpeedUps;
            Assert.IsTrue(speedUps.IsButtonVisible(BuildingId.Restaurant), "SPEED UP over the overloaded Restaurant.");
            Assert.IsFalse(speedUps.IsButtonVisible(BuildingId.Reception), "Not over a building that copes.");
            StringAssert.StartsWith("SPEED UP", speedUps.ButtonText(BuildingId.Restaurant));
            StringAssert.Contains($"{Game.Config.energy.speedUpCost} Energy", speedUps.ButtonText(BuildingId.Restaurant), "It says what it costs.");

            // Over the building: the button's centre is above the building's art on screen.
            Vector3 buttonScreen = RectTransformUtility.WorldToScreenPoint(null, speedUps.GetButton(BuildingId.Restaurant).transform.position);
            Bounds bounds = _island.GetView(BuildingId.Restaurant).GetBounds();
            Vector3 left = Camera.main.WorldToScreenPoint(bounds.min);
            Vector3 right = Camera.main.WorldToScreenPoint(bounds.max);
            Assert.That(buttonScreen.x, Is.InRange(left.x, right.x), "Centred over the building.");
            Assert.Greater(buttonScreen.y, right.y, "Just above its art.");

            speedUps.GetButton(BuildingId.Restaurant).onClick.Invoke();
            yield return null;

            Assert.AreEqual(10 - Game.Config.energy.speedUpCost, Game.Energy);
            Assert.AreEqual(Game.Energy.ToString(), _ui.Hud.EnergyText, "The top bar shows what is left.");
            Assert.IsTrue(Game.IsSpeedUpActive(BuildingId.Restaurant));
            Assert.IsFalse(speedUps.IsButtonVisible(BuildingId.Restaurant));
            Assert.IsTrue(speedUps.IsRunningTagVisible(BuildingId.Restaurant));
            Assert.AreEqual("FASTER 15 s", speedUps.RunningTagText(BuildingId.Restaurant));

            Game.Tick(Game.Config.energy.speedUpDuration + 0.5);
            yield return null;

            Assert.AreEqual(NeedState.Bottleneck, Game.GetBuildingState(BuildingId.Restaurant), "Still overloaded...");
            Assert.IsFalse(speedUps.IsRunningTagVisible(BuildingId.Restaurant), "...the Speed Up is over...");
            Assert.IsFalse(speedUps.IsButtonVisible(BuildingId.Restaurant), "...and the button stays hidden until the wave ends.");
        }

        [UnityTest]
        public IEnumerator NoSpeedUpButtonWithoutEnoughEnergy()
        {
            yield return NewGameWithEnergy(Game.Config.energy.speedUpCost - 1);
            yield return StartWaveWithOverloadedRestaurant();

            Assert.IsFalse(_ui.SpeedUps.IsButtonVisible(BuildingId.Restaurant), "Energy is a boost, never a gate: no button to refuse.");
        }

        /// <summary>Wave 1 with a Sudden rush on the Restaurant (no Worker), played until the rush starts.</summary>
        private IEnumerator StartWaveUntilSuddenRush()
        {
            Game.Config.wave.suddenRushEnabled = true;
            Game.Config.wave.suddenRushWave = 1;
            Assert.IsTrue(Game.StartWave());
            Game.Tick(Game.Config.wave.incomingDuration);
            for (int i = 0; i < 200 && Game.CurrentWave.SuddenRush == null; i++) Game.Tick(0.5);
            Assert.IsNotNull(Game.CurrentWave.SuddenRush);
            Assert.AreEqual(BuildingId.Restaurant, Game.CurrentWave.SuddenRush.Building);
            yield return null;
            Assert.IsTrue(_ui.SuddenRush.IsVisible);
        }

        [UnityTest]
        public IEnumerator TheSuddenRushCardOffersUseEnergyAndItSpeedsUpTheBuilding()
        {
            yield return NewGameWithEnergy(10);
            yield return StartWaveUntilSuddenRush();

            SuddenRushPromptView prompt = _ui.SuddenRush;
            Assert.IsTrue(prompt.IsUseEnergyVisible, "Three choices: Move Worker here / Use Energy / Ignore.");
            Assert.AreEqual($"Use {Game.Config.energy.speedUpCost} Energy", prompt.UseEnergyButton.GetComponentInChildren<TMPro.TMP_Text>().text);

            var move = new Vector3[4];
            var energy = new Vector3[4];
            var ignore = new Vector3[4];
            ((RectTransform)prompt.MoveWorkerButton.transform).GetWorldCorners(move);
            ((RectTransform)prompt.UseEnergyButton.transform).GetWorldCorners(energy);
            ((RectTransform)prompt.IgnoreButton.transform).GetWorldCorners(ignore);
            Assert.LessOrEqual(move[2].x, energy[0].x, "Side by side, not on top of each other.");
            Assert.LessOrEqual(energy[2].x, ignore[0].x);

            prompt.UseEnergyButton.onClick.Invoke();
            yield return null;

            Assert.AreEqual(10 - Game.Config.energy.speedUpCost, Game.Energy);
            Assert.IsTrue(Game.IsSpeedUpActive(BuildingId.Restaurant));
            Assert.IsFalse(prompt.IsVisible, "Handled: the card goes away...");
            Assert.IsTrue(_ui.SpeedUps.IsRunningTagVisible(BuildingId.Restaurant), "...and the island shows the Speed Up running.");

            for (int i = 0; i < 5; i++) Game.Tick(1);
            yield return null;
            Assert.IsFalse(prompt.IsVisible, "It doesn't come back.");
        }

        [UnityTest]
        public IEnumerator WithoutEnoughEnergyTheSuddenRushCardKeepsTwoChoices()
        {
            yield return NewGameWithEnergy(Game.Config.energy.speedUpCost - 1);
            yield return StartWaveUntilSuddenRush();

            SuddenRushPromptView prompt = _ui.SuddenRush;
            Assert.IsFalse(prompt.IsUseEnergyVisible, "Energy is a boost, never a gate: no choice to refuse.");
            Assert.IsTrue(prompt.MoveWorkerButton.gameObject.activeInHierarchy);
            Assert.IsTrue(prompt.IgnoreButton.gameObject.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator WaveCompleteShowsTheEnergyTheWaveEarned()
        {
            yield return null;
            int start = Game.Energy;
            Assert.IsTrue(Game.StartWave());
            Game.Tick(Game.Config.wave.incomingDuration + Game.Config.wave.waveTimer + 120);
            yield return null;
            Assert.AreEqual(GamePhase.WaveResolving, Game.Phase, "Everyone is served.");

            _island.Guests.FastForward(300f);
            yield return null;
            yield return null;
            Assert.AreEqual(GamePhase.WaveComplete, Game.Phase);

            int gain = Game.LastWaveResult.EnergyGain;
            Assert.AreEqual(Game.Config.energy.GetGain(Game.LastWaveResult.Rating), gain);
            Assert.AreEqual($"+{gain}", _ui.WaveComplete.EnergyGainText);
            Assert.AreEqual(start.ToString(), _ui.Hud.EnergyText, "Shown on the card, added by Claim Rewards.");

            _ui.WaveComplete.ContinueButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual((start + gain).ToString(), _ui.Hud.EnergyText, "Claimed.");
        }
    }
}
