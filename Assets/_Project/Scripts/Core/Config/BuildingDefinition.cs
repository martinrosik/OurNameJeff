using System;
using System.Collections.Generic;
using UnityEngine;

namespace ResortEmpire.Core
{
    /// <summary>
    /// One building on the island: the need it serves, whether a Worker stands there at the start, and its
    /// capacity per level (Build doc §4.5, §4.8). The prototype starts with Reception, Restaurant and Beach Bar.
    /// </summary>
    [Serializable]
    public sealed class BuildingDefinition
    {
        public BuildingId building;

        [Tooltip("In-game name, English (e.g. \"Beach Bar\").")]
        public string displayName;

        [Tooltip("The need this building serves.")]
        public NeedId need;

        [Tooltip("Starts with a Worker. Workers are always one fewer than buildings in the prototype. A building that is unlocked later must leave it off: it brings its own Worker.")]
        public bool staffedAtStart;

        [Tooltip("Area unlock (S9): 0 = on the island from the start. N = the player can unlock it once wave N is complete (Build doc §4.8: Pool after wave 3, Bungalows after wave 6). It comes with one Worker. Free for now: the Coins cost comes with Coins.")]
        [Min(0)] public int unlockAfterWave;

        [Tooltip("Managers: the title of this building's Manager, English (e.g. \"Chef\"). Empty: the building never offers one.")]
        public string managerTitle;

        /// <summary>Area unlock: on the island from the start (not unlocked later).</summary>
        public bool IsOnIslandAtStart => unlockAfterWave <= 0;

        [Tooltip("Level 1 first. capacity = guests served AT THE SAME TIME. Prototype: 3 → 5 → 7 seats, upgraded between waves (OUR-53).")]
        public List<BuildingLevel> levels = new List<BuildingLevel>();

        /// <summary>Level data, 1-based (level 1 = <c>levels[0]</c>).</summary>
        public BuildingLevel GetLevel(int level) => levels[Mathf.Clamp(level, 1, levels.Count) - 1];
    }

    [Serializable]
    public sealed class BuildingLevel
    {
        [Tooltip("capacity: guests served at the same time (not per second). Shown as seat squares on the building.")]
        [Min(1)] public int seats = 3;

        [Tooltip("OUR-53: Coins an upgrade to this level costs (Build doc §4.8: level 2 500, level 3 1,200; level 1 is 0). Shown on the upgrade card but not charged until Coins exist (OUR-19).")]
        [Min(0)] public int upgradeCost;
    }
}
