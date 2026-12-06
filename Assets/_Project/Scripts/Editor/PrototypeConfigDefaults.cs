using System.Collections.Generic;
using ResortEmpire.Core;
using UnityEngine;

namespace ResortEmpire.Editor
{
    /// <summary>
    /// The Build doc's prototype starting content (§4.5, §4.8, as of 2026-09-29), used to create
    /// <c>Assets/_Project/Data/Config_Prototype.asset</c> and as a fixed baseline in tests.
    /// Tune the asset, not this file. All numbers are "e.g."/TUNING in the doc.
    /// </summary>
    public static class PrototypeConfigDefaults
    {
        public const string AssetPath = "Assets/_Project/Data/Config_Prototype.asset";

        /// <summary>A new, unsaved config with the Build doc values. Destroy it if you don't save it.</summary>
        public static GameConfig Create()
        {
            var config = ScriptableObject.CreateInstance<GameConfig>();
            config.name = "Config_Prototype";
            config.wave = new WaveSettings
            {
                incomingDuration = 3f,
                waveTimer = 90f, // OUR-34: arrival phase (Build doc §4.8 wave_timer)
                bottleneckThreshold = 4, // OUR-38: Build doc §4.8 bottleneck_threshold
                bottleneckHysteresis = 3f, // OUR-38 / OUR-39: Build doc §4.8 bottleneck_hysteresis_s
                suddenRushEnabled = true, // Sudden rush, Build doc §4.6
                suddenRushWave = 2, // Build doc §4.8 rush_wave
                suddenRushChance = 0.5f, // not in the Build doc: later waves may have one too
                suddenRushTime = 45f, // Build doc §4.8 rush_time_s
                suddenRushUnits = 6, // Build doc §4.8 rush_units
                suddenRushDuration = 10f, // Build doc §4.8 rush_duration_s
                serviceTime = 12f, // OUR-46: Build doc §4.8 service_time, 12 s per guest per seat (design-conflicts row 10)
                utilizationStaffed = 1f, // OUR-46
                utilizationEmpty = 0.33f, // OUR-47: 12 s ÷ 0.33 ≈ 36 s per guest without a Worker
                growthIfNotHarder = 0.125f, // Wave difficulty: waves 4 and 7 grow 12.5 % over the wave before them (not in the Build doc, TUNING)
            };

            // Wave evaluation: Build doc §4.4 / §4.8 (patience_grace, patience_floor_after, unit_floor, wave_floor,
            // rating_thresholds, ocean_view_satisfaction_weight).
            config.satisfaction = new SatisfactionSettings
            {
                patienceGrace = 10f,
                patienceFloorAfter = 30f,
                unitFloor = 25f,
                waveFloor = 40f,
                ratingThresholds = new[] { 40f, 55f, 70f, 80f, 90f, 100f },
                oceanViewSatisfactionWeight = 1.5f,
            };

            // Coins: Build doc §4.8 "Príjem z vlny": units served × coins_per_unit 16 × coins_rating_mult (1★ 0.4 · 2★ 0.6 ·
            // 3★ 0.8 · 4★ 1.0 · 5★ 1.2 · Perfect 1.3). Starting Coins aren't in the Build doc: 0.
            config.coins = new CoinsSettings
            {
                startingCoins = 0,
                coinsPerUnit = 16,
                ratingMultipliers = new[] { 0.4f, 0.6f, 0.8f, 1.0f, 1.2f, 1.3f },
            };

            // Resort Value: grows after each wave by its rating, never drops (GDD §7.6). Not in the Build doc: placeholder
            // amounts, TUNING. 1 and 2 stars add 0.
            config.resortValue = new ResortValueSettings
            {
                startingValue = 0,
                gainPerRating = new[] { 0, 0, 50, 100, 150, 200 },
            };

            // Energy: an optional boost, never a gate (GDD §7.5, Build doc §4.6). Drop by rating [0, 1, 2, 3, 5] (Perfect
            // pays like 5 stars), Speed Up ⚡3 halves the service time for 15 s, once per building per wave. No cap, no
            // regeneration. Starting Energy isn't in the Build doc: 0.
            config.energy = new EnergySettings
            {
                startingEnergy = 0,
                gainPerRating = new[] { 0, 1, 2, 3, 5, 5 },
                speedUpCost = 3,
                speedUpReduction = 0.5f,
                speedUpDuration = 15f,
            };

            // VIP guests: now and then a VIP group asks to join a wave, on top of its ordinary guests. Higher demands (every
            // need on the island), stricter rating, higher reward. Not in the Build doc numbers yet: placeholders, TUNING.
            config.vip = new VipSettings
            {
                enabled = true,
                firstWave = 2,
                wavesBetween = 2,
                chance = 0.3f,
                groupSize = 4,
                arrivalTime = 20f,
                arrivalSpread = 8f,
                patienceGrace = 4f,
                patienceFloorAfter = 15f,
                resortValueGainPerRating = new[] { 0, 0, 100, 200, 300, 400 },
                energyGainPerRating = new[] { 0, 2, 3, 5, 7, 8 }, // [MVP] Energy for serving VIPs, more than a wave
            };

            // Wave Complete breakdown (UI doc S4, AC6). Not in the Build doc: placeholders, TUNING.
            config.breakdown = new WaveBreakdownSettings
            {
                wentGreatSatisfaction = 80f,
                noWorkerShare = 0.5f,
            };

            // Managers (GDD §7.2, Build doc §5): one named specialist per building, manager_multiplier ×1.2 (e.g., range
            // 1.0–1.4, TUNING), hired once for 800 Coins (Build doc §5.3.2, e.g.).
            config.managers = new ManagerSettings
            {
                enabled = true,
                serviceMultiplier = 1.2f,
                hireCost = 800,
            };

            config.needs = new List<NeedDefinition>
            {
                Need(NeedId.Rooms, "Rooms"),
                Need(NeedId.Drinks, "Drinks"),
                Need(NeedId.Food, "Food"),
                Need(NeedId.Relax, "Relax"),
                Need(NeedId.OceanView, "Ocean View"),
            };

            // OUR-31: the island starts with 3 buildings and 2 Workers. The Restaurant starts empty
            // (wave 1 has the least Food). Area unlocks (S9, Build doc §4.8): Pool after wave 3 for 1,200 Coins, Bungalows
            // after wave 6 for 2,500 Coins (unlock_cost, e.g.), each with its own Worker.
            config.buildings = new List<BuildingDefinition>
            {
                Building(BuildingId.Reception, "Reception", NeedId.Rooms, "Receptionist", staffed: true),
                Building(BuildingId.Restaurant, "Restaurant", NeedId.Food, "Chef", staffed: false),
                Building(BuildingId.BeachBar, "Beach Bar", NeedId.Drinks, "Bartender", staffed: true),
                Building(BuildingId.Pool, "Pool", NeedId.Relax, "Lifeguard", staffed: false, unlockAfterWave: 3, unlockCost: 1200),
                Building(BuildingId.Bungalows, "Bungalows", NeedId.OceanView, "Bellhop", staffed: false, unlockAfterWave: 6, unlockCost: 2500),
            };

            // OUR-33 shows these before each wave. Relax and Ocean View are skipped until their buildings are unlocked (WR9).
            config.waves = new List<WaveDefinition>
            {
                Wave(12, 8, 8, 6, 0, 0, "No bottleneck; the player learns to read the panel."),
                Wave(18, 12, 16, 10, 0, 0, "First bottleneck: everything above ~7, the empty building falls behind. Sudden rush at ~45 s."),
                Wave(24, 16, 18, 14, 0, 0, "Pressure on two needs, then Pool unlocks."),
                Wave(26, 16, 18, 14, 8, 0, "Relax debut (soft); other needs hold."),
                Wave(34, 20, 22, 18, 16, 0, "First 4-need bottleneck."),
                Wave(40, 25, 28, 22, 20, 0, "Peak before the unlock, then Bungalows unlock."),
                Wave(42, 25, 28, 22, 20, 10, "Ocean View debut (soft, low volume, higher weight); other needs hold."),
                Wave(52, 31, 35, 28, 25, 16, "Full lineup, prototype finale."),
            };

            return config;
        }

        private static NeedDefinition Need(NeedId id, string name) =>
            new NeedDefinition { need = id, displayName = name };

        // OUR-50: capacity per level, seats 3 → 5 → 7. Upgrades (Build doc §4.8 upgrade_cost, e.g.): level 2 for 500 Coins,
        // level 3 for 1,200, bought in the Shop or from the upgrade suggestion between waves.
        private static BuildingDefinition Building(BuildingId id, string name, NeedId need, string managerTitle, bool staffed, int unlockAfterWave = 0, int unlockCost = 0) =>
            new BuildingDefinition
            {
                building = id,
                displayName = name,
                need = need,
                managerTitle = managerTitle,
                staffedAtStart = staffed,
                unlockAfterWave = unlockAfterWave,
                unlockCost = unlockCost,
                levels = new List<BuildingLevel>
                {
                    new BuildingLevel { seats = 3 },
                    new BuildingLevel { seats = 5, upgradeCost = 500 },
                    new BuildingLevel { seats = 7, upgradeCost = 1200 },
                },
            };

        private static WaveDefinition Wave(int guests, int rooms, int drinks, int food, int relax, int oceanView, string beat) =>
            new WaveDefinition
            {
                guests = guests,
                rooms = rooms,
                drinks = drinks,
                food = food,
                relax = relax,
                oceanView = oceanView,
                intendedBeat = beat,
            };
    }
}
