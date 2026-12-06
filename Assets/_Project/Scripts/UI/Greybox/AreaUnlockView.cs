using ResortEmpire.Core;
using ResortEmpire.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Area unlock (UI doc S9): a card in the middle of the dimmed screen that offers a new area, one template for both
    /// triggers: after Wave Complete once its wave is reached (Pool after wave 3, Bungalows after wave 6), and from a tap
    /// on its construction site before the next wave. It says what the area adds, that it includes a Worker, and the cost.
    /// <b>Unlock</b>: the building joins the island with its Worker, for its cost in Coins. <b>Later</b>: it stays a
    /// construction site. A player who is short still sees the card, with what is missing, and UNLOCK greyed: they know
    /// what they are saving for, and the construction site keeps offering it.
    /// </summary>
    internal sealed class AreaUnlockView
    {
        private const float Width = 360f;
        private const float Height = 214f;
        private const float ContentWidth = Width - 28f;

        private readonly GreyboxUI _owner;
        private readonly GameObject _root;
        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _pitch;
        private readonly TextMeshProUGUI _adds;
        private readonly TextMeshProUGUI _includes;
        private readonly TextMeshProUGUI _cost;
        private BuildingId? _openedFromSite;

        public AreaUnlockView(GreyboxUI owner, Transform canvas)
        {
            _owner = owner;

            Image backdrop = UIFactory.Backdrop("AreaUnlock", canvas);
            _root = backdrop.gameObject;

            var center = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);
            var bottom = new Vector2(0.5f, 0f);

            Image card = UIFactory.Panel("Card", backdrop.transform, UIFactory.PanelBackground);
            card.rectTransform.At(center, center, Vector2.zero, new Vector2(Width, Height));

            Image badge = UIFactory.Panel("Badge", card.transform, GreyboxPalette.WorkerOn);
            badge.rectTransform.At(top, top, new Vector2(0f, -10f), new Vector2(96f, 22f));
            TextMeshProUGUI badgeText = UIFactory.Text("Label", badge.transform, GameText.UnlockBadge, 13, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            badgeText.rectTransform.Fill(0, 0, 0, 0);

            _title = UIFactory.Text("Title", card.transform, string.Empty, 17, UIFactory.Ink, TextAlignmentOptions.Center, FontStyles.Bold);
            _title.rectTransform.At(top, top, new Vector2(0f, -36f), new Vector2(ContentWidth, 24f));
            _title.enableAutoSizing = true;
            _title.fontSizeMin = 11f;
            _title.fontSizeMax = 17f;

            _pitch = Line("Pitch", card.transform, -60f, FontStyles.Italic);
            _adds = Line("Adds", card.transform, -82f, FontStyles.Bold);
            _includes = Line("Includes", card.transform, -100f, FontStyles.Bold);
            _includes.text = GameText.UnlockIncludesWorker;
            _cost = Line("Cost", card.transform, -118f, FontStyles.Normal);
            TextMeshProUGUI later = Line("LaterNote", card.transform, -138f, FontStyles.Italic);
            later.text = GameText.UnlockLaterNote;
            later.color = UIFactory.Ink.WithAlpha(0.7f);

            UnlockButton = UIFactory.Button("Unlock", card.transform, GameText.UnlockLabel, GreyboxPalette.Primary, Color.white, 15, PressUnlock);
            ((RectTransform)UnlockButton.transform).At(bottom, bottom, new Vector2(-72f, 12f), new Vector2(136f, 40f));
            LaterButton = UIFactory.Button("Later", card.transform, GameText.UnlockLaterLabel, Color.white, UIFactory.Ink, 15, PressLater);
            ((RectTransform)LaterButton.transform).At(bottom, bottom, new Vector2(72f, 12f), new Vector2(136f, 40f));

            _root.SetActive(false);
        }

        public bool IsVisible => _root.activeSelf;
        public string TitleText => _title.text;
        public string AddsText => _adds.text;
        public string IncludesText => _includes.text;
        public string CostText => _cost.text;
        public Button UnlockButton { get; }
        public Button LaterButton { get; }

        /// <summary>The area the card offers right now, or null when it's closed.</summary>
        public BuildingId? ShownBuilding { get; private set; }

        /// <summary>The second trigger: a tap on a construction site, before the next wave.</summary>
        public void OpenFromConstructionSite(ResortGame game, BuildingId building)
        {
            if (!game.CanOfferUnlock(building)) return;
            _openedFromSite = building;
            Refresh(game);
        }

        public void Refresh(ResortGame game)
        {
            // After Wave Complete the game offers it; before the next wave a construction site tap does too.
            if (_openedFromSite is BuildingId site && !game.CanOfferUnlock(site)) _openedFromSite = null;
            BuildingDefinition shown = game.UnlockOffer ?? (_openedFromSite is BuildingId opened ? game.Config.GetBuilding(opened) : null);

            ShownBuilding = shown?.building;
            bool show = shown != null;
            if (_root.activeSelf != show) _root.SetActive(show);
            if (!show) return;

            _title.text = GameText.UnlockTitle(game, shown.building);
            _pitch.text = GameText.UnlockPitch(shown.building);
            _adds.text = GameText.UnlockAddsNeed(game, shown);

            // The cost, and what is missing when the player is short: then UNLOCK is greyed, LATER always works.
            bool affordable = game.CanUnlock(shown.building);
            string cost = GameText.UnlockCost(game.GetUnlockCost(shown.building), game.Coins);
            if (_cost.text != cost) _cost.text = cost;
            _cost.color = affordable ? UIFactory.Ink : GreyboxPalette.Warning;
            UnlockButton.interactable = affordable;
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

        private void PressUnlock()
        {
            ResortGame game = _owner.Game;
            if (game != null && ShownBuilding is BuildingId building) game.UnlockBuilding(building);
            _openedFromSite = null;
            if (game != null) Refresh(game); // the next area, if two are waiting
        }

        private void PressLater()
        {
            ResortGame game = _owner.Game;
            if (game != null && game.IsUnlockOffered) game.SkipUnlock();
            _openedFromSite = null;
            _root.SetActive(false);
            ShownBuilding = null;
        }
    }
}
