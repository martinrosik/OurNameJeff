namespace ResortEmpire.Core
{
    /// <summary>Energy: what <see cref="ResortGame.SpeedUp"/> did.</summary>
    public enum SpeedUpResult
    {
        /// <summary>The Speed Up started: the Energy is spent and the building serves faster at once.</summary>
        Started = 0,

        /// <summary>Only while the wave runs (WAVE_ACTIVE, arrivals and drain).</summary>
        NotAllowedNow = 1,

        /// <summary>The building isn't on the island, or its need isn't in this wave.</summary>
        BuildingNotOnIsland = 2,

        /// <summary>This building already had its one Speed Up in this wave.</summary>
        AlreadyUsed = 3,

        /// <summary>The building isn't overloaded (its queue isn't over the bottleneck threshold).</summary>
        NotOverloaded = 4,

        /// <summary>Not enough Energy. Nothing else changes: the building keeps serving (HR1).</summary>
        NotEnoughEnergy = 5,
    }
}
