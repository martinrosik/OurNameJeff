using System;
using UnityEngine;

namespace ResortEmpire.Core
{
    /// <summary>
    /// VIP guests (OUR-8, first step OUR-10 / OUR-15): now and then, before a wave, a group of VIP guests asks to join
    /// it. The player accepts or declines with no penalty. An accepted group arrives during that wave, on top of its
    /// ordinary guests, whose demand stays the same. VIPs have higher demands (each wants every need on the island), are
    /// rated more strictly (shorter patience, in Wave Satisfaction too) and the group pays its own, higher reward
    /// (Resort Value and Energy by the group's rating) on top of the wave's. Placeholder numbers, TUNING.
    /// </summary>
    [Serializable]
    public sealed class VipSettings
    {
        [Tooltip("VIP guests on or off. Off in the tutorial's practice wave.")]
        public bool enabled = true;

        [Tooltip("The first VIP group asks to join this wave (1-based). Never earlier.")]
        [Min(1)] public int firstWave = 2;

        [Tooltip("VIPs only come now and then: after an offer, at least this many ordinary waves pass without one.")]
        [Min(0)] public int wavesBetween = 2;

        [Tooltip("Chance (0–1) of an offer before a later wave, once wavesBetween waves have passed since the last one.")]
        [Range(0f, 1f)] public float chance = 0.3f;

        [Tooltip("VIP guests in a group. Each one wants every need on the island.")]
        [Min(1)] public int groupSize = 4;

        [Tooltip("Wave time in seconds the first VIP steps off the boat. Keep it before the Sudden rush (suddenRushTime).")]
        [Min(0f)] public float arrivalTime = 20f;

        [Tooltip("Seconds over which the whole VIP group steps off, from arrivalTime (VIP i at arrivalTime + i x spread / groupSize).")]
        [Min(0f)] public float arrivalSpread = 8f;

        [Tooltip("VIP patience: a visit delayed up to this many seconds counts 100 % (ordinary guests: patienceGrace).")]
        [Min(0f)] public float patienceGrace = 4f;

        [Tooltip("VIP patience: from this many seconds of delay a visit counts only unitFloor (ordinary guests: patienceFloorAfter).")]
        [Min(0f)] public float patienceFloorAfter = 15f;

        [Tooltip("Resort Value a VIP group adds on top of the wave, by the group's own rating: 1, 2, 3, 4, 5 stars and Perfect. 0 or more, never negative. Higher than an ordinary wave's gainPerRating.")]
        public int[] resortValueGainPerRating = { 0, 0, 100, 200, 300, 400 };

        [Tooltip("Energy a VIP group adds on top of the wave, by the group's own rating: 1, 2, 3, 4, 5 stars and Perfect (GDD §7.5: Energy comes from finished waves and VIPs). 0 or more. Higher than an ordinary wave's (EnergySettings.gainPerRating). Placeholder numbers, TUNING.")]
        public int[] energyGainPerRating = { 0, 2, 3, 5, 7, 8 };

        /// <summary>
        /// The satisfaction rules a VIP's visit is judged by: <paramref name="basis"/> with the VIP's shorter patience.
        /// Floors and rating thresholds stay the same.
        /// </summary>
        public SatisfactionSettings GetPatience(SatisfactionSettings basis) =>
            new SatisfactionSettings
            {
                patienceGrace = patienceGrace,
                patienceFloorAfter = patienceFloorAfter,
                unitFloor = basis.unitFloor,
                waveFloor = basis.waveFloor,
                ratingThresholds = basis.ratingThresholds,
                oceanViewSatisfactionWeight = basis.oceanViewSatisfactionWeight,
            };

        /// <summary>Energy a VIP group with <paramref name="rating"/> adds. Never negative.</summary>
        public int GetEnergyGain(WaveRating rating) => EnergySettings.GetFromTable(energyGainPerRating, rating);

        /// <summary>Resort Value a VIP group with <paramref name="rating"/> adds. Never negative.</summary>
        public int GetGain(WaveRating rating)
        {
            int index = (int)rating - 1;
            if (resortValueGainPerRating == null || index < 0 || index >= resortValueGainPerRating.Length) return 0;
            return Math.Max(0, resortValueGainPerRating[index]);
        }
    }
}
