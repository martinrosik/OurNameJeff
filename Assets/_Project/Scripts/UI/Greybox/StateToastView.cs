using System.Collections.Generic;
using ResortEmpire.Core;
using ResortEmpire.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// OUR-38 / OUR-39: a short message in the top bar when a building changes state during the wave:
    /// <list type="bullet">
    /// <item>BOTTLENECK: red "! Beach Bar queue growing" with a guest quote ("Drinks takes a bit too long.");</item>
    /// <item>RECOVERING: green "Beach Bar is catching up", in the same frame as the Worker move that caused it.</item>
    /// </list>
    /// Area unlock (S9): green "Pool is open! +1 Worker" once a building is unlocked.
    /// Managers: gold "Chef hired! Restaurant 1.2x faster" once a Manager is hired.
    /// Building upgrades: green "Restaurant: 5 seats now!" once a building goes up a level, bought in the Shop or
    /// from the upgrade suggestion.
    /// It sits in the top bar over the status pill, fades after a few seconds. Never a countdown or a satisfaction number
    /// (Build doc §4.4).
    /// </summary>
    internal sealed class StateToastView
    {
        private const float ShowSeconds = 3f;
        private const float FadeSeconds = 0.5f;
        private const float Width = 290f;
        private const float TextPadding = 5f;

        // In the top bar's left part, over the status pill and up to the Coins pill (HudView.StatusAreaWidth), so it never
        // covers a building's name, a Speed Up button or a currency pill.
        private readonly HudView _hud;

        private readonly CanvasGroup _group;
        private readonly Image _panel;
        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _quote;
        private readonly Dictionary<NeedId, NeedState> _lastStates = new Dictionary<NeedId, NeedState>();
        private readonly HashSet<BuildingId> _knownBuildings = new HashSet<BuildingId>();
        private readonly HashSet<BuildingId> _knownManagers = new HashSet<BuildingId>();
        private readonly Dictionary<BuildingId, int> _knownLevels = new Dictionary<BuildingId, int>();
        private ResortGame _game;
        private WaveSimulation _vipAnnounced;
        private float _age = float.MaxValue;

        public StateToastView(HudView hud)
        {
            _hud = hud;
            _panel = UIFactory.Panel("StateToast", hud.TopBar, GreyboxPalette.Warning); // last in the top bar: over the status pill
            _panel.rectTransform.At(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(Width, 36f));
            _panel.raycastTarget = false;
            _group = _panel.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;

            _title = UIFactory.Text("Title", _panel.transform, string.Empty, 12, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            TopRow(_title.rectTransform, 3f, 16f);
            _title.enableAutoSizing = true; // shrinks only when a narrow screen shrinks the toast
            _title.fontSizeMin = 8f;
            _title.fontSizeMax = 12f;
            _quote = UIFactory.Text("Quote", _panel.transform, string.Empty, 10, Color.white, TextAlignmentOptions.Center, FontStyles.Italic);
            TopRow(_quote.rectTransform, 19f, 14f);
            _quote.enableAutoSizing = true;
            _quote.fontSizeMin = 7f;
            _quote.fontSizeMax = 10f;

            _panel.gameObject.SetActive(false);
        }

        public bool IsVisible => _panel.gameObject.activeSelf;
        public RectTransform Panel => _panel.rectTransform;
        public string Title => _title.text;
        public string Quote => _quote.text;

        /// <param name="guests">The walking guests: a warning only once the island shows the queue. Null uses the Core's states.</param>
        public void Refresh(ResortGame game, GuestCrowdView guests = null)
        {
            if (game != _game)
            {
                _game = game;
                _lastStates.Clear();
                _knownBuildings.Clear();
                _knownManagers.Clear();
                _knownLevels.Clear();
                foreach (BuildingRuntime building in game.Buildings)
                {
                    _knownBuildings.Add(building.Id);
                    if (building.HasManager) _knownManagers.Add(building.Id);
                    _knownLevels[building.Id] = building.Level;
                }
                Hide();
            }

            foreach (BuildingRuntime building in game.Buildings)
            {
                // Area unlock (S9): a building that wasn't on the island a frame ago was just unlocked.
                if (_knownBuildings.Add(building.Id))
                {
                    Show(GameText.Unlocked(game, building.Id), string.Empty, GreyboxPalette.WorkerOn);
                }

                // Managers: a Manager that wasn't there a frame ago was just hired.
                if (building.HasManager && _knownManagers.Add(building.Id) && game.Config.managers != null)
                {
                    Show(GameText.ManagerHired(building, game.Config.managers), string.Empty, GreyboxPalette.StarEarnedOutline);
                }

                // Building upgrades: a level above the one seen a frame ago was just bought (a new building starts where it is).
                if (_knownLevels.TryGetValue(building.Id, out int knownLevel) && building.Level > knownLevel)
                {
                    Show(GameText.Upgraded(game, building), string.Empty, GreyboxPalette.WorkerOn);
                }

                _knownLevels[building.Id] = building.Level;

                NeedState state = game.GetNeedState(building.Need);
                if (guests != null) state = guests.GetShownState(building.Need, state);
                _lastStates.TryGetValue(building.Need, out NeedState last);
                _lastStates[building.Need] = state;
                if (state == last || game.Phase != GamePhase.WaveActive) continue;

                if (state == NeedState.Bottleneck)
                {
                    Show(GameText.QueueGrowing(game, building.Id), GameText.GuestComplaint(game, building.Need), GreyboxPalette.Warning);
                }
                else if (state == NeedState.Recovering && last == NeedState.Bottleneck)
                {
                    Show(GameText.CatchingUp(game, building.Id), string.Empty, GreyboxPalette.WorkerOn);
                }
            }

            // VIP guests: once per wave, as the VIP group starts stepping off the boat.
            WaveSimulation wave = game.CurrentWave;
            if (game.Phase == GamePhase.WaveActive && wave != null && wave.HasVips && wave != _vipAnnounced && wave.Time >= wave.VipArrivalTime)
            {
                _vipAnnounced = wave;
                Show(GameText.VipArrivingTitle, GameText.VipArrivingDetail, GreyboxPalette.StarEarnedOutline);
            }

            if (!IsVisible) return;
            Resize(_quote.gameObject.activeSelf ? 36f : 22f);
            _age += Time.deltaTime;
            _group.alpha = Mathf.Clamp01((ShowSeconds + FadeSeconds - _age) / FadeSeconds);
            if (_age >= ShowSeconds + FadeSeconds) Hide();
        }

        private void Show(string title, string quote, Color color)
        {
            _title.text = title;
            _quote.text = quote;
            _quote.gameObject.SetActive(!string.IsNullOrEmpty(quote));
            _panel.color = color;
            Resize(string.IsNullOrEmpty(quote) ? 22f : 36f);
            _group.alpha = 1f;
            _age = 0f;
            _panel.gameObject.SetActive(true);
        }

        /// <summary>290 wide, or narrower when a narrow screen leaves less room left of the Coins pill.</summary>
        private void Resize(float height)
        {
            var size = new Vector2(Mathf.Min(Width, _hud.StatusAreaWidth), height);
            if (_panel.rectTransform.sizeDelta != size) _panel.rectTransform.sizeDelta = size;
        }

        /// <summary>A text row across the toast's width, <paramref name="top"/> below its top edge.</summary>
        private static void TopRow(RectTransform text, float top, float height)
        {
            text.anchorMin = new Vector2(0f, 1f);
            text.anchorMax = new Vector2(1f, 1f);
            text.pivot = new Vector2(0.5f, 1f);
            text.offsetMin = new Vector2(TextPadding, -top - height);
            text.offsetMax = new Vector2(-TextPadding, -top);
        }

        private void Hide()
        {
            _panel.gameObject.SetActive(false);
            _age = float.MaxValue;
        }
    }
}
