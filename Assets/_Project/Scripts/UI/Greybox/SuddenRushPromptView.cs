using ResortEmpire.Core;
using ResortEmpire.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Sudden rush (Build doc §4.6): the challenge on the Wave Needs Panel (S2) when the building without a Worker gets
    /// a surge of extra guests. "Sudden rush at Beach Bar!" with three choices:
    /// <list type="bullet">
    /// <item><b>Move Worker here</b> (the main one): opens Worker Allocation for that building, so the player picks
    /// which building to leave empty. Once a Worker is there, the prompt goes away.</item>
    /// <item><b>Use 3 Energy</b> (the bonus): that building's Energy Speed Up (<see cref="ResortGame.SpeedUpSuddenRush"/>)
    /// right away; the prompt goes away and the island shows "FASTER 15 s" over it. Only while the player has the Energy
    /// and the building hasn't had its Speed Up: without it the card keeps two choices (HR1, never a gate).</item>
    /// <item><b>Ignore</b>: the prompt goes away; the guests come anyway and are served slowly (§4.9).</item>
    /// </list>
    /// The card shows once per wave: once handled (a Worker got there, Energy, Ignore) it doesn't come back, even if the
    /// player later leaves that building empty again. The wave never pauses.
    /// </summary>
    internal sealed class SuddenRushPromptView
    {
        private const float Width = 280f;
        private const float Height = 78f;
        private const float Bottom = 26f;

        /// <summary>The card's top edge, measured up from the bottom of the side area (the needs rows stay above it).</summary>
        internal const float TopFromBottom = Bottom + Height;

        private readonly GreyboxUI _owner;
        private readonly GameObject _card;
        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _detail;
        private ResortGame _game;
        private SuddenRush _rush;
        private bool _handled;
        private bool _withEnergy;

        public SuddenRushPromptView(GreyboxUI owner, RectTransform sideArea)
        {
            _owner = owner;

            // At the bottom of the side panel, under the need rows and above the panel's hint line.
            Image card = UIFactory.Panel("SuddenRushPrompt", sideArea, GreyboxPalette.Primary);
            card.rectTransform.At(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(10f, Bottom), new Vector2(Width, Height));
            _card = card.gameObject;

            _title = UIFactory.Text("Title", card.transform, string.Empty, 14, Color.white, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            _title.rectTransform.At(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -4f), new Vector2(Width - 20f, 20f));

            _detail = UIFactory.Text("Detail", card.transform, string.Empty, 10, Color.white);
            _detail.textWrappingMode = TextWrappingModes.Normal;
            _detail.rectTransform.At(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -23f), new Vector2(Width - 20f, 24f));

            MoveWorkerButton = UIFactory.Button("MoveWorkerHere", card.transform, GameText.SuddenRushMoveWorker, Color.white, UIFactory.Ink, 12, PressMoveWorker);
            UseEnergyButton = UIFactory.Button("UseEnergy", card.transform, string.Empty, GreyboxPalette.Energy, Color.white, 11, PressUseEnergy);
            IgnoreButton = UIFactory.Button("Ignore", card.transform, GameText.SuddenRushIgnore, GreyboxPalette.Primary.Lighten(0.25f), Color.white, 12, PressIgnore);
            foreach (Button button in new[] { MoveWorkerButton, UseEnergyButton, IgnoreButton })
            {
                // Three choices are narrower than two: the labels shrink to fit instead of being cut off.
                TMP_Text label = button.GetComponentInChildren<TMP_Text>();
                label.enableAutoSizing = true;
                label.fontSizeMax = label.fontSize;
                label.fontSizeMin = 8f;
                label.textWrappingMode = TextWrappingModes.NoWrap;
            }
            LayOutButtons(withEnergy: false);

            _card.SetActive(false);
        }

        public bool IsVisible => _card.activeSelf;
        internal RectTransform Card => (RectTransform)_card.transform;
        public string Title => _title.text;
        public string Detail => _detail.text;
        public Button MoveWorkerButton { get; }
        public Button IgnoreButton { get; }

        /// <summary>"Use 3 Energy": the bonus choice; hidden while the player can't Speed Up this building.</summary>
        public Button UseEnergyButton { get; }

        public bool IsUseEnergyVisible => UseEnergyButton.gameObject.activeSelf;

        public void Refresh(ResortGame game)
        {
            SuddenRush rush = game.CurrentWave?.SuddenRush;
            if (game != _game || rush != _rush)
            {
                _game = game;
                _rush = rush;
                _handled = false;
            }

            // The rush always hits the building without a Worker: once one is there, the challenge is handled for good.
            if (rush != null && game.GetBuilding(rush.Building) is BuildingRuntime building && building.HasWorker) _handled = true;

            bool show = rush != null
                && game.Phase == GamePhase.WaveActive
                && !_handled;
            _card.SetActive(show);
            if (!show) return;

            _title.text = GameText.SuddenRushTitle(game, rush.Building);
            _detail.text = GameText.SuddenRushDetail(game, rush);

            bool withEnergy = game.CanSpeedUpSuddenRush;
            if (withEnergy) UseEnergyButton.SetLabel(GameText.SuddenRushUseEnergy(game.Config.energy));
            if (withEnergy != _withEnergy || UseEnergyButton.gameObject.activeSelf != withEnergy) LayOutButtons(withEnergy);
        }

        /// <summary>Two choices share the card's width; with the Energy one, three narrower buttons.</summary>
        private void LayOutButtons(bool withEnergy)
        {
            _withEnergy = withEnergy;
            UseEnergyButton.gameObject.SetActive(withEnergy);
            var bottomLeft = new Vector2(0f, 0f);
            var bottomRight = new Vector2(1f, 0f);
            float moveWidth = withEnergy ? 112f : 170f;
            float ignoreWidth = withEnergy ? 50f : 80f;
            ((RectTransform)MoveWorkerButton.transform).At(bottomLeft, bottomLeft, new Vector2(10f, 6f), new Vector2(moveWidth, 24f));
            ((RectTransform)UseEnergyButton.transform).At(bottomLeft, bottomLeft, new Vector2(10f + moveWidth + 6f, 6f), new Vector2(Width - 20f - moveWidth - ignoreWidth - 12f, 24f));
            ((RectTransform)IgnoreButton.transform).At(bottomRight, bottomRight, new Vector2(-10f, 6f), new Vector2(ignoreWidth, 24f));
        }

        private void PressMoveWorker()
        {
            if (_rush != null) _owner.OpenWorkerAllocation(_rush.Building);
        }

        private void PressUseEnergy()
        {
            if (_game == null || _game.SpeedUpSuddenRush() != SpeedUpResult.Started) return;
            _handled = true; // the island shows the running Speed Up
            _card.SetActive(false);
        }

        private void PressIgnore()
        {
            _handled = true;
            _card.SetActive(false);
        }
    }
}
