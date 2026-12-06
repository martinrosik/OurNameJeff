using System;
using UnityEngine;

namespace ResortEmpire.Core
{
    /// <summary>
    /// Energy (GDD §7.5, Build doc §4.6): an optional boost, never a gate. The player earns it by finishing a wave (and a
    /// VIP group, <see cref="VipSettings.energyGainPerRating"/>) and may spend it on <b>Speed Up</b>: an overloaded building
    /// serves faster for a while, once per building per wave. It never regenerates over time and the prototype has no cap.
    /// 5 stars must be reachable without spending any (HR2): Energy only changes service speed, never the rating rules.
    /// All numbers are TUNING.
    /// </summary>
    [Serializable]
    public sealed class EnergySettings
    {
        [Tooltip("Energy at the start of a new game. Not in the Build doc (Energy comes from finished waves): 0, TUNING.")]
        [Min(0)] public int startingEnergy = 0;

        [Tooltip("Energy a finished wave adds, by its rating: 1, 2, 3, 4, 5 stars and Perfect. Build doc §4.6 drop [0, 1, 2, 3, 5]; Perfect pays like 5 stars. 0 or more, TUNING.")]
        public int[] gainPerRating = { 0, 1, 2, 3, 5, 5 };

        [Tooltip("Speed Up: Energy it costs (Build doc §4.6: 3, e.g.).")]
        [Min(1)] public int speedUpCost = 3;

        [Tooltip("Speed Up: share of the service time it takes away while it runs (Build doc energy_speed_reduction_pct: 0.50 = half the service time, so twice as fast). TUNING 0–0.9.")]
        [Range(0.05f, 0.9f)] public float speedUpReduction = 0.5f;

        [Tooltip("Speed Up: seconds of wave time it lasts (Build doc energy_speed_duration_s: 15 s, e.g.). It works in the arrivals and in the drain.")]
        [Min(1f)] public float speedUpDuration = 15f;

        /// <summary>How many times faster a building serves while a Speed Up runs (2 for a 0.5 reduction).</summary>
        public double SpeedUpFactor => 1.0 / (1.0 - Math.Min(0.9, Math.Max(0.0, speedUpReduction)));

        /// <summary>Energy a finished wave with <paramref name="rating"/> adds. Never negative.</summary>
        public int GetGain(WaveRating rating) => GetFromTable(gainPerRating, rating);

        /// <summary>The value for <paramref name="rating"/> in a 6-value table (1–5 stars, Perfect); 0 when missing or negative.</summary>
        internal static int GetFromTable(int[] table, WaveRating rating)
        {
            int index = (int)rating - 1;
            if (table == null || index < 0 || index >= table.Length) return 0;
            return Math.Max(0, table[index]);
        }
    }
}
