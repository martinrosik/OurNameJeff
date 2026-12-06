namespace ResortEmpire.Core
{
    /// <summary>
    /// A building's live state. Read it from views; change it only through <see cref="ResortGame"/>.
    /// </summary>
    public sealed class BuildingRuntime
    {
        internal BuildingRuntime(BuildingDefinition definition)
        {
            Definition = definition;
            Level = 1;
            HasWorker = definition.staffedAtStart;
        }

        public BuildingDefinition Definition { get; }
        public BuildingId Id => Definition.building;
        public NeedId Need => Definition.need;

        /// <summary>1-based level. OUR-53: <see cref="ResortGame.UpgradeBuilding"/> raises it between waves.</summary>
        public int Level { get; internal set; }

        /// <summary>
        /// Whether a Worker stands here (OUR-48 shows it). Set from the config at the start, changed by
        /// <see cref="ResortGame.MoveWorker"/> (OUR-45).
        /// </summary>
        public bool HasWorker { get; internal set; }

        /// <summary>Managers: a Manager works here (hired with <see cref="ResortGame.HireManager"/>); the building serves faster.</summary>
        public bool HasManager { get; internal set; }

        /// <summary>Managers: the title of this building's Manager ("Chef"), or empty when it has none to offer.</summary>
        public string ManagerTitle => Definition.managerTitle ?? string.Empty;

        /// <summary>Capacity: guests served at the same time (OUR-50 shows it as seat squares).</summary>
        public int Seats => Definition.GetLevel(Level).seats;

        /// <summary>OUR-51 / OUR-52: whether the config has a higher level, so an upgrade can still add seats.</summary>
        public bool HasNextLevel => Level < Definition.levels.Count;

        /// <summary>OUR-52: seats after the next upgrade (S5 before/after); the current seats when there is no higher level.</summary>
        public int NextLevelSeats => Definition.GetLevel(Level + 1).seats;

        /// <summary>OUR-53: Coins the next upgrade costs (shown, not charged until Coins exist); 0 when there is no higher level.</summary>
        public int NextLevelCost => HasNextLevel ? Definition.GetLevel(Level + 1).upgradeCost : 0;
    }
}
