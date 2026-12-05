using ResortEmpire.Core;
using ResortEmpire.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// VIP guests (OUR-15): when a VIP group asks to join the next wave, a gold card in the middle of the dimmed screen asks
    /// the player to choose. It shows what the VIPs want, how picky they are and the best reward.
    /// <b>Accept</b>: the group arrives during the next wave, on top of its ordinary guests.
    /// <b>Decline</b>: the wave plays with its ordinary guests only, no penalty. The card stays until the player picks one.
    /// </summary>
    internal sealed class VipOfferView
    {
        private const float Width = 360f;
        private const float Height = 200f;
        private const float ContentWidth = Width - 28f;

        private readonly GreyboxUI _owner;
        private readonly GameObject _root;
        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _needs;
        private readonly TextMeshProUGUI _strict;
        private readonly TextMeshProUGUI _reward;

        public VipOfferView(GreyboxUI owner, Transform canvas)
        {
            _owner = owner;

            Image backdrop = UIFactory.Backdrop("VipOffer", canvas);
            _root = backdrop.gameObject;

            var center = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);
            var bottom = new Vector2(0.5f, 0f);

            // A gold frame around a light card, so it reads as something special.
            Image frame = UIFactory.Panel("Frame", backdrop.transform, GreyboxPalette.StarEarnedOutline);
            frame.rectTransform.At(center, center, Vector2.zero, new Vector2(Width + 8f, Height + 8f));
            Image card = UIFactory.Panel("Card", frame.transform, GreyboxPalette.Premium);
            card.rectTransform.At(center, center, Vector2.zero, new Vector2(Width, Height));

            Image badge = UIFactory.Panel("VipBadge", card.transform, GreyboxPalette.StarEarnedOutline);
            badge.rectTransform.At(top, top, new Vector2(0f, -10f), new Vector2(56f, 22f));
            TextMeshProUGUI badgeText = UIFactory.Text("Label", badge.transform, "VIP", 14, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            badgeText.rectTransform.Fill(0, 0, 0, 0);

            _title = UIFactory.Text("Title", card.transform, string.Empty, 17, UIFactory.Ink, TextAlignmentOptions.Center, FontStyles.Bold);
            _title.rectTransform.At(top, top, new Vector2(0f, -36f), new Vector2(ContentWidth, 24f));
            _title.enableAutoSizing = true;
            _title.fontSizeMin = 11f;
            _title.fontSizeMax = 17f;

            _needs = Line("Needs", card.transform, -62f, FontStyles.Bold);
            _strict = Line("Strict", card.transform, -80f, FontStyles.Normal);
            _reward = Line("Reward", card.transform, -98f, FontStyles.Bold);
            TextMeshProUGUI noPenalty = Line("NoPenalty", card.transform, -116f, FontStyles.Italic);
            noPenalty.text = GameText.VipNoPenalty;
            noPenalty.enableAutoSizing = false; // two lines instead
            noPenalty.fontSize = 11;
            noPenalty.textWrappingMode = TextWrappingModes.Normal;
            noPenalty.rectTransform.sizeDelta = new Vector2(ContentWidth, 30f);
            noPenalty.color = UIFactory.Ink.WithAlpha(0.7f);

            AcceptButton = UIFactory.Button("AcceptVip", card.transform, GameText.VipAcceptLabel, GreyboxPalette.StarEarnedOutline, Color.white, 15, PressAccept);
            ((RectTransform)AcceptButton.transform).At(bottom, bottom, new Vector2(-72f, 12f), new Vector2(136f, 40f));
            DeclineButton = UIFactory.Button("DeclineVip", card.transform, GameText.VipDeclineLabel, Color.white, UIFactory.Ink, 15, PressDecline);
            ((RectTransform)DeclineButton.transform).At(bottom, bottom, new Vector2(72f, 12f), new Vector2(136f, 40f));

            _root.SetActive(false);
        }

        public bool IsVisible => _root.activeSelf;
        public string NeedsText => _needs.text;
        public string RewardText => _reward.text;
        public Button AcceptButton { get; }
        public Button DeclineButton { get; }

        public void Refresh(ResortGame game)
        {
            bool show = game.IsVipOffered && game.Config.vip != null;
            if (_root.activeSelf != show) _root.SetActive(show);
            if (!show) return;

            _title.text = GameText.VipOfferTitle(game);
            _needs.text = GameText.VipOfferNeeds(game);
            _strict.text = GameText.VipOfferStrict(game.Config.vip);
            _reward.text = GameText.VipOfferReward(game.Config.vip);
        }

        private static TextMeshProUGUI Line(string name, Transform parent, float y, FontStyles style)
        {
            TextMeshProUGUI text = UIFactory.Text(name, parent, string.Empty, 12, UIFactory.Ink, TextAlignmentOptions.Center, style);
            text.rectTransform.At(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(ContentWidth, 18f));
            // A long line ("4 VIP guests, each wants Rooms, Drinks, Food & Relax") shrinks to fit instead of being cut off.
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMin = 8f;
            text.fontSizeMax = 12f;
            return text;
        }

        private void PressAccept()
        {
            _owner.Game?.AcceptVip();
            _root.SetActive(false);
        }

        private void PressDecline()
        {
            _owner.Game?.DeclineVip();
            _root.SetActive(false);
        }
    }
}
