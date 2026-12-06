using System.Collections.Generic;
using ResortEmpire.Core;
using ResortEmpire.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// OUR-20 Shop: where the Coins from finished waves are spent, between waves only (WR6). A <b>SHOP</b> button in the
    /// forecast panel opens a card with one row per building on the island:
    /// <list type="bullet">
    /// <item>its seats, and <b>UPGRADE TO 5 SEATS</b> for the next level's price (UI doc S5: 3 → 5 → 7, Build doc §4.8
    /// upgrade_cost 500 / 1,200), or MAX LEVEL;</item>
    /// <item><b>HIRE CHEF</b>, its Manager, for the hire cost (UI doc S5 "Hire Bartender — 800 Coins"), or that it works
    /// there.</item>
    /// </list>
    /// Short of Coins a button stays, greyed, with what is missing: the player sees what they are saving for, never a
    /// locked mystery. Coins only, no real money (the UI doc keeps IAP out of the prototype). The top bar's Coins pill and
    /// the "Restaurant: 5 seats now!" toast stay above the card's dim, so a purchase shows at once. The card closes itself when
    /// the wave starts, and the Tutorial scene hides the button (<see cref="GreyboxUI.ShopAvailable"/>).
    /// </summary>
    internal sealed class ShopView
    {
        private const float CardWidth = 500f;
        private const float HeaderHeight = 56f;
        private const float RowHeight = 40f;
        private const float RowSpacing = 4f;
        private const float FooterHeight = 10f;
        private const float ButtonWidth = 160f;
        private const float ButtonHeight = 34f;
        private const float ButtonGap = 6f;
        private const int MaxRows = 5; // one per building in the prototype

        private readonly GreyboxUI _owner;
        private readonly RectTransform _root;
        private readonly RectTransform _topBar;
        private readonly RectTransform _card;
        private readonly TextMeshProUGUI _balance;
        private readonly List<Row> _rows = new List<Row>();

        private sealed class Row
        {
            public GameObject Root;
            public TextMeshProUGUI Name;
            public TextMeshProUGUI Seats;
            public Button Upgrade;
            public Button Manager;
            public BuildingId Building;
        }

        public ShopView(GreyboxUI owner, RectTransform root, HudView hud)
        {
            _owner = owner;
            _topBar = hud.TopBar;

            // In the forecast panel, above its note: the panel shows only between waves, at every screen width.
            OpenButton = UIFactory.Button("ShopButton", hud.ForecastPanel, GameText.ShopLabel, GreyboxPalette.Premium, UIFactory.Ink, 15, Open);
            ((RectTransform)OpenButton.transform).At(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(276f, 34f));
            OpenButton.gameObject.SetActive(false);

            Image backdrop = UIFactory.Backdrop("Shop", root);
            var backdropButton = backdrop.gameObject.AddComponent<Button>();
            backdropButton.transition = Selectable.Transition.None;
            backdropButton.onClick.AddListener(Close);
            _root = backdrop.rectTransform;

            Image card = UIFactory.Panel("Card", backdrop.transform, UIFactory.Paper);
            card.gameObject.AddComponent<Button>().transition = Selectable.Transition.None; // taps on the card don't close it
            _card = card.rectTransform;
            _card.At(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -GreyboxUI.TopBarHeight / 2f), new Vector2(CardWidth, 200f));

            TextMeshProUGUI title = UIFactory.Text("Title", _card, GameText.ShopTitle, 15, UIFactory.Ink, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            title.rectTransform.At(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -8f), new Vector2(80f, 24f));

            _balance = UIFactory.Text("Balance", _card, string.Empty, 13, GreyboxPalette.Coins, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
            _balance.rectTransform.At(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-86f, -8f), new Vector2(240f, 24f));

            Button close = UIFactory.Button("CloseButton", _card, GameText.CloseLabel, Color.white, UIFactory.Ink, 11, Close);
            ((RectTransform)close.transform).At(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(70f, 24f));

            TextMeshProUGUI note = UIFactory.Text("Note", _card, GameText.ShopNote, 11, UIFactory.Ink.WithAlpha(0.75f), TextAlignmentOptions.MidlineLeft, FontStyles.Italic);
            note.rectTransform.At(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -32f), new Vector2(CardWidth - 24f, 18f));

            for (int i = 0; i < MaxRows; i++)
            {
                _rows.Add(CreateRow(i));
            }

            _root.gameObject.SetActive(false);
        }

        /// <summary>SHOP in the forecast panel, between waves only.</summary>
        public Button OpenButton { get; }

        public bool IsOpen => _root.gameObject.activeSelf;

        public string BalanceText => _balance.text;

        /// <summary>The buildings the card lists, in order.</summary>
        public IReadOnlyList<BuildingId> ShownBuildings
        {
            get
            {
                var shown = new List<BuildingId>();
                foreach (Row row in _rows)
                {
                    if (row.Root.activeSelf) shown.Add(row.Building);
                }

                return shown;
            }
        }

        public Button GetUpgradeButton(BuildingId building) => Find(building)?.Upgrade;

        /// <summary>The building's Manager button, or null when the building has no Manager to hire.</summary>
        public Button GetManagerButton(BuildingId building)
        {
            Row row = Find(building);
            return row != null && row.Manager.gameObject.activeSelf ? row.Manager : null;
        }

        public string GetSeatsText(BuildingId building) => Find(building)?.Seats.text;

        public void Open()
        {
            ResortGame game = _owner.Game;
            if (game == null || !IsAvailable(game)) return;

            // Under the top bar, so the Coins pill and the toast stay readable over the dim; over everything else.
            _root.SetSiblingIndex(_topBar.GetSiblingIndex());
            _root.gameObject.SetActive(true);
            Show(game);
        }

        public void Close() => _root.gameObject.SetActive(false);

        /// <summary>Called every frame: the SHOP button between waves, and the open card kept current (or closed when the wave starts).</summary>
        public void Refresh(ResortGame game)
        {
            bool available = game != null && IsAvailable(game);
            if (OpenButton.gameObject.activeSelf != available) OpenButton.gameObject.SetActive(available);
            if (!IsOpen) return;
            if (!available)
            {
                Close();
                return;
            }

            Show(game);
        }

        private bool IsAvailable(ResortGame game) =>
            _owner.ShopAvailable && game.Phase == GamePhase.AwaitingWave && game.HasNextWave;

        private void Show(ResortGame game)
        {
            string balance = GameText.ShopBalance(game.Coins);
            if (_balance.text != balance) _balance.text = balance;

            int index = 0;
            foreach (BuildingRuntime building in game.Buildings)
            {
                if (index >= _rows.Count) break;
                ShowRow(game, _rows[index], building);
                index++;
            }

            for (int i = index; i < _rows.Count; i++)
            {
                if (_rows[i].Root.activeSelf) _rows[i].Root.SetActive(false);
            }

            float height = HeaderHeight + index * (RowHeight + RowSpacing) - RowSpacing + FooterHeight;
            if (!Mathf.Approximately(_card.sizeDelta.y, height)) _card.sizeDelta = new Vector2(CardWidth, height);
        }

        private static void ShowRow(ResortGame game, Row row, BuildingRuntime building)
        {
            row.Building = building.Id;
            if (!row.Root.activeSelf) row.Root.SetActive(true);
            SetText(row.Name, building.Definition.displayName);
            SetText(row.Seats, GameText.ShopSeats(building));

            // Seats: the next level for its price; greyed with what is missing, or MAX LEVEL at the top.
            UpgradeResult upgrade = game.CheckUpgrade(building.Id);
            row.Upgrade.SetLabel(GameText.ShopUpgrade(building, game.GetUpgradeCost(building.Id), game.Coins));
            row.Upgrade.interactable = upgrade == UpgradeResult.Upgraded;

            // The building's Manager, where it has one to hire (Managers off: no button).
            ManagerHireResult hire = game.CheckHireManager(building.Id);
            ManagerSettings managers = game.Config.managers;
            bool showManager = managers != null && hire != ManagerHireResult.NoManagerHere;
            if (row.Manager.gameObject.activeSelf != showManager) row.Manager.gameObject.SetActive(showManager);
            if (!showManager) return;
            row.Manager.SetLabel(GameText.ShopManager(building, managers, game.ManagerHireCost, game.Coins));
            row.Manager.interactable = hire == ManagerHireResult.Hired;
        }

        private Row CreateRow(int index)
        {
            var row = new Row();
            Image background = UIFactory.Panel($"Row{index}", _card, UIFactory.RowBackground);
            background.rectTransform.At(
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -HeaderHeight - index * (RowHeight + RowSpacing)),
                new Vector2(CardWidth - 20f, RowHeight));
            row.Root = background.gameObject;

            float textRight = 4f + ButtonWidth * 2f + ButtonGap + 8f;
            row.Name = UIFactory.Text("Name", background.transform, string.Empty, 13, UIFactory.Ink, TextAlignmentOptions.BottomLeft, FontStyles.Bold);
            row.Name.rectTransform.Fill(10f, textRight, 2f, RowHeight / 2f);
            row.Seats = UIFactory.Text("Seats", background.transform, string.Empty, 11, UIFactory.Ink.WithAlpha(0.8f), TextAlignmentOptions.TopLeft);
            row.Seats.rectTransform.Fill(10f, textRight, RowHeight / 2f, 2f);

            row.Upgrade = RowButton("Upgrade", background.transform, GreyboxPalette.Primary, Color.white, -4f - ButtonWidth - ButtonGap, () => PressUpgrade(row));
            row.Manager = RowButton("HireManager", background.transform, GreyboxPalette.Premium, UIFactory.Ink, -4f, () => PressHireManager(row));

            row.Root.SetActive(false);
            return row;
        }

        private static Button RowButton(string name, Transform row, Color background, Color textColor, float x, System.Action onClick)
        {
            Button button = UIFactory.Button(name, row, string.Empty, background, textColor, 12, onClick);
            ((RectTransform)button.transform).At(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(x, 0f), new Vector2(ButtonWidth, ButtonHeight));
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.enableAutoSizing = true; // "Missing: 1,200 Coins · 1.2x faster" shrinks instead of spilling out
            label.fontSizeMin = 7f;
            label.fontSizeMax = 12f;
            return button;
        }

        private void PressUpgrade(Row row)
        {
            ResortGame game = _owner.Game;
            if (game == null) return;
            game.UpgradeBuilding(row.Building);
            Show(game);
        }

        private void PressHireManager(Row row)
        {
            ResortGame game = _owner.Game;
            if (game == null) return;
            game.HireManager(row.Building);
            Show(game);
        }

        private Row Find(BuildingId building)
        {
            foreach (Row row in _rows)
            {
                if (row.Root.activeSelf && row.Building == building) return row;
            }

            return null;
        }

        private static void SetText(TMP_Text text, string value)
        {
            if (text.text != value) text.text = value;
        }
    }
}
