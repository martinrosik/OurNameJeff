namespace ResortEmpire.Core
{
    /// <summary>Area unlock (S9): what <see cref="ResortGame.UnlockBuilding"/> did, or why it didn't.</summary>
    public enum UnlockResult
    {
        /// <summary>The building stands on the island now, with its own new Worker.</summary>
        Unlocked = 0,

        /// <summary>Not a building that is unlocked later (on the island from the start, or not in the config).</summary>
        NotUnlockable = 1,

        /// <summary>Already unlocked.</summary>
        AlreadyOnIsland = 2,

        /// <summary>The wave it waits for (<see cref="BuildingDefinition.unlockAfterWave"/>) isn't complete yet.</summary>
        NotReachedYet = 3,

        /// <summary>Not between waves (WR6): only in AWAITING_WAVE, before the next wave starts.</summary>
        NotAllowedNow = 4,

        /// <summary>Everything else is ready, but the player has fewer Coins than <see cref="BuildingDefinition.unlockCost"/>.</summary>
        NotEnoughCoins = 5,
    }
}
