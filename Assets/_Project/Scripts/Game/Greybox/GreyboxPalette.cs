using ResortEmpire.Core;
using UnityEngine;

namespace ResortEmpire.Game
{
    /// <summary>Placeholder colors shared by the greybox island and UI. Replaced in the art pass.</summary>
    public static class GreyboxPalette
    {
        public static readonly Color Sand = new Color(0.93f, 0.85f, 0.62f);
        public static readonly Color Grass = new Color(0.47f, 0.72f, 0.38f);

        public static readonly Color Ink = new Color(0.22f, 0.14f, 0.09f);
        public static readonly Color Paper = new Color(1f, 0.98f, 0.94f);
        public static readonly Color PanelBlue = new Color(0.86f, 0.95f, 1f);
        public static readonly Color Primary = new Color(0.98f, 0.47f, 0.17f);
        public static readonly Color Warning = new Color(0.90f, 0.25f, 0.22f);
        public static readonly Color Premium = new Color(1f, 0.90f, 0.62f);

        // Coins: the top-bar balance and the Coins a wave paid. A dark gold that reads on the paper pills (no doc colour yet).
        public static readonly Color Coins = new Color(0.76f, 0.50f, 0.02f);

        // Energy: the top-bar count, Speed Up on an overloaded building and the Energy a wave added (no doc colour yet).
        public static readonly Color Energy = new Color(0.16f, 0.52f, 0.95f);

        // Wave evaluation: earned and not-yet-earned rating stars on Wave Complete, plus the earned stars' outline.
        public static readonly Color StarEarned = new Color(1f, 0.78f, 0.16f);
        public static readonly Color StarEarnedOutline = new Color(0.86f, 0.52f, 0.06f);
        public static readonly Color StarEmpty = new Color(0.74f, 0.80f, 0.86f);

        public static readonly Color WorkerOn = new Color(0.18f, 0.70f, 0.38f);
        public static readonly Color WorkerOff = new Color(0.62f, 0.62f, 0.62f);
        public static readonly Color Guest = new Color(0.25f, 0.20f, 0.45f);
        public static readonly Color SeatFree = new Color(1f, 1f, 1f, 0.85f);

        // Area unlock (S9): the plate of a building the player can unlock but hasn't yet.
        public static readonly Color ConstructionSite = new Color(0.62f, 0.62f, 0.62f, 0.7f);

        // OUR-38 / OUR-39: building state glows (the Build doc names no colours; red = queue growing, green = catching up).
        public static readonly Color BottleneckGlow = new Color(0.90f, 0.25f, 0.22f, 0.55f);
        public static readonly Color RecoveringGlow = new Color(0.18f, 0.70f, 0.38f, 0.5f);

        // Needs panel icons, served counts and bars (Figma S2): green = all served or catching up, amber = guests still being served, red = queue growing.
        public static readonly Color NeedGood = new Color32(0x10, 0xB9, 0x81, 0xFF);
        public static readonly Color NeedInProgress = new Color32(0xF5, 0x9E, 0x0B, 0xFF);
        public static readonly Color NeedBottleneck = new Color32(0xEF, 0x44, 0x44, 0xFF);

        /// <summary>Wave Complete: Wave Satisfaction is green from 4 stars, amber below. Never red: no "you lost" tone (UI doc S4).</summary>
        public static Color ForRating(WaveRating rating) => rating >= WaveRating.FourStars ? NeedGood : NeedInProgress;

        public static Color ForBuilding(BuildingId building)
        {
            switch (building)
            {
                case BuildingId.Reception: return new Color(0.82f, 0.66f, 0.48f);
                case BuildingId.Restaurant: return new Color(0.95f, 0.62f, 0.36f);
                case BuildingId.BeachBar: return new Color(0.36f, 0.76f, 0.74f);
                case BuildingId.Pool: return new Color(0.42f, 0.66f, 0.95f);
                case BuildingId.Bungalows: return new Color(0.66f, 0.50f, 0.36f);
                default: return Color.white;
            }
        }
    }
}
