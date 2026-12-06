namespace ResortEmpire.Core
{
    /// <summary>Managers: what <see cref="ResortGame.HireManager"/> did, or why it didn't.</summary>
    public enum ManagerHireResult
    {
        /// <summary>The Manager works at the building now.</summary>
        Hired = 0,

        /// <summary>Managers are off in the config, or the building has no Manager title.</summary>
        NoManagerHere = 1,

        /// <summary>The building isn't on the island (not unlocked yet).</summary>
        BuildingNotOnIsland = 2,

        /// <summary>The building already has its Manager (one per building).</summary>
        AlreadyHired = 3,

        /// <summary>Not between waves: hiring happens only in AWAITING_WAVE.</summary>
        NotAllowedNow = 4,

        /// <summary>Everything else is ready, but the player has fewer Coins than <see cref="ManagerSettings.hireCost"/>.</summary>
        NotEnoughCoins = 5,
    }
}
