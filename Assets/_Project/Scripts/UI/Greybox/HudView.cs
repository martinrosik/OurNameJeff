using System.Collections.Generic;
using ResortEmpire.Core;
using ResortEmpire.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// S1 Home / Island View (UI doc §A):
    /// <list type="bullet">
    /// <item>resort status in the top bar ("READY FOR GUESTS", "BOAT ARRIVING", "WAVE 1 IN PROGRESS");</item>
    /// <item><b>OUR-33</b>: the next-wave forecast on the side panel before the wave, with which buildings have a Worker;</item>
    /// <item><b>OUR-27</b>: Welcome Guests starts the wave manually.</item>
    /// </list>
    /// The settings gear takes the top bar's right corner (<see cref="SettingsView"/>). Resort Value sits left of it,
    /// Energy left of Resort Value; Coins join the top bar in a later sprint, left of Energy.
    /// </summary>
    internal sealed class HudView
    {
        private const int ForecastRows = 5;
        private const float ForecastIconSize = 18f;

        private readonly GreyboxUI _owner;
        private readonly TextMeshProUGUI _status;
        private readonly TextMeshProUGUI _resortValue;
        private readonly RectTransform _resortValuePill;

        // Right edge of the Resort Value pill: left of the settings gear, or left of the wider SKIP TUTORIAL button that
        // takes the gear's corner in the Tutorial scene.
        private const float ResortValueBesideGear = -40f;
        private const float ResortValueBesideSkip = -120f;
        private const float ResortValuePillWidth = 190f;
        private const float EnergyPillWidth = 110f;
        private const float PillGap = 6f;
        private readonly TextMeshProUGUI _energy;
        private readonly RectTransform _energyPill;

        /// <summary>Right edge of the Energy pill: just left of the Resort Value pill.</summary>
        private static float EnergyX(float resortValueX) => resortValueX - ResortValuePillWidth - PillGap;
        private readonly GameObject _forecastPanel;
        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _subtitle;
        private readonly List<(GameObject row, Image icon, TextMeshProUGUI need, TextMeshProUGUI building)> _rows =
            new List<(GameObject, Image, TextMeshProUGUI, TextMeshProUGUI)>();
        private readonly TextMeshProUGUI _note;
        private readonly Button _startWave;
        private readonly TextMeshProUGUI _hint;

        public HudView(GreyboxUI owner, RectTransform root, RectTransform sideArea, RectTransform islandArea)
        {
            _owner = owner;

            RectTransform topBar = UIFactory.Rect("TopBar", root);
            topBar.anchorMin = new Vector2(0f, 1f);
            topBar.anchorMax = new Vector2(1f, 1f);
            topBar.pivot = new Vector2(0.5f, 1f);
            topBar.offsetMin = new Vector2(6f, -36f);
            topBar.offsetMax = new Vector2(-6f, -4f);

            Image pill = UIFactory.Panel("Status", topBar, UIFactory.Paper);
            pill.rectTransform.At(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(230f, 28f));
            Image accent = UIFactory.Panel("Accent", pill.transform, GreyboxPalette.Primary);
            accent.rectTransform.At(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(8f, 16f));
            _status = UIFactory.Text("Label", pill.transform, string.Empty, 13, UIFactory.Ink, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            _status.rectTransform.Fill(20, 8, 0, 0);

            // Resort Value: right of the top bar, left of the settings gear. More currencies join to its left later.
            Image valuePill = UIFactory.Panel("ResortValue", topBar, UIFactory.Paper);
            _resortValuePill = valuePill.rectTransform;
            _resortValuePill.At(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(ResortValueBesideGear, 0f), new Vector2(ResortValuePillWidth, 28f));
            TextMeshProUGUI valueLabel = UIFactory.Text("Label", valuePill.transform, GameText.ResortValueLabel, 11, UIFactory.Ink.WithAlpha(0.75f), TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            valueLabel.rectTransform.Fill(10, 70, 0, 0);
            _resortValue = UIFactory.Text("Value", valuePill.transform, string.Empty, 14, GreyboxPalette.Primary, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            _resortValue.rectTransform.Fill(90, 10, 0, 0);

            // Energy: left of Resort Value. Earned from finished waves, spent on Speed Up at an overloaded building.
            Image energyPill = UIFactory.Panel("Energy", topBar, UIFactory.Paper);
            _energyPill = energyPill.rectTransform;
            _energyPill.At(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(EnergyX(ResortValueBesideGear), 0f), new Vector2(EnergyPillWidth, 28f));
            TextMeshProUGUI energyLabel = UIFactory.Text("Label", energyPill.transform, GameText.EnergyLabel, 11, UIFactory.Ink.WithAlpha(0.75f), TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            energyLabel.rectTransform.Fill(10, 50, 0, 0);
            _energy = UIFactory.Text("Value", energyPill.transform, string.Empty, 14, GreyboxPalette.Energy, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            _energy.rectTransform.Fill(60, 10, 0, 0);

            Image panel = UIFactory.SidePanel("ForecastPanel", sideArea);
            _forecastPanel = panel.gameObject;

            _title = UIFactory.Text("Title", panel.transform, string.Empty, 17, UIFactory.Ink, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            _title.rectTransform.At(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -8f), new Vector2(276f, 24f));
            _subtitle = UIFactory.Text("Subtitle", panel.transform, string.Empty, 13, UIFactory.Ink);
            _subtitle.rectTransform.At(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -32f), new Vector2(276f, 20f));

            for (int i = 0; i < ForecastRows; i++)
            {
                Image row = UIFactory.Panel($"ForecastRow{i}", panel.transform, UIFactory.RowBackground);
                row.rectTransform.At(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -60f - i * 30f), new Vector2(280f, 26f));
                Image icon = UIFactory.Icon("Icon", row.transform, null, UIFactory.Ink); // before the wave every need uses the same calm color
                icon.rectTransform.At(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(ForecastIconSize, ForecastIconSize));
                TextMeshProUGUI need = UIFactory.Text("Need", row.transform, string.Empty, 13, UIFactory.Ink, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
                need.rectTransform.Fill(32, 120, 0, 0);
                TextMeshProUGUI building = UIFactory.Text("Building", row.transform, string.Empty, 11, UIFactory.Ink, TextAlignmentOptions.MidlineRight);
                building.rectTransform.Fill(110, 8, 0, 0);
                _rows.Add((row.gameObject, icon, need, building));
            }

            _note = UIFactory.Text("Note", panel.transform, string.Empty, 11, UIFactory.Ink.WithAlpha(0.75f), TextAlignmentOptions.TopLeft);
            _note.textWrappingMode = TextWrappingModes.Normal;
            _note.rectTransform.At(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 12f), new Vector2(276f, 44f));

            _startWave = UIFactory.Button("StartWaveButton", islandArea, GameText.WelcomeGuestsLabel, GreyboxPalette.Primary, Color.white, 17, OnStartWave);
            ((RectTransform)_startWave.transform).At(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(240f, 46f));

            _hint = UIFactory.Text("Hint", islandArea, GameText.HomeHint, 11, Color.white, TextAlignmentOptions.Center);
            _hint.rectTransform.At(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(420f, 16f));
        }

        public Button StartWaveButton => _startWave;
        public RectTransform ForecastPanel => (RectTransform)_forecastPanel.transform;
        public bool ForecastVisible => _forecastPanel.activeSelf;
        public string StatusText => _status.text;
        public string ResortValueText => _resortValue.text;
        public RectTransform ResortValuePill => _resortValuePill;
        public string EnergyText => _energy.text;
        public RectTransform EnergyPill => _energyPill;

        public int VisibleForecastRows
        {
            get
            {
                int count = 0;
                foreach ((GameObject row, Image _, TextMeshProUGUI _, TextMeshProUGUI _) in _rows)
                {
                    if (row.activeSelf) count++;
                }

                return count;
            }
        }

        /// <summary>The icon of forecast row <paramref name="index"/> (Rooms, Drinks, Food in wave 1).</summary>
        public Image GetForecastIcon(int index) => _rows[index].icon;

        public void Refresh(ResortGame game)
        {
            _status.text = GameText.Status(game);
            string resortValue = GameText.ResortValue(game.ResortValue);
            if (_resortValue.text != resortValue) _resortValue.text = resortValue;
            float valueX = _owner.SettingsAvailable ? ResortValueBesideGear : ResortValueBesideSkip;
            if (!Mathf.Approximately(_resortValuePill.anchoredPosition.x, valueX)) _resortValuePill.anchoredPosition = new Vector2(valueX, 0f);

            string energy = GameText.Energy(game.Energy);
            if (_energy.text != energy) _energy.text = energy;
            float energyX = EnergyX(valueX);
            if (!Mathf.Approximately(_energyPill.anchoredPosition.x, energyX)) _energyPill.anchoredPosition = new Vector2(energyX, 0f);

            bool awaiting = game.Phase == GamePhase.AwaitingWave;
            _forecastPanel.SetActive(awaiting);
            _startWave.gameObject.SetActive(awaiting && game.HasNextWave);
            _startWave.interactable = _owner.IsWaveStartAllowed; // greyed while the tutorial waits for a Worker move
            _hint.gameObject.SetActive(awaiting && game.HasNextWave);

            if (awaiting)
            {
                ShowForecast(game);
            }
        }

        /// <summary>OUR-33: what the next wave's guests will need, and which buildings have a Worker.</summary>
        private void ShowForecast(ResortGame game)
        {
            WaveForecast forecast = game.GetNextWaveForecast();
            if (forecast == null)
            {
                _title.text = GameText.AllWavesPlayedTitle;
                _subtitle.text = string.Empty;
                HideRowsFrom(0);
                _note.text = string.Empty;
                return;
            }

            _startWave.SetLabel(GameText.WelcomeGuestsForWave(forecast));
            _title.text = GameText.ForecastTitle(forecast);
            _subtitle.text = GameText.ForecastGuests(forecast, game.HasVipsNextWave ? game.VipGroupSize : 0); // "+ 4 VIPs" once accepted

            int index = 0;
            foreach (NeedDemand demand in forecast.Demand)
            {
                if (index >= _rows.Count) break;

                BuildingDefinition definition = game.Config.GetBuildingForNeed(demand.Need);
                BuildingRuntime building = definition != null ? game.GetBuilding(definition.building) : null;
                bool staffed = building != null && building.HasWorker;

                (GameObject row, Image icon, TextMeshProUGUI need, TextMeshProUGUI place) = _rows[index];
                row.SetActive(true);
                icon.sprite = UIFactory.GetNeedIcon(demand.Need);
                icon.enabled = icon.sprite != null;
                need.text = GameText.ForecastDemand(game, demand);
                string staffing = GameText.ForecastStaffing(definition?.displayName, staffed);
                place.text = staffed ? staffing : GameText.Colored(staffing, GreyboxPalette.Warning);
                index++;
            }

            HideRowsFrom(index);
            _note.text = GameText.ForecastNote;
        }

        private void HideRowsFrom(int index)
        {
            for (int i = index; i < _rows.Count; i++)
            {
                _rows[i].row.SetActive(false);
            }
        }

        private void OnStartWave() => _owner.StartWave();
    }
}
