using System;
using System.Collections.Generic;
using ResortEmpire.Core;
using TMPro;
using UnityEngine;

namespace ResortEmpire.Game
{
    /// <summary>
    /// A building on the island (OUR-31) with its two indicators:
    /// <list type="bullet">
    /// <item><b>OUR-50 capacity</b>: one seat square per seat (3 at level 1); a seat fills when a guest has walked
    /// in (<see cref="GuestCrowdView"/>).</item>
    /// <item><b>OUR-48 Worker</b>: a green "W" badge when a Worker stands here, a grey badge and "No Worker" when not.
    /// The empty building must look unstaffed at a glance (Build doc §4.5).</item>
    /// <item><b>OUR-34 queue</b>: one small dot per guest waiting for a seat, 2 rows of 6, then "+N".</item>
    /// <item><b>OUR-38 / OUR-39 state</b>: a red glow around the building (and red queue dots) while it is in
    /// BOTTLENECK, a green glow while it is RECOVERING ("catching up"); nothing when it is calm.</item>
    /// <item><b>New Worker</b>: right after an area unlock the "W" badge blinks and pulses for a few seconds, with
    /// "New Worker!" under the name, so the player notices the extra Worker.</item>
    /// <item><b>Manager</b>: a gold "M" badge on the left once the building's Manager is hired.</item>
    /// </list>
    /// </summary>
    public sealed class BuildingView : MonoBehaviour
    {
        private const float SeatSize = 0.22f;
        private const float SeatSpacing = 0.29f;
        private const int SeatSortingOrder = 7;
        private const float QueueDotSize = 0.13f;
        private const float QueueDotSpacing = 0.17f;
        private const int QueueDotsPerRow = 6;
        private const int QueueRows = 2;
        private const int QueueMaxDots = QueueDotsPerRow * QueueRows;
        private const int StateGlowSortingOrder = 3;
        private static readonly Vector2 StateGlowSize = new Vector2(2.75f, 2.5f);
        private const float StateGlowY = 0.35f;

        [SerializeField] private BuildingId building;

        [Tooltip("Building art (placeholder Kenney renders).")]
        [SerializeField] private SpriteRenderer[] art = Array.Empty<SpriteRenderer>();

        [Tooltip("Building upgrades: the building's picture per level (Bld_<Name>_Lv1..3), shown on the first art renderer. Empty keeps the art as it is.")]
        [SerializeField] private Sprite[] levelSprites = Array.Empty<Sprite>();

        [Tooltip("Width in world units each level picture is drawn at.")]
        [SerializeField, Min(0.1f)] private float levelSpriteWidth = 1.9f;

        [Tooltip("Tallest a level picture may be drawn, in world units, so it never covers the name above it.")]
        [SerializeField, Min(0.1f)] private float levelSpriteMaxHeight = 1.75f;

        [Tooltip("Local y the bottom of each level picture stands on, so a taller level grows upwards, not over the seats.")]
        [SerializeField] private float levelSpriteBottom = -0.4f;

        [Tooltip("The patio plate the seats sit on.")]
        [SerializeField] private SpriteRenderer body;

        [SerializeField] private float seatY = -0.5f;
        [SerializeField] private SpriteRenderer workerBadge;
        [SerializeField] private TMP_Text workerLabel;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private SpriteRenderer statusBacking;
        [SerializeField] private Transform markersRoot;
        [SerializeField] private Sprite seatSprite;

        [Tooltip("OUR-34: local y of the first row of waiting-guest dots, under the plate.")]
        [SerializeField] private float queueY = -1.1f;

        private readonly List<SpriteRenderer> _seats = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _queueDots = new List<SpriteRenderer>();
        private TextMeshPro _queueOverflow;
        private SpriteRenderer _stateGlow;

        public BuildingId Building => building;

        /// <summary>Seat squares currently shown (OUR-50).</summary>
        public int ShownSeats { get; private set; }

        /// <summary>Seat squares shown as taken (OUR-50).</summary>
        public int ShownSeated { get; private set; }

        /// <summary>Guests shown waiting in front of the building (OUR-34).</summary>
        public int ShownWaiting { get; private set; }

        /// <summary>OUR-38 / OUR-39: the state the building shows (glow colour).</summary>
        public NeedState ShownState { get; private set; } = NeedState.Ok;

        /// <summary>Whether the red or green state glow is visible.</summary>
        public bool ShowsStateGlow => _stateGlow != null && _stateGlow.enabled;

        /// <summary>Whether the "W" badge is shown (OUR-48).</summary>
        public bool ShowsWorker { get; private set; }

        public string StatusText => statusLabel != null ? statusLabel.text : string.Empty;

        /// <summary>Tutorial: where the Worker badge is, in world space (null when the building has no badge).</summary>
        public Bounds? WorkerBadgeBounds => workerBadge != null ? workerBadge.bounds : (Bounds?)null;

        /// <summary>Tutorial: the building's art and patio plate in world space, the part a tap hits.</summary>
        public Bounds GetBounds()
        {
            var bounds = new Bounds(transform.position, Vector3.zero);
            if (body != null) bounds.Encapsulate(body.bounds);
            foreach (SpriteRenderer sprite in art)
            {
                if (sprite != null) bounds.Encapsulate(sprite.bounds);
            }

            return bounds;
        }

        /// <summary>
        /// The world y of the top of the building with its name label (the label sits above the art). Energy: SPEED UP
        /// hangs above it, so it never covers the name.
        /// </summary>
        public float GetTopWithLabel()
        {
            float top = GetBounds().max.y;
            if (nameLabel != null && nameLabel.TryGetComponent(out Renderer label) && label.enabled) top = Mathf.Max(top, label.bounds.max.y);
            if (statusBacking != null && statusBacking.enabled) top = Mathf.Max(top, statusBacking.bounds.max.y);
            return top;
        }

        /// <summary>OUR-45: whether a world point is on the building (its art or patio plate), for taps.</summary>
        public bool Contains(Vector2 worldPoint)
        {
            if (!gameObject.activeInHierarchy) return false;
            if (body != null && Hits(body, worldPoint)) return true;
            foreach (SpriteRenderer sprite in art)
            {
                if (sprite != null && Hits(sprite, worldPoint)) return true;
            }

            return false;
        }

        private static bool Hits(SpriteRenderer sprite, Vector2 point)
        {
            if (!sprite.enabled || !sprite.gameObject.activeInHierarchy) return false;
            Bounds bounds = sprite.bounds;
            return point.x >= bounds.min.x && point.x <= bounds.max.x && point.y >= bounds.min.y && point.y <= bounds.max.y;
        }

        /// <param name="seated">Seats to show as taken; null shows the Core's count.</param>
        /// <param name="waiting">Queue squares to show; null shows the Core's queue.</param>
        /// <param name="state">The state to show (glow), as the island shows it; null uses the Core's.</param>
        public void Refresh(ResortGame game, int? seated = null, int? waiting = null, NeedState? state = null)
        {
            // Hidden while its building isn't on the island, and shown again once it is (an unlock, or a new game).
            // Area unlock (S9): once it can be unlocked, it shows as a construction site the player can tap.
            BuildingRuntime runtime = game.GetBuilding(building);
            bool isOnIsland = runtime != null;
            TrackUnlock(game, runtime);
            IsConstructionSite = !isOnIsland && game.IsUnlockReached(building);
            bool visible = isOnIsland || IsConstructionSite;
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
            if (!visible) return;

            ShowBuilt(isOnIsland);
            if (IsConstructionSite)
            {
                ShowConstructionSite(game);
                return;
            }

            body.color = GreyboxPalette.ForBuilding(building);
            nameLabel.text = runtime.Definition.displayName;
            ShowLevel(runtime.Level);

            ShowState(state ?? game.GetBuildingState(building));
            ShowSeats(runtime.Seats, seated ?? game.GetSeatedCount(building));
            // The queue squares show the guests at the building beyond its seats, the same number as the needs panel (OUR-37).
            ShowQueue(waiting ?? game.GetNeedStatus(runtime.Need).Waiting);
            ShowWorker(runtime.HasWorker);
            ShowNewWorker(runtime.HasWorker);
            ShowManager(runtime.HasManager);
        }

        /// <summary>Building upgrades: the level whose picture is shown (0 before the first one).</summary>
        public int ShownLevel { get; private set; }

        /// <summary>The picture currently drawn for the building, or null when it has no level pictures.</summary>
        public Sprite ShownSprite => levelSprites.Length > 0 && art.Length > 0 && art[0] != null ? art[0].sprite : null;

        /// <summary>
        /// Building upgrades: swaps the building's picture for its level's (level 1 at the start, the next one right after
        /// an upgrade). Each picture is scaled to the same width, and down further if it would be taller than
        /// <see cref="levelSpriteMaxHeight"/>.
        /// </summary>
        private void ShowLevel(int level)
        {
            if (level == ShownLevel || levelSprites.Length == 0 || art.Length == 0 || art[0] == null) return;
            ShownLevel = level;
            Sprite sprite = levelSprites[Mathf.Clamp(level, 1, levelSprites.Length) - 1];
            if (sprite == null) return;

            SpriteRenderer renderer = art[0];
            renderer.sprite = sprite;
            Vector2 size = sprite.bounds.size;
            float scale = Mathf.Min(levelSpriteWidth / Mathf.Max(0.01f, size.x), levelSpriteMaxHeight / Mathf.Max(0.01f, size.y));
            renderer.transform.localScale = new Vector3(scale, scale, 1f);
            Vector3 position = renderer.transform.localPosition;
            renderer.transform.localPosition = new Vector3(position.x, levelSpriteBottom + size.y * scale * 0.5f, position.z);
        }

        private GameObject _managerBadge;

        /// <summary>Managers: whether the gold "M" badge is shown (a Manager works here).</summary>
        public bool ShowsManager => _managerBadge != null && _managerBadge.activeSelf;

        /// <summary>
        /// Managers: a gold "M" badge on the other side of the building from the Worker badge, made from a copy of it the
        /// first time a Manager is hired here.
        /// </summary>
        private void ShowManager(bool hasManager)
        {
            if (hasManager && _managerBadge == null && workerBadge != null)
            {
                _managerBadge = Instantiate(workerBadge.gameObject, workerBadge.transform.parent);
                _managerBadge.name = "ManagerBadge";
                Vector3 position = workerBadge.transform.localPosition;
                _managerBadge.transform.localPosition = new Vector3(-position.x, position.y, position.z);
                _managerBadge.transform.localScale = _badgeScale ?? workerBadge.transform.localScale;
                _managerBadge.GetComponent<SpriteRenderer>().color = GreyboxPalette.StarEarnedOutline;
                TMP_Text label = _managerBadge.GetComponentInChildren<TMP_Text>();
                if (label != null)
                {
                    label.text = GameText.ManagerBadge;
                    label.color = Color.white;
                }
            }

            if (_managerBadge != null && _managerBadge.activeSelf != hasManager) _managerBadge.SetActive(hasManager);
        }

        /// <summary>New Worker: seconds the Worker badge blinks after the building is unlocked with its new Worker.</summary>
        internal const float NewWorkerSeconds = 4f;
        private const float NewWorkerBlinksPerSecond = 2.5f;
        private const float NewWorkerPulse = 0.3f;

        private ResortGame _trackedGame;
        private bool _wasOnIsland;
        private float _newWorkerAge = float.MaxValue;
        private Vector3? _badgeScale;

        /// <summary>
        /// New Worker: the building was just unlocked and its new Worker stands here. The "W" badge blinks and pulses and
        /// "New Worker!" shows under the name for <see cref="NewWorkerSeconds"/>, so the player sees the extra Worker and
        /// where it is. It stops early once that Worker moves away.
        /// </summary>
        public bool IsShowingNewWorker => _newWorkerAge < NewWorkerSeconds;

        /// <summary>
        /// New Worker: starts the highlight when the building joins the island during the same game (an unlock), not when
        /// a game starts or comes back from the tutorial with it already there.
        /// </summary>
        private void TrackUnlock(ResortGame game, BuildingRuntime runtime)
        {
            bool isOnIsland = runtime != null;
            if (game != _trackedGame)
            {
                _trackedGame = game;
                StopNewWorker();
            }
            else if (isOnIsland && !_wasOnIsland && runtime.HasWorker)
            {
                _newWorkerAge = 0f;
            }

            _wasOnIsland = isOnIsland;
        }

        private void ShowNewWorker(bool hasWorker)
        {
            if (!IsShowingNewWorker) return;
            if (!hasWorker)
            {
                StopNewWorker(); // the new Worker went elsewhere; the badge shows "-" as usual
                return;
            }

            _newWorkerAge += Time.deltaTime;
            if (!IsShowingNewWorker)
            {
                StopNewWorker();
                return;
            }

            // Blink between the Worker green and white, and pulse the badge a little bigger.
            float wave = Mathf.Abs(Mathf.Sin(_newWorkerAge * Mathf.PI * NewWorkerBlinksPerSecond));
            workerBadge.color = Color.Lerp(GreyboxPalette.WorkerOn, Color.white, wave);
            workerLabel.color = Color.Lerp(Color.white, GreyboxPalette.WorkerOn, wave);
            _badgeScale ??= workerBadge.transform.localScale;
            workerBadge.transform.localScale = _badgeScale.Value * (1f + NewWorkerPulse * wave);

            statusLabel.text = GameText.NewWorkerLabel;
            statusLabel.color = GreyboxPalette.WorkerOn;
            if (statusBacking != null) statusBacking.enabled = true;
        }

        private void StopNewWorker()
        {
            _newWorkerAge = float.MaxValue;
            if (workerLabel != null) workerLabel.color = Color.white;
            if (_badgeScale.HasValue && workerBadge != null) workerBadge.transform.localScale = _badgeScale.Value;
            // The badge color and the status line come back from ShowWorker on the next refresh.
        }

        /// <summary>
        /// Area unlock (S9): the building can be unlocked but isn't yet. Only its plate shows, greyed, with its name and
        /// "Tap to unlock"; no art, seats, queue or Worker badge.
        /// </summary>
        public bool IsConstructionSite { get; private set; }

        private bool? _shownBuilt;

        /// <summary>Art, seats and the Worker badge for a building on the island; none of them for a construction site.</summary>
        private void ShowBuilt(bool built)
        {
            if (_shownBuilt == built) return;
            _shownBuilt = built;

            foreach (SpriteRenderer sprite in art)
            {
                if (sprite != null) sprite.enabled = built;
            }

            if (workerBadge != null) workerBadge.gameObject.SetActive(built);
            if (markersRoot != null) markersRoot.gameObject.SetActive(built);
            if (!built && _stateGlow != null) _stateGlow.enabled = false;
        }

        private void ShowConstructionSite(ResortGame game)
        {
            body.color = GreyboxPalette.ConstructionSite;
            if (_sitePlateSize != null) body.size = _sitePlateSize.Value;
            nameLabel.text = GameText.Building(game, building);
            // "Tap to unlock" only between waves (WR6); during a wave it's just a site. Short of Coins it still opens the
            // card, which shows what is missing.
            bool tappable = game.CanOfferUnlock(building);
            statusLabel.text = tappable ? GameText.ConstructionSiteLabel : string.Empty;
            statusLabel.color = GreyboxPalette.Primary;
            if (statusBacking != null) statusBacking.enabled = tappable;
            ShowsWorker = false;
            ShownState = NeedState.Locked;
        }

        /// <summary>OUR-38 / OUR-39: red glow for BOTTLENECK, green for RECOVERING, none otherwise.</summary>
        private void ShowState(NeedState state)
        {
            bool changed = state != ShownState;
            ShownState = state;

            bool glow = state == NeedState.Bottleneck || state == NeedState.Recovering;
            if (glow && _stateGlow == null) _stateGlow = CreateStateGlow();
            if (_stateGlow != null)
            {
                _stateGlow.enabled = glow;
                if (glow) _stateGlow.color = state == NeedState.Bottleneck ? GreyboxPalette.BottleneckGlow : GreyboxPalette.RecoveringGlow;
            }

            if (changed)
            {
                Color dots = state == NeedState.Bottleneck ? GreyboxPalette.Warning : GreyboxPalette.Guest;
                foreach (SpriteRenderer dot in _queueDots) dot.color = dots;
                if (_queueOverflow != null) _queueOverflow.color = dots;
            }
        }

        private SpriteRenderer CreateStateGlow()
        {
            var go = new GameObject("StateGlow");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, StateGlowY, 0f);
            var glow = go.AddComponent<SpriteRenderer>();
            glow.sprite = body.sprite; // the rounded plate sprite, sliced to a soft rounded rectangle
            glow.drawMode = SpriteDrawMode.Sliced;
            glow.size = StateGlowSize;
            glow.sortingOrder = StateGlowSortingOrder;
            return glow;
        }

        private void ShowQueue(int waiting)
        {
            if (waiting == ShownWaiting) return;
            ShownWaiting = waiting;

            int dots = Mathf.Min(waiting, QueueMaxDots);
            while (_queueDots.Count < dots)
            {
                var go = new GameObject("QueueDot");
                go.transform.SetParent(markersRoot, false);
                go.transform.localScale = new Vector3(QueueDotSize, QueueDotSize, 1f);
                var dot = go.AddComponent<SpriteRenderer>();
                dot.sprite = seatSprite;
                dot.color = ShownState == NeedState.Bottleneck ? GreyboxPalette.Warning : GreyboxPalette.Guest;
                dot.sortingOrder = SeatSortingOrder;
                _queueDots.Add(dot);
            }

            for (int i = 0; i < _queueDots.Count; i++)
            {
                bool visible = i < dots;
                _queueDots[i].gameObject.SetActive(visible);
                if (!visible) continue;

                int row = i / QueueDotsPerRow;
                int column = i % QueueDotsPerRow;
                _queueDots[i].transform.localPosition = new Vector3(
                    (column - (QueueDotsPerRow - 1) * 0.5f) * QueueDotSpacing,
                    queueY - row * QueueDotSpacing,
                    0f);
            }

            int overflow = waiting - dots;
            if (overflow > 0 && _queueOverflow == null) _queueOverflow = CreateQueueOverflowLabel();
            if (_queueOverflow != null)
            {
                _queueOverflow.gameObject.SetActive(overflow > 0);
                _queueOverflow.text = overflow > 0 ? $"+{overflow}" : string.Empty;
            }
        }

        private TextMeshPro CreateQueueOverflowLabel()
        {
            // TextMeshPro resets its own RectTransform when added, so position a plain parent instead.
            var anchor = new GameObject("QueueOverflow");
            anchor.transform.SetParent(markersRoot, false);
            float rowsWidth = QueueDotsPerRow * QueueDotSpacing * 0.5f;
            anchor.transform.localPosition = new Vector3(rowsWidth + 0.2f, queueY - (QueueRows - 1) * QueueDotSpacing * 0.5f, 0f);

            var go = new GameObject("Text");
            go.transform.SetParent(anchor.transform, false);
            var label = go.AddComponent<TextMeshPro>();
            label.rectTransform.sizeDelta = new Vector2(0.6f, 0.3f);
            label.fontSize = 2.2f;
            label.color = GreyboxPalette.Guest;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Left;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.sortingOrder = 10;
            return label;
        }

        private void ShowWorker(bool hasWorker)
        {
            ShowsWorker = hasWorker;
            workerBadge.color = hasWorker ? GreyboxPalette.WorkerOn : GreyboxPalette.WorkerOff;
            workerLabel.text = hasWorker ? GameText.WorkerBadge : GameText.NoWorkerBadge;

            statusLabel.text = hasWorker ? string.Empty : GameText.NoWorkerLabel;
            statusLabel.color = GreyboxPalette.Warning;
            if (statusBacking != null) statusBacking.enabled = !hasWorker;
        }

        /// <summary>The plate around the seat squares: just wide enough for them, so it hides little of the island.</summary>
        private const float SeatPlatePadding = 0.12f;
        private const float SeatPlateHeight = 0.34f;
        private Vector2? _sitePlateSize;

        private void FitPlate(int seats)
        {
            if (body == null || body.drawMode == SpriteDrawMode.Simple) return;
            if (_sitePlateSize == null) _sitePlateSize = body.size;
            body.size = new Vector2(seats * SeatSpacing + SeatPlatePadding, SeatPlateHeight);
        }

        private void ShowSeats(int seats, int seated)
        {
            FitPlate(seats);
            ShownSeats = seats;
            ShownSeated = Mathf.Min(seated, seats);
            while (_seats.Count < seats)
            {
                var go = new GameObject("Seat");
                go.transform.SetParent(markersRoot, false);
                go.transform.localScale = new Vector3(SeatSize, SeatSize, 1f);
                var seat = go.AddComponent<SpriteRenderer>();
                seat.sprite = seatSprite;
                seat.sortingOrder = SeatSortingOrder;
                _seats.Add(seat);
            }

            for (int i = 0; i < _seats.Count; i++)
            {
                bool visible = i < seats;
                _seats[i].gameObject.SetActive(visible);
                if (!visible) continue;

                _seats[i].transform.localPosition = new Vector3((i - (seats - 1) * 0.5f) * SeatSpacing, seatY, 0f);
                _seats[i].color = i < seated ? GreyboxPalette.Guest : GreyboxPalette.SeatFree;
            }
        }
    }
}
