namespace ResortEmpire.Core
{
    /// <summary>Building upgrades (UI doc S5, Build doc §4.8): what <see cref="ResortGame.UpgradeBuilding"/> did, or why it didn't.</summary>
    public enum UpgradeResult
    {
        /// <summary>The building is one level higher now, with more seats, and the Coins are spent.</summary>
        Upgraded = 0,

        /// <summary>The building isn't on the island (not unlocked yet, or not in the config).</summary>
        BuildingNotOnIsland = 1,

        /// <summary>The building is at its top level already (level 3 in the prototype: 7 seats).</summary>
        MaxLevel = 2,

        /// <summary>Not between waves (WR6): upgrades happen only in AWAITING_WAVE, never during a wave.</summary>
        NotAllowedNow = 3,

        /// <summary>Everything else is ready, but the player has fewer Coins than the next level's cost.</summary>
        NotEnoughCoins = 4,
    }
}
