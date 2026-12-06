using System;
using System.Collections.Generic;

namespace ResortEmpire.Core
{
    /// <summary>
    /// Checks a <see cref="GameConfig"/> for data that would break the game. When a ticket adds settings with
    /// hard rules from the Build doc (e.g. WR1, WR2), add their checks here too.
    /// </summary>
    public static class GameConfigValidator
    {
        public static List<string> Validate(GameConfig config)
        {
            var errors = new List<string>();
            if (config == null)
            {
                errors.Add("Config is missing.");
                return errors;
            }

            if (config.wave == null) errors.Add("Wave settings are missing.");
            else
            {
                if (config.wave.waveTimer < 1f) errors.Add($"Wave timer must be at least 1 s (is {config.wave.waveTimer}).");
                if (config.wave.suddenRushEnabled)
                {
                    if (config.wave.suddenRushTime >= config.wave.waveTimer) errors.Add($"Sudden rush: suddenRushTime ({config.wave.suddenRushTime}) must be before waveTimer ({config.wave.waveTimer}), inside the arrivals (Build doc §4.9).");
                    if (config.wave.suddenRushWave < 1) errors.Add($"Sudden rush: suddenRushWave must be at least 1 (is {config.wave.suddenRushWave}).");
                    if (config.wave.suddenRushChance < 0f || config.wave.suddenRushChance > 1f) errors.Add($"Sudden rush: suddenRushChance must be between 0 and 1 (is {config.wave.suddenRushChance}).");
                    if (config.wave.suddenRushUnits < 1) errors.Add($"Sudden rush: suddenRushUnits must be at least 1 (is {config.wave.suddenRushUnits}).");
                    if (config.wave.suddenRushDuration <= 0f) errors.Add($"Sudden rush: suddenRushDuration must be above 0 s (is {config.wave.suddenRushDuration}).");
                }

                if (config.wave.bottleneckThreshold < 1) errors.Add($"bottleneckThreshold must be at least 1 (is {config.wave.bottleneckThreshold}).");
                if (config.wave.bottleneckHysteresis <= 0f) errors.Add($"bottleneckHysteresis must be above 0 s (is {config.wave.bottleneckHysteresis}).");
                if (config.wave.serviceTime <= 0f) errors.Add($"Service time must be above 0 s (is {config.wave.serviceTime}).");
                if (config.wave.utilizationStaffed <= 0f) errors.Add($"utilizationStaffed must be above 0 (is {config.wave.utilizationStaffed}).");
                if (config.wave.utilizationEmpty <= 0f) errors.Add($"WR2: utilizationEmpty must be above 0 (is {config.wave.utilizationEmpty}), or an empty building never finishes.");
                if (config.wave.growthIfNotHarder < 0.01f) errors.Add($"growthIfNotHarder must be at least 0.01 (is {config.wave.growthIfNotHarder}), or a wave could be no harder than the one before it.");
            }

            ValidateSatisfaction(config.satisfaction, errors);
            ValidateCoins(config.coins, errors);
            ValidateResortValue(config.resortValue, errors);
            ValidateEnergy(config.energy, errors);
            ValidateVip(config, errors);
            if (config.breakdown == null) errors.Add("Wave Complete breakdown settings are missing.");
            if (config.managers == null) errors.Add("Manager settings are missing.");
            else if (config.managers.serviceMultiplier < 1f) errors.Add($"Managers: serviceMultiplier must be 1 or more (is {config.managers.serviceMultiplier}): a Manager never slows a building down.");
            if (config.managers != null && config.managers.hireCost < 0) errors.Add($"Managers: hireCost must be 0 (free) or more (is {config.managers.hireCost}).");
            ValidateNeeds(config, errors);
            ValidateBuildings(config, errors);

            if (config.waves == null || config.waves.Count == 0)
            {
                errors.Add("At least one wave is required.");
            }
            else if (config.waves.Contains(null))
            {
                errors.Add("Wave list contains an empty entry.");
            }

            return errors;
        }

        private static void ValidateSatisfaction(SatisfactionSettings satisfaction, List<string> errors)
        {
            if (satisfaction == null)
            {
                errors.Add("Satisfaction settings are missing.");
                return;
            }

            if (satisfaction.patienceFloorAfter <= satisfaction.patienceGrace)
            {
                errors.Add($"patienceFloorAfter ({satisfaction.patienceFloorAfter} s) must be longer than patienceGrace ({satisfaction.patienceGrace} s).");
            }

            if (satisfaction.oceanViewSatisfactionWeight <= 0f) errors.Add($"oceanViewSatisfactionWeight must be above 0 (is {satisfaction.oceanViewSatisfactionWeight}).");

            float[] thresholds = satisfaction.ratingThresholds;
            if (thresholds == null || thresholds.Length != 6)
            {
                errors.Add("ratingThresholds needs 6 values: 1, 2, 3, 4, 5 stars and Perfect.");
                return;
            }

            for (int i = 1; i < thresholds.Length; i++)
            {
                if (thresholds[i] <= thresholds[i - 1]) errors.Add($"ratingThresholds must grow: value {i + 1} ({thresholds[i]}) is not above value {i} ({thresholds[i - 1]}).");
            }

            if (thresholds[5] > 100f) errors.Add($"The Perfect threshold must be at most 100 % (is {thresholds[5]}).");

            // WR1: otherwise a player who does nothing during the wave still gets a decent rating.
            if (!(satisfaction.unitFloor < satisfaction.waveFloor && satisfaction.waveFloor < thresholds[2]))
            {
                errors.Add($"WR1: unitFloor ({satisfaction.unitFloor} %) < waveFloor ({satisfaction.waveFloor} %) < the 3-star threshold ({thresholds[2]} %) must hold.");
            }
        }

        private static void ValidateCoins(CoinsSettings coins, List<string> errors)
        {
            if (coins == null)
            {
                errors.Add("Coins settings are missing.");
                return;
            }

            if (coins.startingCoins < 0) errors.Add($"Coins: startingCoins must be 0 or more (is {coins.startingCoins}).");
            if (coins.coinsPerUnit < 1) errors.Add($"Coins: coinsPerUnit must be at least 1 (is {coins.coinsPerUnit}).");

            float[] multipliers = coins.ratingMultipliers;
            if (multipliers == null || multipliers.Length != 6)
            {
                errors.Add("Coins: ratingMultipliers needs 6 values: 1, 2, 3, 4, 5 stars and Perfect.");
                return;
            }

            for (int i = 0; i < multipliers.Length; i++)
            {
                // The worst result is 1 star and still pays some Coins (UI doc S4): never 0.
                if (multipliers[i] <= 0f) errors.Add($"Coins: ratingMultipliers value {i + 1} ({multipliers[i]}) must be above 0, every wave pays some Coins.");
                if (i > 0 && multipliers[i] < multipliers[i - 1]) errors.Add($"Coins: ratingMultipliers must not drop with a better rating: value {i + 1} ({multipliers[i]}) is below value {i} ({multipliers[i - 1]}).");
            }
        }

        private static void ValidateResortValue(ResortValueSettings resortValue, List<string> errors)
        {
            if (resortValue == null)
            {
                errors.Add("Resort Value settings are missing.");
                return;
            }

            if (resortValue.startingValue < 0) errors.Add($"Resort Value: startingValue must be 0 or more (is {resortValue.startingValue}).");

            int[] gains = resortValue.gainPerRating;
            if (gains == null || gains.Length != 6)
            {
                errors.Add("Resort Value: gainPerRating needs 6 values: 1, 2, 3, 4, 5 stars and Perfect.");
                return;
            }

            for (int i = 0; i < gains.Length; i++)
            {
                // Resort Value only grows (GDD §7.6): a weak wave adds 0, never takes any away.
                if (gains[i] < 0) errors.Add($"Resort Value: gainPerRating value {i + 1} ({gains[i]}) must be 0 or more, Resort Value never drops.");
                if (i > 0 && gains[i] < gains[i - 1]) errors.Add($"Resort Value: gainPerRating must not drop with a better rating: value {i + 1} ({gains[i]}) is below value {i} ({gains[i - 1]}).");
            }
        }

        private static void ValidateEnergy(EnergySettings energy, List<string> errors)
        {
            if (energy == null)
            {
                errors.Add("Energy settings are missing.");
                return;
            }

            if (energy.startingEnergy < 0) errors.Add($"Energy: startingEnergy must be 0 or more (is {energy.startingEnergy}).");
            if (energy.speedUpCost < 1) errors.Add($"Energy: speedUpCost must be at least 1 (is {energy.speedUpCost}).");
            if (energy.speedUpReduction <= 0f || energy.speedUpReduction > 0.9f) errors.Add($"Energy: speedUpReduction must be above 0 and at most 0.9 (is {energy.speedUpReduction}).");
            if (energy.speedUpDuration <= 0f) errors.Add($"Energy: speedUpDuration must be above 0 s (is {energy.speedUpDuration}).");
            ValidateEnergyTable("Energy: gainPerRating", energy.gainPerRating, errors);
        }

        /// <summary>A 6-value Energy reward table (1–5 stars, Perfect): never negative, never less for a better rating.</summary>
        private static void ValidateEnergyTable(string name, int[] gains, List<string> errors)
        {
            if (gains == null || gains.Length != 6)
            {
                errors.Add($"{name} needs 6 values: 1, 2, 3, 4, 5 stars and Perfect.");
                return;
            }

            for (int i = 0; i < gains.Length; i++)
            {
                if (gains[i] < 0) errors.Add($"{name} value {i + 1} ({gains[i]}) must be 0 or more.");
                if (i > 0 && gains[i] < gains[i - 1]) errors.Add($"{name} must not drop with a better rating: value {i + 1} ({gains[i]}) is below value {i} ({gains[i - 1]}).");
            }
        }

        private static void ValidateVip(GameConfig config, List<string> errors)
        {
            VipSettings vip = config.vip;
            if (vip == null)
            {
                errors.Add("VIP settings are missing.");
                return;
            }

            if (!vip.enabled) return;
            if (vip.firstWave < 1) errors.Add($"VIP: firstWave must be at least 1 (is {vip.firstWave}).");
            if (vip.wavesBetween < 0) errors.Add($"VIP: wavesBetween must be 0 or more (is {vip.wavesBetween}).");
            if (vip.chance < 0f || vip.chance > 1f) errors.Add($"VIP: chance must be between 0 and 1 (is {vip.chance}).");
            if (vip.groupSize < 1) errors.Add($"VIP: groupSize must be at least 1 (is {vip.groupSize}).");
            if (config.wave != null && vip.arrivalTime + vip.arrivalSpread >= config.wave.waveTimer) errors.Add($"VIP: the group must step off inside the arrivals: arrivalTime + arrivalSpread ({vip.arrivalTime + vip.arrivalSpread}) must be below waveTimer ({config.wave.waveTimer}).");
            if (config.wave != null && config.wave.suddenRushEnabled && vip.arrivalTime + vip.arrivalSpread >= config.wave.suddenRushTime) errors.Add($"VIP: the group must have stepped off before the Sudden rush: arrivalTime + arrivalSpread ({vip.arrivalTime + vip.arrivalSpread}) must be below suddenRushTime ({config.wave.suddenRushTime}).");
            if (vip.patienceFloorAfter <= vip.patienceGrace) errors.Add($"VIP: patienceFloorAfter ({vip.patienceFloorAfter}) must be above patienceGrace ({vip.patienceGrace}).");
            if (config.satisfaction != null && (vip.patienceGrace > config.satisfaction.patienceGrace || vip.patienceFloorAfter > config.satisfaction.patienceFloorAfter))
            {
                errors.Add("VIP: a VIP must be judged at least as strictly as an ordinary guest (patienceGrace and patienceFloorAfter no longer than the ordinary ones).");
            }

            ValidateEnergyTable("VIP: energyGainPerRating", vip.energyGainPerRating, errors);

            int[] gains = vip.resortValueGainPerRating;
            if (gains == null || gains.Length != 6)
            {
                errors.Add("VIP: resortValueGainPerRating needs 6 values: 1, 2, 3, 4, 5 stars and Perfect.");
                return;
            }

            for (int i = 0; i < gains.Length; i++)
            {
                if (gains[i] < 0) errors.Add($"VIP: resortValueGainPerRating value {i + 1} ({gains[i]}) must be 0 or more, Resort Value never drops.");
                if (i > 0 && gains[i] < gains[i - 1]) errors.Add($"VIP: resortValueGainPerRating must not drop with a better rating: value {i + 1} ({gains[i]}) is below value {i} ({gains[i - 1]}).");
            }
        }

        private static void ValidateNeeds(GameConfig config, List<string> errors)
        {
            foreach (NeedId need in Enum.GetValues(typeof(NeedId)))
            {
                int definitions = 0;
                foreach (NeedDefinition n in config.needs)
                {
                    if (n != null && n.need == need) definitions++;
                }

                if (definitions != 1) errors.Add($"Need {need} must be defined exactly once (found {definitions}).");

                int servingBuildings = 0;
                foreach (BuildingDefinition b in config.buildings)
                {
                    if (b != null && b.need == need) servingBuildings++;
                }

                if (servingBuildings > 1) errors.Add($"Need {need} is served by {servingBuildings} buildings; the prototype model allows one.");
            }
        }

        private static void ValidateBuildings(GameConfig config, List<string> errors)
        {
            var seen = new HashSet<BuildingId>();
            int startBuildings = 0;
            int staffed = 0;
            foreach (BuildingDefinition b in config.buildings)
            {
                if (b == null)
                {
                    errors.Add("Building list contains an empty entry.");
                    continue;
                }

                if (!seen.Add(b.building)) errors.Add($"Building {b.building} is defined twice.");
                if (b.levels == null || b.levels.Count == 0)
                {
                    errors.Add($"Building {b.building} has no levels (level 1 sets its capacity).");
                    continue;
                }

                for (int i = 0; i < b.levels.Count; i++)
                {
                    if (b.levels[i].seats < 1) errors.Add($"Building {b.building} level {i + 1} needs at least 1 seat.");
                    if (i > 0 && b.levels[i].seats < b.levels[i - 1].seats) errors.Add($"Building {b.building}: seats must not drop at level {i + 1}.");
                    if (b.levels[i].upgradeCost < 0) errors.Add($"Building {b.building} level {i + 1}: upgradeCost must not be negative.");
                }

                // Every building starts at level 1, so nobody ever pays for it: a cost there would only mislead.
                if (b.levels[0].upgradeCost != 0) errors.Add($"Building {b.building} level 1: upgradeCost must be 0, every building starts at level 1 (is {b.levels[0].upgradeCost}).");
                if (b.unlockCost < 0) errors.Add($"Building {b.building}: unlockCost must be 0 (free) or more (is {b.unlockCost}).");
                if (b.IsOnIslandAtStart && b.unlockCost != 0) errors.Add($"Building {b.building} is on the island from the start, so its unlockCost must be 0 (is {b.unlockCost}).");

                if (b.unlockAfterWave < 0) errors.Add($"Building {b.building}: unlockAfterWave must be 0 (on the island from the start) or more (is {b.unlockAfterWave}).");

                if (b.IsOnIslandAtStart)
                {
                    startBuildings++;
                    if (b.staffedAtStart) staffed++;
                    continue;
                }

                // Area unlock: offered once its wave is complete, so it must be a wave the player can still finish before the last one.
                int waveCount = config.waves?.Count ?? 0;
                if (b.unlockAfterWave >= waveCount)
                {
                    errors.Add($"Building {b.building}: unlockAfterWave {b.unlockAfterWave} is never reached before the last wave ({waveCount} waves).");
                }

                if (b.staffedAtStart)
                {
                    errors.Add($"Building {b.building} is unlocked later (after wave {b.unlockAfterWave}), so it can't start with a Worker: it brings its own when unlocked.");
                }
            }

            if (startBuildings == 0)
            {
                errors.Add("At least one building must be on the island from the start (unlockAfterWave 0).");
            }
            else if (staffed != startBuildings - 1)
            {
                errors.Add($"Workers must be one fewer than buildings at the start (buildings {startBuildings}, staffed {staffed}). The empty building is the player's allocation decision.");
            }
        }
    }
}
