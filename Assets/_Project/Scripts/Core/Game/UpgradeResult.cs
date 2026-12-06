namespace ResortEmpire.Core
{
    /// <summary>OUR-53: what <see cref="ResortGame.UpgradeBuilding"/> did, or why it didn't.</summary>
    public enum UpgradeResult
    {
        /// <summary>The building is one level higher and has more seats now.</summary>
        Upgraded = 0,

        /// <summary>The building isn't on the island (not unlocked yet, or not in the config).</summary>
        NotOnIsland = 1,

        /// <summary>The building is at its last level in the config: no more seats to add.</summary>
        MaxLevel = 2,

        /// <summary>Not between waves (WR6): only in AWAITING_WAVE, before the next wave starts.</summary>
        NotAllowedNow = 3,
    }
}
