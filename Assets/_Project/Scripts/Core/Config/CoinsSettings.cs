using System;
using UnityEngine;

namespace ResortEmpire.Core
{
    /// <summary>
    /// Coins (GDD §9, Build doc §4.8 "Príjem z vlny"): the currency the player spends on upgrades and area unlocks.
    /// A wave pays <c>units served × coinsPerUnit × the multiplier of its rating</c>, so the pay grows with the size of the
    /// wave by itself and skill only comes in through the rating. Every unit is always served (WR4), so playing worse or
    /// longer never pays more. Even a 1-star wave pays some Coins. Nothing ticks over time (no passive income).
    /// All numbers are TUNING in the config asset.
    /// </summary>
    [Serializable]
    public sealed class CoinsSettings
    {
        [Tooltip("Coins at the start of a new game. Not in the Build doc (Coins come from finished waves): 0, TUNING.")]
        [Min(0)] public int startingCoins = 0;

        [Tooltip("coins_per_unit: Coins per need unit served (Build doc §4.8: 16, e.g., range 5–40). Worked back from the upgrade and unlock prices: change those and this together.")]
        [Min(1)] public int coinsPerUnit = 16;

        [Tooltip("coins_rating_mult: multiplier by the wave's rating: 1, 2, 3, 4, 5 stars and Perfect (Build doc §4.8: 0.4 / 0.6 / 0.8 / 1.0 / 1.2 / 1.3, TUNING). Above 0, never less for a better rating.")]
        public float[] ratingMultipliers = { 0.4f, 0.6f, 0.8f, 1.0f, 1.2f, 1.3f };

        /// <summary>The multiplier for <paramref name="rating"/>; 0 when the table is missing or too short.</summary>
        public double GetMultiplier(WaveRating rating)
        {
            int index = (int)rating - 1;
            if (ratingMultipliers == null || index < 0 || index >= ratingMultipliers.Length) return 0;
            return Math.Max(0f, ratingMultipliers[index]);
        }

        /// <summary>
        /// Coins a wave pays: units served × <see cref="coinsPerUnit"/> × the rating's multiplier, rounded to whole Coins
        /// (halves round up). Never negative.
        /// </summary>
        public int GetGain(int unitsServed, WaveRating rating)
        {
            if (unitsServed <= 0) return 0;

            // The multipliers are floats: 0.6f is 0.6000000238 as a double. Round them to 4 decimals first, so a whole
            // amount like 12 × 16 × 0.6 = 115.2 doesn't drift (docs/tasks "Float config vs double math").
            double multiplier = Math.Round(GetMultiplier(rating), 4);
            double coins = unitsServed * (double)Math.Max(0, coinsPerUnit) * multiplier;
            return (int)Math.Round(coins, MidpointRounding.AwayFromZero);
        }
    }
}
