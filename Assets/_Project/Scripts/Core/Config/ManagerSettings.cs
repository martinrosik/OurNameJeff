using System;
using UnityEngine;

namespace ResortEmpire.Core
{
    /// <summary>
    /// Managers (GDD §7.2, Build doc §5, UI doc S5): a named specialist on one building (Chef, Bartender, ...), at most one
    /// per building. A Manager multiplies the building's service speed (Build doc manager_multiplier, e.g. ×1.2), with or
    /// without a Worker. Never a requirement: every building works without one. Hired between waves only, for Coins
    /// (Build doc §5.3.2: e.g. 800, once). All numbers are TUNING.
    /// </summary>
    [Serializable]
    public sealed class ManagerSettings
    {
        [Tooltip("Managers can be hired. Off: the buildings never offer one.")]
        public bool enabled = true;

        [Tooltip("How many times faster a building with a Manager serves (Build doc manager_multiplier: ×1.2 e.g., range 1.0–1.4). It stacks with the Worker and with Speed Up.")]
        [Range(1f, 2f)] public float serviceMultiplier = 1.2f;

        [Tooltip("Coins one Manager costs, paid once (Build doc §5.3.2, UI doc S5 \"Hire Bartender — 800 Coins\", e.g.). 0 = free.")]
        [Min(0)] public int hireCost = 800;
    }
}
