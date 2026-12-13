using ResortEmpire.Core;
using ResortEmpire.Game;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Root of the greybox UI. Builds the canvas at runtime (landscape, 852×393 reference like the Figma frames)
    /// with S1: the resort status, the next-wave forecast (OUR-33) and Welcome Guests (OUR-27).
    /// OUR-45: tapping a building opens the Worker allocation sheet (<see cref="WorkerAllocationView"/>).
    /// OUR-37: the Wave Needs Panel (<see cref="NeedsPanelView"/>) uses the side area to the right during the wave.
    /// OUR-38 / OUR-39: building state changes show a short message over the island (<see cref="StateToastView"/>).
    /// OUR-40: <see cref="WaveCompleteView"/> tells the player the wave is over.
    /// Energy: <see cref="SpeedUpView"/> offers Speed Up over an overloaded building; the top bar shows the Energy.
    /// VIP guests: <see cref="VipOfferView"/> lets the player accept or decline a VIP before the wave.
    /// Area unlock (S9): <see cref="AreaUnlockView"/> offers a new area after Wave Complete or from a construction site tap.
    /// OUR-51 (S5): <see cref="UpgradeSuggestionView"/> suggests upgrading the worst-performing building after Wave Complete.
    /// Settings: a gear in the top-right corner opens <see cref="SettingsView"/> (sound, PLAY TUTORIAL AGAIN).
    /// OUR-20: SHOP in the forecast panel opens <see cref="ShopView"/> (seat upgrades and Managers for Coins, between waves).
    /// Tutorial: in the Tutorial scene, TutorialController hides the gear and the shop, draws its bubbles on a canvas of its own over
    /// this one, limits which buildings open and when Welcome Guests works, and swaps Wave Complete's Continue for
    /// START MY RESORT.
    /// UI reads game state and sends player intents; it never changes rules.
    /// </summary>
    public sealed class GreyboxUI : MonoBehaviour
    {
        internal const float SidePanelWidth = 300f;
        internal const float Margin = 6f;
        internal const float TopBarHeight = 42f;

        [SerializeField] private GameController controller;
        [SerializeField] private Sprite roundedSprite;
        [SerializeField] private Sprite starSprite;

        // Need icons on the forecast and the Wave Needs Panel (Figma S2), white so the panels can tint them.
        [SerializeField] private Sprite roomsIcon;
        [SerializeField] private Sprite drinksIcon;
        [SerializeField] private Sprite foodIcon;
        [SerializeField] private Sprite relaxIcon;
        [SerializeField] private Sprite oceanViewIcon;

        [Tooltip("The gear on the settings button (white, tinted at runtime).")]
        [SerializeField] private Sprite settingsIcon;

        private ResortGame _game;
        private HudView _hud;
        private SettingsView _settings;
        private NeedsPanelView _needs;
        private WorkerAllocationView _workers;
        private StateToastView _stateToast;
        private SuddenRushPromptView _suddenRush;
        private SpeedUpView _speedUp;
        private WaveCompleteView _waveComplete;
        private VipOfferView _vipOffer;
        private AreaUnlockView _areaUnlock;
        private ShopView _shop;
        private UpgradeSuggestionView _upgradeSuggestion;
        private IslandView _island;

        internal HudView Hud => _hud;
        internal SettingsView Settings => _settings;
        internal NeedsPanelView Needs => _needs;
        internal WorkerAllocationView Workers => _workers;
        internal StateToastView StateToast => _stateToast;
        internal SuddenRushPromptView SuddenRush => _suddenRush;
        internal SpeedUpView SpeedUps => _speedUp;
        internal WaveCompleteView WaveComplete => _waveComplete;
        internal VipOfferView VipOffer => _vipOffer;
        internal AreaUnlockView AreaUnlock => _areaUnlock;
        internal ShopView Shop => _shop;
        internal UpgradeSuggestionView UpgradeSuggestion => _upgradeSuggestion;
        internal ResortGame Game => _game;

        /// <summary>The area right of the island, below the top bar (forecast now; needs panel OUR-37 during the wave).</summary>
        internal RectTransform SideArea { get; private set; }

        /// <summary>The area over the island, for prompts and toasts.</summary>
        internal RectTransform IslandArea { get; private set; }

        internal IslandView Island => _island;

        /// <summary>Whether the settings gear shows. The Tutorial scene turns it off: SKIP TUTORIAL sits in that corner there.</summary>
        internal bool SettingsAvailable { get; set; } = true;

        /// <summary>OUR-20: whether SHOP shows between waves. The Tutorial scene turns it off: its practice wave spends nothing.</summary>
        internal bool ShopAvailable { get; set; } = true;

        /// <summary>Tutorial: the label and action that replace Claim Rewards on Wave Complete (null: the normal Claim Rewards).</summary>
        internal string ContinueLabelOverride { get; private set; }

        /// <summary>
        /// Tutorial: whether a tap (on the island or a needs-panel row) may open this building's Worker sheet. Null lets
        /// every building open. The Tutorial scene lets only the building its bubble points at open.
        /// </summary>
        internal System.Func<BuildingId, bool> CanOpenWorkerSheet { get; set; }

        /// <summary>Tutorial: raised when a tap asked for a Worker sheet that <see cref="CanOpenWorkerSheet"/> refused.</summary>
        internal event System.Action<BuildingId> WorkerSheetRefused;

        /// <summary>Tutorial: whether Welcome Guests may start the wave now. Null: whenever the game allows it.</summary>
        internal System.Func<bool> CanStartWave { get; set; }

        internal bool IsWaveStartAllowed => CanStartWave == null || CanStartWave();

        private System.Action _continueOverride;

        private void Start()
        {
            if (controller == null || controller.Game == null)
            {
                Debug.LogError("GreyboxUI needs a GameController with a running game.", this);
                enabled = false;
                return;
            }

            UIFactory.Init(roundedSprite, starSprite, roomsIcon, drinksIcon, foodIcon, relaxIcon, oceanViewIcon);
            Build();
            _game = controller.Game;
            _island = FindAnyObjectByType<IslandView>();
            controller.GameCreated += OnGameCreated;
        }

        private void OnDestroy()
        {
            if (controller != null) controller.GameCreated -= OnGameCreated;
            _settings?.Close(); // lets the wave run again if the scene goes away with the menu open
        }

        private void Update()
        {
            // OUR-45: a tap (released press) on a building, not on the UI, opens its Worker allocation sheet.
            if (_game == null || _island == null || _workers.IsOpen || _settings.IsOpen || _shop.IsOpen || _vipOffer.IsVisible || _areaUnlock.IsVisible || _upgradeSuggestion.IsVisible) return;
            Pointer pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasReleasedThisFrame) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            Camera camera = Camera.main;
            if (camera == null) return;
            Vector2 screen = pointer.position.ReadValue();
            Vector3 world = camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -camera.transform.position.z));
            BuildingView building = _island.GetBuildingAt(world);
            if (building == null) return;

            // Area unlock (S9): a construction site offers its unlock; a building on the island opens its Worker sheet.
            if (_game.IsOnIsland(building.Building)) OpenWorkerAllocation(building.Building);
            else OpenAreaUnlock(building.Building);
        }

        /// <summary>Area unlock (S9): a tap on a construction site offers its unlock again (between waves only).</summary>
        internal void OpenAreaUnlock(BuildingId building) => _areaUnlock.OpenFromConstructionSite(_game, building);

        private void LateUpdate()
        {
            if (_game == null) return;
            _hud.Refresh(_game);
            _settings.Refresh(_game);
            // The needs panel shows what the island shows: seats taken by guests inside, served once they walked out,
            // and satisfaction from the guests that walked out.
            // The Sudden rush card first: while it is up, the needs rows shrink to stay above it.
            _suddenRush.Refresh(_game);
            _needs.ReservedBottom = _suddenRush.IsVisible ? SuddenRushPromptView.TopFromBottom : 0f;
            _needs.Refresh(_game, _island != null ? _island.Guests : null);
            _speedUp.Refresh(_game, _island);
            _stateToast.Refresh(_game, _island != null ? _island.Guests : null);
            _workers.Refresh(_game);
            _shop.Refresh(_game);
            _waveComplete.Refresh(_game);
            _vipOffer.Refresh(_game);
            _areaUnlock.Refresh(_game);
            _upgradeSuggestion.Refresh(_game);
        }

        /// <summary>OUR-45: opens the Worker allocation sheet for a building (a tap on the island or a needs-panel row).</summary>
        internal void OpenWorkerAllocation(BuildingId building)
        {
            if (CanOpenWorkerSheet != null && !CanOpenWorkerSheet(building))
            {
                WorkerSheetRefused?.Invoke(building);
                return;
            }

            _workers.Open(_game, building);
        }

        /// <summary>Energy: SPEED UP pressed over an overloaded building.</summary>
        internal void SpeedUp(BuildingId building) => _game.SpeedUp(building);

        /// <summary>OUR-27: Welcome Guests pressed.</summary>
        internal void StartWave()
        {
            if (IsWaveStartAllowed) _game.StartWave();
        }

        /// <summary>OUR-29: Claim Rewards pressed on Wave Complete (the tutorial's own button, when it set one).</summary>
        internal void ClaimRewards()
        {
            if (_continueOverride != null) _continueOverride();
            else _game.ClaimRewards();
        }

        /// <summary>Tutorial: Wave Complete's button shows <paramref name="label"/> and runs <paramref name="onContinue"/> instead.</summary>
        internal void OverrideContinue(string label, System.Action onContinue)
        {
            ContinueLabelOverride = label;
            _continueOverride = onContinue;
        }

        /// <summary>
        /// PLAY TUTORIAL AGAIN pressed in the settings, at any time. This game waits frozen (<see cref="ParkedGame"/>) while
        /// the Tutorial scene plays, and the Game scene picks it up again afterwards.
        /// </summary>
        internal void OpenTutorial()
        {
            ParkedGame.Park(_game);
            GameScenes.LoadTutorial();
        }

        /// <summary>Play Again pressed after the last wave: a new game from wave 1 (OnGameCreated takes it over).</summary>
        internal void PlayAgain() => controller.NewGame();

        private void OnGameCreated(ResortGame game)
        {
            _game = game;
            _workers.Close();
            _shop.Close();
        }

        private void Build()
        {
            var canvasObject = new GameObject("GreyboxCanvas", typeof(RectTransform));
            canvasObject.layer = 5;
            canvasObject.transform.SetParent(transform, false);

            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(852f, 393f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;

            canvasObject.AddComponent<GraphicRaycaster>();

            RectTransform safe = UIFactory.Rect("SafeArea", canvasObject.transform).Fill();
            safe.gameObject.AddComponent<SafeAreaFitter>();

            SideArea = UIFactory.Rect("SideArea", safe);
            SideArea.anchorMin = new Vector2(1f, 0f);
            SideArea.anchorMax = new Vector2(1f, 1f);
            SideArea.pivot = new Vector2(1f, 0.5f);
            SideArea.offsetMin = new Vector2(-SidePanelWidth - Margin, Margin);
            SideArea.offsetMax = new Vector2(-Margin, -TopBarHeight);

            IslandArea = UIFactory.Rect("IslandArea", safe);
            IslandArea.Fill(Margin, SidePanelWidth + Margin * 2, TopBarHeight, Margin);

            _hud = new HudView(this, safe, SideArea, IslandArea);
            _needs = new NeedsPanelView(this, SideArea);
            _suddenRush = new SuddenRushPromptView(this, SideArea); // over the needs panel
            _speedUp = new SpeedUpView(this, IslandArea); // Energy: Speed Up over an overloaded building
            _stateToast = new StateToastView(_hud); // OUR-38 / OUR-39: in the top bar, over the status pill
            _settings = new SettingsView(this, safe, settingsIcon); // its menu moves to the front when it opens
            _workers = new WorkerAllocationView(this, safe); // last, so it draws over the HUD
            _shop = new ShopView(this, safe, _hud); // OUR-20: its card opens under the top bar, so the Coins stay readable
            _waveComplete = new WaveCompleteView(this, canvasObject.transform); // on the canvas, so the dim also covers the notch area
            _vipOffer = new VipOfferView(this, canvasObject.transform); // VIP guests: accept or decline before the wave
            _areaUnlock = new AreaUnlockView(this, canvasObject.transform); // S9: after the VIP offer, so it draws over the VIP offer it comes before
            _upgradeSuggestion = new UpgradeSuggestionView(this, canvasObject.transform); // S5: last, it comes right after Wave Complete (UI doc)
        }
    }
}
