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
    /// long its queue was too long. <b>Upgrade Now</b> and <b>Later</b> both close it for now; Upgrade Now buys the
    /// upgrade once upgrades exist (OUR-53).
    /// </summary>
    internal sealed class UpgradeSuggestionView
    {
        private const float Width = 360f;
        private const float Height = 184f;
        private const float ContentWidth = Width - 28f;

        private readonly GreyboxUI _owner;
        private readonly GameObject _root;
        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _reason;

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
            TextMeshProUGUI benefit = Line("Benefit", card.transform, -82f, FontStyles.Normal);
            benefit.text = GameText.UpgradeSuggestionBenefit;
            TextMeshProUGUI note = Line("ComingSoonNote", card.transform, -104f, FontStyles.Italic);
            note.text = GameText.UpgradeComingSoonNote;
            note.color = UIFactory.Ink.WithAlpha(0.7f);

            UpgradeNowButton = UIFactory.Button("UpgradeNow", card.transform, GameText.UpgradeNowLabel, GreyboxPalette.Primary, Color.white, 15, Close);
            ((RectTransform)UpgradeNowButton.transform).At(bottom, bottom, new Vector2(-72f, 12f), new Vector2(136f, 40f));
            LaterButton = UIFactory.Button("Later", card.transform, GameText.UpgradeLaterLabel, Color.white, UIFactory.Ink, 15, Close);
            ((RectTransform)LaterButton.transform).At(bottom, bottom, new Vector2(72f, 12f), new Vector2(136f, 40f));

            _root.SetActive(false);
        }

        public bool IsVisible => _root.activeSelf;
        public string TitleText => _title.text;
        public string ReasonText => _reason.text;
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

        // Upgrade Now buys the upgrade once upgrades exist (OUR-53); until then both buttons close the card.
        private void Close()
        {
            _owner.Game?.DismissUpgradeSuggestion();
            _root.SetActive(false);
        }
    }
}
