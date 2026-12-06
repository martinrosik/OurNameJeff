using ResortEmpire.Core;
using ResortEmpire.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// OUR-51 (UI doc S5 Upgrade Suggestion): a card in the middle of the dimmed screen right after Wave Complete. It
    /// suggests upgrading the worst-performing building (<see cref="ResortGame.UpgradeSuggestion"/>) and says why: how
    /// long its queue was too long. <b>Upgrade Now</b> raises the building a level for its cost in Coins (OUR-53, Build
    /// doc §4.8 upgrade_cost); <b>Later</b> closes the card. A player who is short still sees the card, with what is
    /// missing, and UPGRADE NOW greyed: they know what they are saving for, and the Shop sells the same upgrade later.
    /// OUR-52: a before/after of the building's seats, "NOW 3 seats -> AFTER UPGRADE 5 seats", the one thing a prototype
    /// upgrade changes (UI doc S5).
    /// </summary>
    internal sealed class UpgradeSuggestionView
    {
        private const float Width = 360f;
        private const float Height = 226f;
        private const float ContentWidth = Width - 28f;
        private const float SideWidth = 130f;
        private const float SideOffset = 80f;
        private const float ComparisonY = -84f;
        private const float ArrowSize = 22f;

        private readonly GreyboxUI _owner;
        private readonly GameObject _root;
        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _reason;
        private readonly TextMeshProUGUI _seatsBefore;
        private readonly TextMeshProUGUI _seatsAfter;
        private readonly TextMeshProUGUI _benefit;
        private readonly TextMeshProUGUI _cost;

        public UpgradeSuggestionView(GreyboxUI owner, Transform canvas)
        {
            _owner = owner;

            Image backdrop = UIFactory.Backdrop("UpgradeSuggestion", canvas);
            _root = backdrop.gameObject;

            var center = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);
            var bottom = new Vector2(0.5f, 0f);

            Image card = UIFactory.Panel("Card", backdrop.transform, UIFactory.PanelBackground);
            card.rectTransform.At(center, center, Vector2.zero, new Vector2(Width, Height));

            Image badge = UIFactory.Panel("Badge", card.transform, GreyboxPalette.Primary);
            badge.rectTransform.At(top, top, new Vector2(0f, -10f), new Vector2(96f, 22f));
            TextMeshProUGUI badgeText = UIFactory.Text("Label", badge.transform, GameText.UpgradeSuggestionBadge, 13, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            badgeText.rectTransform.Fill(0, 0, 0, 0);

            _title = UIFactory.Text("Title", card.transform, string.Empty, 17, UIFactory.Ink, TextAlignmentOptions.Center, FontStyles.Bold);
            _title.rectTransform.At(top, top, new Vector2(0f, -36f), new Vector2(ContentWidth, 24f));

            _reason = Line("Reason", card.transform, -62f, FontStyles.Bold);

            // OUR-52: before on the left, after on the right in green, an arrow between them.
            Caption("BeforeLabel", card.transform, -SideOffset, GameText.UpgradeBeforeLabel);
            Caption("AfterLabel", card.transform, SideOffset, GameText.UpgradeAfterLabel);
            _seatsBefore = SeatCount("SeatsBefore", card.transform, -SideOffset, UIFactory.Ink);
            _seatsAfter = SeatCount("SeatsAfter", card.transform, SideOffset, GreyboxPalette.NeedGood);
            Image arrow = UIFactory.Icon("Arrow", card.transform, ResultIconArt.Arrow, UIFactory.Ink);
            arrow.rectTransform.At(top, top, new Vector2(0f, ComparisonY - 16f), new Vector2(ArrowSize, ArrowSize));

            _benefit = Line("Benefit", card.transform, -130f, FontStyles.Normal);
            _cost = Line("Cost", card.transform, -150f, FontStyles.Italic);
            _cost.color = UIFactory.Ink.WithAlpha(0.7f);

            UpgradeNowButton = UIFactory.Button("UpgradeNow", card.transform, GameText.UpgradeNowLabel, GreyboxPalette.Primary, Color.white, 15, PressUpgradeNow);
            ((RectTransform)UpgradeNowButton.transform).At(bottom, bottom, new Vector2(-72f, 12f), new Vector2(136f, 40f));
            LaterButton = UIFactory.Button("Later", card.transform, GameText.UpgradeLaterLabel, Color.white, UIFactory.Ink, 15, PressLater);
            ((RectTransform)LaterButton.transform).At(bottom, bottom, new Vector2(72f, 12f), new Vector2(136f, 40f));

            _root.SetActive(false);
        }

        public bool IsVisible => _root.activeSelf;
        public string TitleText => _title.text;
        public string ReasonText => _reason.text;
        public string SeatsBeforeText => _seatsBefore.text;
        public string SeatsAfterText => _seatsAfter.text;
        public Color SeatsAfterColor => _seatsAfter.color;
        public string BenefitText => _benefit.text;
        public string CostText => _cost.text;
        public Button UpgradeNowButton { get; }
        public Button LaterButton { get; }

        public void Refresh(ResortGame game)
        {
            BuildingRuntime building = game.UpgradeSuggestion;
            bool show = building != null;
            if (_root.activeSelf != show) _root.SetActive(show);
            if (!show) return;

            _title.text = GameText.UpgradeSuggestionTitle(game, building.Id);
            _reason.text = GameText.UpgradeSuggestionReason(game, building.Need, game.LastWaveResult.Breakdown.UpgradeBottleneckSeconds);
            _seatsBefore.text = GameText.Seats(building.Seats);
            _seatsAfter.text = GameText.Seats(building.NextLevelSeats);
            _benefit.text = GameText.UpgradeSuggestionBenefit(building);

            // The cost, and what is missing when the player is short: then UPGRADE NOW is greyed, LATER always works.
            bool affordable = game.CanUpgrade(building.Id);
            string cost = GameText.UpgradeCost(game.GetUpgradeCost(building.Id), game.Coins);
            if (_cost.text != cost) _cost.text = cost;
            _cost.color = affordable ? UIFactory.Ink.WithAlpha(0.7f) : GreyboxPalette.Warning;
            UpgradeNowButton.interactable = affordable;
        }

        private static TextMeshProUGUI Line(string name, Transform parent, float y, FontStyles style)
        {
            TextMeshProUGUI text = UIFactory.Text(name, parent, string.Empty, 12, UIFactory.Ink, TextAlignmentOptions.Center, style);
            text.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(ContentWidth, 18f));
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMin = 8f;
            text.fontSizeMax = 12f;
            return text;
        }

        /// <summary>OUR-52: the small "NOW" / "AFTER UPGRADE" caption over one side of the before/after.</summary>
        private static void Caption(string name, Transform parent, float x, string label)
        {
            TextMeshProUGUI text = UIFactory.Text(name, parent, label, 10, UIFactory.Ink.WithAlpha(0.7f), TextAlignmentOptions.Center, FontStyles.Bold);
            text.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, ComparisonY), new Vector2(SideWidth, 14f));
        }

        /// <summary>OUR-52: the big seat count of one side of the before/after, under its caption.</summary>
        private static TextMeshProUGUI SeatCount(string name, Transform parent, float x, Color color)
        {
            TextMeshProUGUI text = UIFactory.Text(name, parent, string.Empty, 18, color, TextAlignmentOptions.Center, FontStyles.Bold);
            text.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, ComparisonY - 14f), new Vector2(SideWidth, 26f));
            return text;
        }

        private void PressUpgradeNow()
        {
            ResortGame game = _owner.Game;
            if (game?.UpgradeSuggestion is BuildingRuntime building && game.UpgradeBuilding(building.Id) != UpgradeResult.Upgraded) return; // short of Coins: the card stays, LATER answers it
            _root.SetActive(false);
        }

        // Later closes the card; the building can still be upgraded once the suggestion comes again after a wave.
        private void PressLater()
        {
            _owner.Game?.DismissUpgradeSuggestion();
            _root.SetActive(false);
        }
    }
}
