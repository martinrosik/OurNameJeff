using System.Collections.Generic;
using UnityEngine;

namespace ResortEmpire.Core
{
    /// <summary>
    /// Every tunable game rule in one asset (<c>Assets/_Project/Data/Config_Prototype.asset</c>).
    /// Code never hard-codes these numbers. Treat it as read-only at runtime.
    /// New tickets add their settings here (see docs/tasks).
    /// </summary>
    [CreateAssetMenu(fileName = "Config_Prototype", menuName = "Resort Empire/Game Config", order = 0)]
    public sealed class GameConfig : ScriptableObject
    {
        public WaveSettings wave = new WaveSettings();

        [Tooltip("Wave Satisfaction and the star rating on Wave Complete (Build doc §4.4).")]
        public SatisfactionSettings satisfaction = new SatisfactionSettings();

        [Tooltip("Coins: what a finished wave pays (units served × Coins per unit × the rating's multiplier, Build doc §4.8). Spent on upgrades and area unlocks.")]
        public CoinsSettings coins = new CoinsSettings();

        [Tooltip("Resort Value: the status number that grows after each wave by its rating and never drops (GDD §7.6).")]
        public ResortValueSettings resortValue = new ResortValueSettings();

        [Tooltip("Energy: earned from finished waves, spent on Speed Up at an overloaded building. An optional boost, never a gate (GDD §7.5, Build doc §4.6).")]
        public EnergySettings energy = new EnergySettings();

        [Tooltip("Wave Complete breakdown: which needs went great and what the others need (UI doc S4, AC6).")]
        public WaveBreakdownSettings breakdown = new WaveBreakdownSettings();

        [Tooltip("VIP guests: higher demands, stricter rating, higher reward.")]
        public VipSettings vip = new VipSettings();

        [Tooltip("Managers: a named specialist per building that makes it serve faster (GDD §7.2, Build doc manager_multiplier).")]
        public ManagerSettings managers = new ManagerSettings();

        [Tooltip("One entry per need.")]
        public List<NeedDefinition> needs = new List<NeedDefinition>();

        [Tooltip("Every building of the island, also the ones unlocked later (unlockAfterWave above 0). Each serves exactly one need.")]
        public List<BuildingDefinition> buildings = new List<BuildingDefinition>();

        [Tooltip("Scripted waves in order (prototype: 8).")]
        public List<WaveDefinition> waves = new List<WaveDefinition>();

        public NeedDefinition GetNeed(NeedId id)
        {
            foreach (NeedDefinition need in needs)
            {
                if (need != null && need.need == id) return need;
            }

            return null;
        }

        public BuildingDefinition GetBuilding(BuildingId id)
        {
            foreach (BuildingDefinition building in buildings)
            {
                if (building != null && building.building == id) return building;
            }

            return null;
        }

        public BuildingDefinition GetBuildingForNeed(NeedId need)
        {
            foreach (BuildingDefinition building in buildings)
            {
                if (building != null && building.need == need) return building;
            }

            return null;
        }
    }
}
