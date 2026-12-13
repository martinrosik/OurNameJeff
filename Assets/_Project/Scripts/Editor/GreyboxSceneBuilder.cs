using System.Collections.Generic;
using ResortEmpire.Core;
using ResortEmpire.Game;
using ResortEmpire.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace ResortEmpire.Editor
{
    /// <summary>
    /// Lays out the greybox in Game.unity (OUR-31): Game (controller), Island (sand, grass, palms, rocks, bushes,
    /// dock, guest boat and the buildings from the config, with placeholder Kenney art and their Worker and
    /// capacity indicators, and the walking guests) and UI. Re-running it replaces those three roots, so local tweaks to them are lost.
    /// Move things by hand afterwards if you like; the code doesn't depend on positions.
    /// It then rebuilds Tutorial.unity from the result (<see cref="TutorialSceneBuilder"/>).
    /// </summary>
    public static class GreyboxSceneBuilder
    {
        private const string GameScenePath = "Assets/_Project/Scenes/Game.unity";
        private const string KenneyPirate = "Assets/_Project/Art/Kenney/Pirate/";
        private const string NeedIcons = "Assets/_Project/Art/Icons/";

        // The painted island (Island_Main_Background.png): the 756 x 1344 picture with open sea added around it (640 px
        // left, 1300 px right, 60 px on top) so it fills wide screens too. At 112 px per unit the island fits the free
        // area left of the side panel, with the hilltop plot low enough that its building's name clears the top bar.
        private const string IslandBackground = "Assets/_Project/Art/Island/Island_Main_Background.png";
        private const float IslandPixelsPerUnit = 112f;
        private static readonly Vector2 PictureMiddle = new Vector2(708f, 642f); // the background's middle, in picture pixels
        private static readonly Vector2 PictureAnchor = new Vector2(380f, 280f); // the hilltop plot, in picture pixels...
        private static readonly Vector2 AnchorOnScreen = new Vector2(-3.2f, 2.33f); // ...and where it sits in the world

        /// <summary>A point on the island picture (pixels from its top left, before the sea was added) in island space.</summary>
        private static Vector3 OnPicture(float x, float y) => new Vector3(
            AnchorOnScreen.x + (x - PictureAnchor.x) / IslandPixelsPerUnit,
            AnchorOnScreen.y - (y - PictureAnchor.y) / IslandPixelsPerUnit,
            0f);

        // Building pictures per level (Bld_<Name>_Lv1..3). Each is drawn about as wide as its plot (see Plot), no
        // taller than 1.1 times that, standing on the plot's front edge, so it covers little of the trees around it.
        private const string BuildingArt = "Assets/_Project/Art/Buildings/";
        private const float BuildingMaxAspect = 1.1f;
        private const float BuildingBottom = -0.42f; // times the width, below the plot's middle

        // Building layout (local to the building): name, art, a patio plate with the seats underneath.
        // OUR-38 will add the queue below the plate (around y -1.1).
        private static readonly Vector2 PlateSize = new Vector2(2.3f, 0.5f);

        private const int BackgroundOrder = 0;
        private const int PlateOrder = 5;
        private const int ArtOrder = 6;
        private const int GuestOrder = 7;
        private const int BadgeOrder = 8;
        private const int LabelBackingOrder = 9;

        [MenuItem("Resort Empire/Greybox/Rebuild Greybox Scene", priority = 301)]
        public static void Build()
        {
            if (GreyboxArtGenerator.Square == null || GreyboxArtGenerator.Rounded == null || GreyboxArtGenerator.Circle == null || GreyboxArtGenerator.Star == null)
            {
                GreyboxArtGenerator.Generate();
            }

            if (GreyboxArtGenerator.SettingsIcon == null)
            {
                GreyboxArtGenerator.GenerateSettingsIcon();
            }

            if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(PrototypeConfigDefaults.AssetPath, AssetPathToGUIDOptions.OnlyExistingAssets)))
            {
                Debug.LogError($"Missing {PrototypeConfigDefaults.AssetPath}. Use Resort Empire/Config/Create Prototype Config first.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);

            // Load assets only after opening the scene: OpenScene unloads unused assets, which would leave
            // references loaded earlier pointing at destroyed objects (and saving them as missing).
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(PrototypeConfigDefaults.AssetPath);

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "Game" || root.name == "Island" || root.name == "UI")
                {
                    Object.DestroyImmediate(root);
                }
            }

            var gameObject = new GameObject("Game");
            var controller = gameObject.AddComponent<GameController>();
            SetReference(controller, "config", config);

            BuildIsland(controller, config);

            // Nothing on the island is tappable yet (moving Workers by tapping a building is OUR-45).
            Camera camera = Object.FindAnyObjectByType<Camera>();
            if (camera != null && camera.TryGetComponent(out Physics2DRaycaster raycaster))
            {
                Object.DestroyImmediate(raycaster);
            }

            var uiObject = new GameObject("UI");
            var ui = uiObject.AddComponent<GreyboxUI>();
            SetReference(ui, "controller", controller);
            SetReference(ui, "roundedSprite", GreyboxArtGenerator.Rounded);
            SetReference(ui, "starSprite", GreyboxArtGenerator.Star);
            SetReference(ui, "roomsIcon", LoadNeedIcon(NeedId.Rooms));
            SetReference(ui, "drinksIcon", LoadNeedIcon(NeedId.Drinks));
            SetReference(ui, "foodIcon", LoadNeedIcon(NeedId.Food));
            SetReference(ui, "relaxIcon", LoadNeedIcon(NeedId.Relax));
            SetReference(ui, "oceanViewIcon", LoadNeedIcon(NeedId.OceanView));
            SetReference(ui, "settingsIcon", GreyboxArtGenerator.SettingsIcon);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Greybox scene rebuilt.");

            // The tutorial plays on a copy of this island; rebuild it so the two stay the same.
            TutorialSceneBuilder.Build();
        }

        private static void BuildIsland(GameController controller, GameConfig config)
        {
            var root = new GameObject("Island");
            var island = root.AddComponent<IslandView>();
            SetReference(island, "controller", controller);

            // The painted island already has its own beach, trees, rocks and dock.
            var background = AssetDatabase.LoadAssetAtPath<Sprite>(IslandBackground);
            float backgroundWidth = background != null ? background.texture.width / IslandPixelsPerUnit : 1f;
            Art(root.transform, "Background", IslandBackground, OnPicture(PictureMiddle.x, PictureMiddle.y), backgroundWidth, BackgroundOrder);

            foreach (BuildingDefinition definition in config.buildings)
            {
                BuildBuilding(root.transform, definition);
            }

            var boatObject = new GameObject("Boat");
            boatObject.transform.SetParent(root.transform, false);
            var boat = boatObject.AddComponent<BoatView>();
            GameObject ship = Art(boatObject.transform, "Ship", KenneyPirate + "ship-small.png", Vector3.zero, 1.3f, 4).gameObject;
            SetReference(boat, "visual", ship);
            SetVector3(boat, "dockPosition", OnPicture(645f, 1060f));
            SetVector3(boat, "seaPosition", OnPicture(1000f, 1420f));
            SetReference(island, "boat", boat);

            BuildGuests(root.transform, island);
        }

        /// <summary>Animated guests walking from the dock to the buildings (Kenney Mini Characters, see GuestSpriteBaker).</summary>
        private static void BuildGuests(Transform parent, IslandView island)
        {
            var guestsObject = new GameObject("Guests");
            guestsObject.transform.SetParent(parent, false);
            var guests = guestsObject.AddComponent<GuestCrowdView>();

            var so = new SerializedObject(guests);
            // Guests step off on the dock and keep to the stone path: up from the beach to the plaza where the paths
            // meet, then along each building's branch to its door (points in picture pixels, see OnPicture).
            so.FindProperty("dockPosition").vector3Value = OnPicture(468f, 948f);
            so.FindProperty("plazaPosition").vector3Value = OnPicture(375f, 607f);
            // Up the stepping stones from the dock, then the main path past the stairs to the plaza (traced on the picture).
            SetPoints(so.FindProperty("dockPath"), OnPicture(440f, 930f), OnPicture(418f, 905f), OnPicture(393f, 890f), OnPicture(366f, 870f), OnPicture(350f, 845f), OnPicture(352f, 820f), OnPicture(362f, 795f), OnPicture(360f, 770f), OnPicture(348f, 745f), OnPicture(335f, 715f), OnPicture(338f, 690f), OnPicture(345f, 665f), OnPicture(360f, 635f));
            so.FindProperty("sortingOrder").intValue = GuestOrder;

            // The plaza sits on the ring of path around the small hill in the middle; every branch starts from the ring.
            var doors = new[]
            {
                // Hotel, on the hill to the left: round the ring's left side, then west to the fenced plot.
                (BuildingId.Reception, OnPicture(232f, 515f), new[] { OnPicture(330f, 608f), OnPicture(303f, 595f), OnPicture(300f, 565f), OnPicture(300f, 545f), OnPicture(285f, 530f), OnPicture(258f, 515f) }),
                // Beach Bar, on the upper beach: the same way, then north up to the fenced plot on the sand.
                (BuildingId.BeachBar, OnPicture(242f, 470f), new[] { OnPicture(330f, 608f), OnPicture(303f, 595f), OnPicture(300f, 565f), OnPicture(300f, 545f), OnPicture(285f, 530f), OnPicture(258f, 515f), OnPicture(240f, 495f) }),
                // Restaurant, bottom left: the branch down the slope to the stone-walled plot.
                (BuildingId.Restaurant, OnPicture(238f, 715f), new[] { OnPicture(330f, 608f), OnPicture(300f, 640f), OnPicture(278f, 668f), OnPicture(258f, 692f) }),
                // Pool, bottom right: east, then over the stepping stones across the stream.
                (BuildingId.Pool, OnPicture(505f, 712f), new[] { OnPicture(430f, 605f), OnPicture(450f, 640f), OnPicture(465f, 670f), OnPicture(482f, 690f) }),
                // Bungalows: round the ring's right side, then the winding path and the stairs up the hill.
                (BuildingId.Bungalows, OnPicture(472f, 305f), new[] { OnPicture(420f, 605f), OnPicture(432f, 575f), OnPicture(425f, 545f), OnPicture(410f, 525f), OnPicture(405f, 505f), OnPicture(427f, 467f), OnPicture(440f, 447f), OnPicture(457f, 427f), OnPicture(477f, 413f), OnPicture(487f, 397f), OnPicture(483f, 383f), OnPicture(467f, 373f), OnPicture(447f, 363f), OnPicture(427f, 355f), OnPicture(413f, 347f), OnPicture(407f, 335f), OnPicture(417f, 325f), OnPicture(440f, 320f), OnPicture(460f, 318f) }),
            };
            SerializedProperty doorsProperty = so.FindProperty("doorSetups");
            doorsProperty.arraySize = doors.Length;
            for (int i = 0; i < doors.Length; i++)
            {
                SerializedProperty door = doorsProperty.GetArrayElementAtIndex(i);
                door.FindPropertyRelative("building").enumValueIndex = (int)doors[i].Item1;
                door.FindPropertyRelative("door").vector3Value = doors[i].Item2 - BuildingPosition(doors[i].Item1);
                SetPoints(door.FindPropertyRelative("path"), doors[i].Item3);
            }

            List<GuestLook> looks = LoadGuestLooks();
            SerializedProperty looksProperty = so.FindProperty("looks");
            looksProperty.arraySize = looks.Count;
            for (int i = 0; i < looks.Count; i++)
            {
                SerializedProperty look = looksProperty.GetArrayElementAtIndex(i);
                look.FindPropertyRelative("name").stringValue = looks[i].name;
                SetSprites(look.FindPropertyRelative("walkFront"), looks[i].walkFront);
                SetSprites(look.FindPropertyRelative("walkBack"), looks[i].walkBack);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            SetReference(island, "guests", guests);

            if (looks.Count == 0)
            {
                Debug.LogWarning($"No guest sprites in {GuestSpriteBaker.OutputFolder}. Run Resort Empire/Art/Bake Guest Characters.");
            }
        }

        /// <summary>Every Guest_*_Walk.png sheet, split into its Front and Back walk frames in order.</summary>
        private static List<GuestLook> LoadGuestLooks()
        {
            var looks = new List<GuestLook>();
            foreach (string guid in AssetDatabase.FindAssets("Guest_ t:Texture2D", new[] { GuestSpriteBaker.OutputFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var front = new SortedDictionary<int, Sprite>();
                var back = new SortedDictionary<int, Sprite>();
                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (!(asset is Sprite sprite)) continue;
                    string[] parts = sprite.name.Split('_');
                    if (parts.Length < 2 || !int.TryParse(parts[parts.Length - 1], out int frame)) continue;
                    string row = parts[parts.Length - 2];
                    if (row == "Front") front[frame] = sprite;
                    else if (row == "Back") back[frame] = sprite;
                }

                if (front.Count == 0 || back.Count == 0) continue;
                looks.Add(new GuestLook
                {
                    name = System.IO.Path.GetFileNameWithoutExtension(path),
                    walkFront = new List<Sprite>(front.Values).ToArray(),
                    walkBack = new List<Sprite>(back.Values).ToArray(),
                });
            }

            return looks;
        }

        private static void SetPoints(SerializedProperty array, params Vector3[] points)
        {
            array.arraySize = points.Length;
            for (int i = 0; i < points.Length; i++)
            {
                array.GetArrayElementAtIndex(i).vector3Value = points[i];
            }
        }

        private static void SetSprites(SerializedProperty array, Sprite[] sprites)
        {
            array.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            }
        }

        private static void BuildBuilding(Transform parent, BuildingDefinition definition)
        {
            var root = new GameObject($"Building_{definition.building}");
            root.transform.SetParent(parent, false);
            PlotLayout plot = Plot(definition.building);
            root.transform.localPosition = plot.Position;

            var view = root.AddComponent<BuildingView>();

            // Sizes from the level pictures: level 1 sets the seats and badge, the tallest level where the name goes.
            Sprite[] levels = LoadLevelSprites(definition.building);
            float width = plot.Width;
            float bottom = BuildingBottom * width;
            float firstHeight = levels.Length > 0 ? DrawnHeight(levels[0], width) : width * 0.8f;
            float tallest = firstHeight;
            foreach (Sprite level in levels) tallest = Mathf.Max(tallest, DrawnHeight(level, width));

            List<SpriteRenderer> art = BuildArt(root.transform, definition.building, width, bottom + firstHeight * 0.5f);
            foreach (SpriteRenderer picture in art) picture.flipX = plot.Mirrored; // kept when BuildingView swaps the level

            // OUR-50: the seats sit on this plate (one square per seat, created by BuildingView), at the building's front.
            float plateY = bottom + 0.05f;
            SpriteRenderer plate = Sliced(root.transform, "Plate", GreyboxPalette.ForBuilding(definition.building), new Vector3(plot.SeatsShift, plateY, 0f), PlateSize, PlateOrder);
            var markers = new GameObject("Seats").transform;
            markers.SetParent(root.transform, false);
            markers.localPosition = new Vector3(plot.SeatsShift, 0f, 0f);

            // OUR-48: Worker badge ("W" / grey "-") and the "No Worker" label. On the name's side when the name is beside
            // the building, away from the building next to it.
            SpriteRenderer badge = Shape(root.transform, "WorkerBadge", GreyboxArtGenerator.Circle, GreyboxPalette.WorkerOn, new Vector3((plot.NameBeside ? -1f : 1f) * (width * 0.5f + 0.1f), bottom + firstHeight - 0.15f, 0f), new Vector2(0.46f, 0.46f), BadgeOrder);
            TMP_Text workerLabel = Label(badge.transform, "WorkerLabel", "W", 2.8f, Color.white, Vector3.zero, new Vector2(1f, 1f), FontStyles.Bold);
            workerLabel.transform.parent.localScale = new Vector3(1f / 0.46f, 1f / 0.46f, 1f);

            // The name above the tallest level, or beside the building where the plot above is too close (see Plot).
            Vector3 namePosition = plot.NameBeside
                ? new Vector3(-width * 0.5f - 0.95f, bottom + firstHeight * 0.6f, 0f)
                : new Vector3(0f, bottom + tallest + 0.22f, 0f);
            Vector3 statusPosition = namePosition + new Vector3(0f, -0.32f, 0f);
            Sliced(root.transform, "NameBacking", WithAlpha(GreyboxPalette.Paper, 0.85f), namePosition, new Vector2(1.8f, 0.34f), LabelBackingOrder);
            TMP_Text nameLabel = Label(root.transform, "Name", definition.displayName, 2.8f, GreyboxPalette.Ink, namePosition, new Vector2(2.1f, 0.4f), FontStyles.Bold);
            SpriteRenderer statusBacking = Sliced(root.transform, "StatusBacking", WithAlpha(GreyboxPalette.Paper, 0.85f), statusPosition, new Vector2(1.7f, 0.28f), LabelBackingOrder);
            TMP_Text status = Label(root.transform, "Status", string.Empty, 2.4f, GreyboxPalette.Warning, statusPosition, new Vector2(2.0f, 0.35f), FontStyles.Bold);

            var so = new SerializedObject(view);
            so.FindProperty("building").enumValueIndex = (int)definition.building;
            SerializedProperty levelsProperty = so.FindProperty("levelSprites");
            levelsProperty.arraySize = levels.Length;
            for (int i = 0; i < levels.Length; i++)
            {
                levelsProperty.GetArrayElementAtIndex(i).objectReferenceValue = levels[i];
            }

            so.FindProperty("levelSpriteWidth").floatValue = width;
            so.FindProperty("levelSpriteMaxHeight").floatValue = width * BuildingMaxAspect;
            so.FindProperty("levelSpriteBottom").floatValue = bottom;
            so.FindProperty("queueY").floatValue = plateY - 0.4f;
            SerializedProperty artProperty = so.FindProperty("art");
            artProperty.arraySize = art.Count;
            for (int i = 0; i < art.Count; i++)
            {
                artProperty.GetArrayElementAtIndex(i).objectReferenceValue = art[i];
            }

            so.FindProperty("body").objectReferenceValue = plate;
            so.FindProperty("seatY").floatValue = plateY;
            so.FindProperty("workerBadge").objectReferenceValue = badge;
            so.FindProperty("workerLabel").objectReferenceValue = workerLabel;
            so.FindProperty("nameLabel").objectReferenceValue = nameLabel;
            so.FindProperty("statusLabel").objectReferenceValue = status;
            so.FindProperty("statusBacking").objectReferenceValue = statusBacking;
            so.FindProperty("markersRoot").objectReferenceValue = markers;
            so.FindProperty("seatSprite").objectReferenceValue = GreyboxArtGenerator.Square;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The building's level 1 picture; BuildingView swaps it for the next level's after an upgrade.</summary>
        private static List<SpriteRenderer> BuildArt(Transform parent, BuildingId building, float width, float y)
        {
            return new List<SpriteRenderer>
            {
                Art(parent, "Art", $"{BuildingArt}Bld_{building}_Lv1.png", new Vector3(0f, y, 0f), width, ArtOrder),
            };
        }

        /// <summary>How tall a level picture is drawn at this width (BuildingView scales it the same way).</summary>
        private static float DrawnHeight(Sprite sprite, float width)
        {
            Vector2 size = sprite.bounds.size;
            float scale = Mathf.Min(width / size.x, width * BuildingMaxAspect / size.y);
            return size.y * scale;
        }

        /// <summary>Bld_&lt;Name&gt;_Lv1, _Lv2, ... for as many levels as there are pictures (see CONTRIBUTING asset naming).</summary>
        private static Sprite[] LoadLevelSprites(BuildingId building)
        {
            var sprites = new List<Sprite>();
            for (int level = 1; ; level++)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{BuildingArt}Bld_{building}_Lv{level}.png");
                if (sprite == null) break;
                sprites.Add(sprite);
            }

            if (sprites.Count == 0) Debug.LogWarning($"No level pictures {BuildingArt}Bld_{building}_Lv1.png yet.");
            return sprites.ToArray();
        }

        /// <summary>
        /// Where each building stands: the middle of its plot on the painted island (picture pixels) and the plot's width.
        /// Beach Bar on the upper beach, Hotel (Reception) on the hill to the left below it, Restaurant bottom left,
        /// Bungalows on the hilltop and the Pool bottom right; the last two show as construction sites until they unlock
        /// (S9). The Hotel's and the Restaurant's names go beside them, over the sea, since another building stands
        /// right above each; the Beach Bar's seats sit a little to the right, off the Hotel's roof. The Pool is
        /// mirrored so its slide points into the island; the Restaurant stands up and left of its plot's middle so the
        /// tree below it stays in view.
        /// </summary>
        private static PlotLayout Plot(BuildingId building)
        {
            switch (building)
            {
                case BuildingId.Reception: return new PlotLayout(OnPicture(160f, 535f), 1.3f, nameBeside: true);
                case BuildingId.BeachBar: return new PlotLayout(OnPicture(250f, 425f), 1.5f, seatsShift: 0.6f);
                case BuildingId.Restaurant: return new PlotLayout(OnPicture(172f, 748f), 1.6f, nameBeside: true);
                case BuildingId.Pool: return new PlotLayout(OnPicture(556f, 748f), 1.4f, mirrored: true);
                case BuildingId.Bungalows: return new PlotLayout(OnPicture(507f, 282f), 1.25f);
                default: return new PlotLayout(OnPicture(360f, 620f), 1.4f);
            }
        }

        private static Vector3 BuildingPosition(BuildingId building) => Plot(building).Position;

        private readonly struct PlotLayout
        {
            public PlotLayout(Vector3 position, float width, bool nameBeside = false, bool mirrored = false, float seatsShift = 0f)
            {
                SeatsShift = seatsShift;
                Position = position;
                Width = width;
                NameBeside = nameBeside;
                Mirrored = mirrored;
            }

            public Vector3 Position { get; }
            public float Width { get; }
            public bool NameBeside { get; }

            /// <summary>How far right of the building's middle its seats and queue sit, to keep them off a building below.</summary>
            public float SeatsShift { get; }

            /// <summary>The pictures are drawn mirrored, so the building faces into the island instead of over its edge.</summary>
            public bool Mirrored { get; }
        }

        /// <summary>A need's icon for the side panels, named like <c>Icon_Need_Food.png</c> (see CONTRIBUTING asset naming).</summary>
        private static Sprite LoadNeedIcon(NeedId need)
        {
            string path = $"{NeedIcons}Icon_Need_{need}.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) Debug.LogWarning($"Missing sprite {path}");
            return sprite;
        }

        /// <summary>A sprite from an asset path, scaled to <paramref name="width"/> world units.</summary>
        private static SpriteRenderer Art(Transform parent, string name, string spritePath, Vector3 position, float width, int order)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            if (sprite != null)
            {
                float scale = width / sprite.bounds.size.x;
                go.transform.localScale = new Vector3(scale, scale, 1f);
            }
            else
            {
                Debug.LogWarning($"Missing sprite {spritePath}");
            }

            return renderer;
        }

        private static SpriteRenderer Shape(Transform parent, string name, Sprite sprite, Color color, Vector3 position, Vector2 size, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static SpriteRenderer Sliced(Transform parent, string name, Color color, Vector3 position, Vector2 size, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = GreyboxArtGenerator.Rounded;
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = size;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static TMP_Text Label(Transform parent, string name, string text, float fontSize, Color color, Vector3 position, Vector2 size, FontStyles style)
        {
            // TextMeshPro resets its own RectTransform when added, so position a plain parent instead.
            var anchor = new GameObject(name);
            anchor.transform.SetParent(parent, false);
            anchor.transform.localPosition = position;

            var go = new GameObject("Text");
            go.transform.SetParent(anchor.transform, false);
            var label = go.AddComponent<TextMeshPro>();
            label.rectTransform.sizeDelta = size;
            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.fontStyle = style;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.sortingOrder = 10;
            return label;
        }

        private static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        private static void SetReference(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetVector3(Object target, string field, Vector3 value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).vector3Value = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
