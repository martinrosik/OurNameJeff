using System.Collections.Generic;
using ResortEmpire.Core;
using ResortEmpire.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>
    /// Energy Speed Up (Build doc §4.6, AC4c): over an overloaded building on the island (queue over the bottleneck
    /// threshold) a "SPEED UP 3 Energy" button, while the player has the Energy and the building hasn't had its Speed Up in
    /// this wave. A tap spends the Energy and the building serves faster for a while; the button turns into a
    /// "FASTER 12 s" tag, and once that runs out nothing shows over that building until the next wave.
    /// <para>
    /// Without enough Energy there is no button: Energy is an optional boost, never a gate (HR1), and the prototype has
    /// no rewarded video to earn more. Moving a Worker stays the main fix (§4.5); Speed Up is for when that isn't enough.
    /// </para>
    /// </summary>
    internal sealed class SpeedUpView
    {
        private static readonly Vector2 ButtonSize = new Vector2(92f, 34f);
        private static readonly Vector2 TagSize = new Vector2(76f, 20f);

        /// <summary>World units above the building's art where the button's bottom edge sits.</summary>
        private const float AboveBuilding = 0.05f;

        private readonly GreyboxUI _owner;
        private readonly RectTransform _area;
        private readonly Dictionary<BuildingId, (Button Button, Image Tag, TextMeshProUGUI TagText)> _items =
            new Dictionary<BuildingId, (Button, Image, TextMeshProUGUI)>();

        public SpeedUpView(GreyboxUI owner, RectTransform islandArea)
        {
            _owner = owner;
            _area = islandArea;
        }

        /// <summary>The Speed Up button over <paramref name="building"/> (created on first use).</summary>
        public Button GetButton(BuildingId building) => Get(building).Button;

        public string ButtonText(BuildingId building) => Get(building).Button.GetComponentInChildren<TMP_Text>().text;

        public bool IsButtonVisible(BuildingId building) => _items.TryGetValue(building, out var item) && item.Button.gameObject.activeSelf;

        public bool IsRunningTagVisible(BuildingId building) => _items.TryGetValue(building, out var item) && item.Tag.gameObject.activeSelf;

        public string RunningTagText(BuildingId building) => _items.TryGetValue(building, out var item) ? item.TagText.text : string.Empty;

        public void Refresh(ResortGame game, IslandView island)
        {
            Camera camera = Camera.main;
            foreach (BuildingRuntime building in game.Buildings)
            {
                (Button button, Image tag, TextMeshProUGUI tagText) = Get(building.Id);
                bool running = game.IsSpeedUpActive(building.Id);
                BuildingView view = island != null ? island.GetView(building.Id) : null;
                // Offered over a building that shows its overload (red glow and queue), not one whose guests are still walking.
                bool overloadShown = island == null || island.Guests == null || view == null || view.ShownState == NeedState.Bottleneck;
                bool offered = !running && game.CanSpeedUp(building.Id) && overloadShown && !_owner.Workers.IsOpen;

                bool placed = view != null && camera != null && view.gameObject.activeInHierarchy && Place(view, camera, button, tag);

                SetActive(button.gameObject, offered && placed);
                SetActive(tag.gameObject, running && placed);
                if (offered) button.SetLabel(GameText.SpeedUpButton(game.Config.energy));
                if (running) tagText.text = GameText.SpeedUpRunning(game.CurrentWave.GetSpeedUpRemaining(building.Need));
            }
        }

        /// <summary>Puts the button and the tag just above the building and its name. False when it is off screen.</summary>
        private bool Place(BuildingView view, Camera camera, Button button, Image tag)
        {
            Bounds bounds = view.GetBounds();
            Vector3 world = new Vector3(bounds.center.x, view.GetTopWithLabel() + AboveBuilding, 0f);
            Vector3 screen = camera.WorldToScreenPoint(world);
            if (screen.z < 0f) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, screen, null, out Vector2 local)) return false;

            // The area's pivot is its centre; the button hangs from its bottom edge at that point.
            var anchor = new Vector2(0.5f, 0.5f);
            var pivot = new Vector2(0.5f, 0f);
            ((RectTransform)button.transform).At(anchor, pivot, local, ButtonSize);
            tag.rectTransform.At(anchor, pivot, local, TagSize);
            return true;
        }

        private (Button Button, Image Tag, TextMeshProUGUI TagText) Get(BuildingId building)
        {
            if (_items.TryGetValue(building, out var item)) return item;

            Button button = UIFactory.Button($"SpeedUp_{building}", _area, string.Empty, GreyboxPalette.Energy, Color.white, 12, () => Press(building));
            button.gameObject.SetActive(false);

            Image tag = UIFactory.Panel($"SpeedUpRunning_{building}", _area, GreyboxPalette.Energy.Lighten(0.2f));
            tag.raycastTarget = false; // only a label: a tap goes through to the building
            TextMeshProUGUI tagText = UIFactory.Text("Label", tag.transform, string.Empty, 11, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            tagText.rectTransform.Fill();
            tagText.raycastTarget = false;
            tag.gameObject.SetActive(false);

            item = (button, tag, tagText);
            _items[building] = item;
            return item;
        }

        private void Press(BuildingId building) => _owner.SpeedUp(building);

        private static void SetActive(GameObject target, bool active)
        {
            if (target.activeSelf != active) target.SetActive(active);
        }
    }
}
