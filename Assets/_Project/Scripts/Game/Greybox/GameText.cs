using System;
using System.Collections.Generic;
using ResortEmpire.Core;
using UnityEngine;

namespace ResortEmpire.Game
{
    /// <summary>
    /// In-game strings for the greybox (English, as the UI doc requires). Kept in one place so the
    /// Localization pass can replace them later. Add new screens' strings here.
    /// It lives in the Game layer, next to <see cref="GreyboxPalette"/>, so the island's labels and the UI screens share it.
    /// </summary>
    public static class GameText
    {
        public static string Need(ResortGame game, NeedId need) =>
            game.Config.GetNeed(need)?.displayName ?? need.ToString();

        public static string Building(ResortGame game, BuildingId building) =>
            game.Config.GetBuilding(building)?.displayName ?? building.ToString();

        /// <summary>The name of the building that serves <paramref name="need"/>, or the need's name when no building does.</summary>
        private static string BuildingForNeed(ResortGame game, NeedId need) =>
            game.Config.GetBuildingForNeed(need) is BuildingDefinition building ? Building(game, building.building) : Need(game, need);

        /// <summary>OUR-38: "! Beach Bar queue growing".</summary>
        public static string QueueGrowing(ResortGame game, BuildingId building) => $"! {Building(game, building)} queue growing";

        /// <summary>OUR-38: a guest's feedback on a bottleneck, e.g. "Drinks takes a bit too long."</summary>
        public static string GuestComplaint(ResortGame game, NeedId need) => $"\"{Need(game, need)} takes a bit too long.\"";

        /// <summary>Live satisfaction bar on the Wave Needs Panel (Figma S2).</summary>
        public const string SatisfactionLabel = "SATISFACTION";

        /// <summary>Live satisfaction bar: the comment before any guest has walked out of a building.</summary>
        public const string NoGuestFeedbackYet = "Guests are on their way.";

        /// <summary>Live satisfaction bar: "86%" (rounded down, like Wave Complete), or "-" before the first guest.</summary>
        public static string LiveSatisfaction(double? satisfaction) =>
            satisfaction.HasValue ? $"{(int)Math.Floor(satisfaction.Value + 1e-6)}%" : "-";

        // {0} is the building's name. Short enough for one line on the side panel.
        private static readonly string[] HappyComments =
        {
            "No waiting at the {0}. Lovely!",
            "The {0} was quick, thanks!",
            "Great service, thank you!",
        };

        private static readonly string[] NeutralComments =
        {
            "The {0} was okay, a bit slow.",
            "Not bad, but I waited a while.",
            "Fine. Could be quicker.",
        };

        private static readonly string[] UnhappyComments =
        {
            "Way too long at the {0}!",
            "I waited ages. Not happy!",
            "The {0} took forever. Ugh.",
        };

        /// <summary>
        /// Live satisfaction bar: what a guest says as it walks out of a building, from its mood (the same one as its
        /// bubble): glad when it was served quickly, annoyed when it waited long or the service was slow. <paramref name="number"/> picks one of
        /// a few lines, so guests in a row don't all say the same.
        /// </summary>
        public static string GuestFeedback(ResortGame game, NeedId need, GuestMood mood, int number)
        {
            string[] lines;
            switch (mood)
            {
                case GuestMood.Happy: lines = HappyComments; break;
                case GuestMood.Neutral: lines = NeutralComments; break;
                default: lines = UnhappyComments; break;
            }

            string line = lines[(number % lines.Length + lines.Length) % lines.Length];
            return $"\"{string.Format(line, BuildingForNeed(game, need))}\"";
        }

        /// <summary>Sudden rush (Build doc §4.6): "Sudden rush at Beach Bar!".</summary>
        public static string SuddenRushTitle(ResortGame game, BuildingId building) => $"Sudden rush at {Building(game, building)}!";

        /// <summary>Sudden rush: "+6 guests want Drinks, and the Beach Bar has no Worker."</summary>
        public static string SuddenRushDetail(ResortGame game, SuddenRush rush) =>
            $"+{rush.Units} guests want {Need(game, rush.Need)}, and the {Building(game, rush.Building)} has no Worker.";

        /// <summary>Sudden rush: the main choice, a Worker move (Build doc §4.6 "Move Worker here").</summary>
        public const string SuddenRushMoveWorker = "Move Worker here";

        /// <summary>Sudden rush: the bonus choice, an Energy Speed Up of that building (Build doc §4.6 "Use Energy to serve faster").</summary>
        public static string SuddenRushUseEnergy(EnergySettings energy) => $"Use {Energy(energy.speedUpCost)} {EnergyLabel}";

        /// <summary>Sudden rush: close the prompt; the guests come anyway and are served slowly (§4.9).</summary>
        public const string SuddenRushIgnore = "Ignore";

        /// <summary>OUR-39: "Beach Bar is catching up".</summary>
        public static string CatchingUp(ResortGame game, BuildingId building) => $"{Building(game, building)} is catching up";

        // OUR-48: the Worker badge on the island, and the "No Worker" every screen shows.
        public const string NoWorkerLabel = "No Worker";
        public const string WorkerBadge = "W";
        public const string NoWorkerBadge = "-";

        /// <summary>New Worker: under the name of a building just unlocked, while its Worker badge blinks.</summary>
        public const string NewWorkerLabel = "New Worker!";

        public static string Status(ResortGame game)
        {
            int wave = game.CurrentWaveIndex + 1;
            switch (game.Phase)
            {
                case GamePhase.AwaitingWave: return game.HasNextWave ? "READY FOR GUESTS" : AllWavesPlayedTitle;
                case GamePhase.WaveIncoming: return "BOAT ARRIVING";
                case GamePhase.WaveActive: return $"WAVE {wave} IN PROGRESS";
                case GamePhase.WavePaused: return "PAUSED";
                case GamePhase.WaveResolving: return $"WAVE {wave}: GUESTS LEAVING";
                case GamePhase.WaveComplete: return WaveCompleteTitle(game.LastWaveResult?.WaveNumber ?? wave);
                case GamePhase.Upgrade: return "BETWEEN WAVES";
                default: return string.Empty;
            }
        }

        // S1 Home: Welcome Guests (OUR-27) and the next-wave forecast (OUR-33).
        public const string WelcomeGuestsLabel = "WELCOME GUESTS";
        public const string HomeHint = "Check what the guests will need. Tap a building to move a Worker.";
        public const string ForecastNote = "Each number is how many guests will need that service. One building always stays without a Worker.";

        public static string WelcomeGuestsForWave(WaveForecast forecast) => $"{WelcomeGuestsLabel}\n<size=65%>Wave {forecast.WaveNumber}</size>";

        public static string ForecastTitle(WaveForecast forecast) => $"NEXT: WAVE {forecast.WaveNumber}";

        public static string ForecastGuests(WaveForecast forecast) => $"{forecast.Guests} guests are coming";

        /// <summary>VIP guests: "12 guests + 4 VIPs are coming" once the player accepted a VIP group for this wave.</summary>
        public static string ForecastGuests(WaveForecast forecast, int vips) =>
            vips > 0 ? $"{forecast.Guests} guests + {Colored($"{vips} VIPs", GreyboxPalette.StarEarnedOutline)} are coming" : ForecastGuests(forecast);

        public static string ForecastDemand(ResortGame game, NeedDemand demand) => $"{Need(game, demand.Need)}  {demand.Units}";

        /// <summary>"Restaurant: Worker" or "Restaurant: No Worker" beside a forecast row.</summary>
        public static string ForecastStaffing(string buildingName, bool hasWorker) => $"{buildingName}: {(hasWorker ? "Worker" : NoWorkerLabel)}";

        // OUR-37: the Wave Needs Panel.
        public const string NeedsPanelHint = "Tap a need to move a Worker.";

        public static string WaveTitle(WaveSimulation wave) => $"WAVE {wave.WaveNumber}";

        public static string WaveGuests(WaveSimulation wave) =>
            wave.HasVips ? $"{wave.GuestCount} guests + {wave.VipGuestCount} VIPs in this wave" : $"{wave.GuestCount} guests in this wave";

        public static string WaveArrivals(WaveSimulation wave) =>
            wave.ArrivalsClosed ? "All guests arrived" : "Guests arriving...";

        /// <summary>"Food  2/6", with the served count tinted by how the need is going.</summary>
        public static string NeedProgress(ResortGame game, NeedStatus status, Color countColor) =>
            $"{Need(game, status.Need)}  {Colored($"{status.Served}/{status.Total}", countColor)}";

        /// <summary>Rich text in one color, e.g. the red "Restaurant: No Worker" on the forecast.</summary>
        public static string Colored(string text, Color color) => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";

        public static string NeedStateLabel(NeedState state, bool isPremium)
        {
            string label;
            switch (state)
            {
                case NeedState.Bottleneck: label = "Queue growing!"; break;
                case NeedState.Recovering: label = "Catching up"; break;
                case NeedState.Satisfied: label = "All served"; break;
                default: label = "OK"; break;
            }

            return isPremium ? $"PREMIUM: {label}" : label;
        }

        public static string BuildingStaffing(BuildingRuntime building) =>
            $"{building.Definition.displayName}: {(building.HasWorker ? "Worker" : $"{NoWorkerLabel} (slow)")}{ManagerSuffix(building)}";

        /// <summary>Managers: " + Chef" after a building's staffing when its Manager works there.</summary>
        public static string ManagerSuffix(BuildingRuntime building) =>
            building != null && building.HasManager ? $" + {building.ManagerTitle}" : string.Empty;

        // Managers (GDD §7.2, UI doc S5 "Hire Bartender — 800 Coins · Beach Bar service ×1.2").
        public const string ManagerBadge = "M";

        /// <summary>
        /// The hire button on a building's sheet: "HIRE CHEF" over "800 Coins · Restaurant serves 1.2x faster, ...", or
        /// "Missing: 300 Coins · ..." when the player is short (the button is greyed then).
        /// </summary>
        public static string HireManagerOption(BuildingRuntime building, ManagerSettings managers, int cost, int coins) =>
            $"HIRE {building.ManagerTitle.ToUpperInvariant()}\n<size=75%>{Price(cost, coins)} · {building.Definition.displayName} serves {Multiplier(managers.serviceMultiplier)} faster, with or without a Worker</size>";

        /// <summary>The sheet's line once hired: "Chef hired: Restaurant serves 1.2x faster."</summary>
        public static string ManagerWorksHere(BuildingRuntime building, ManagerSettings managers) =>
            $"{building.ManagerTitle} hired: {building.Definition.displayName} serves {Multiplier(managers.serviceMultiplier)} faster.";

        /// <summary>Toast once hired: "Chef hired! Restaurant 1.2x faster".</summary>
        public static string ManagerHired(BuildingRuntime building, ManagerSettings managers) =>
            $"{building.ManagerTitle} hired! {building.Definition.displayName} {Multiplier(managers.serviceMultiplier)} faster";

        /// <summary>"1.2x" (no × glyph: LiberationSans SDF lacks it).</summary>
        public static string Multiplier(float factor) => $"{factor.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}x";

        /// <summary>
        /// "Full: 3/3 seats, 2 waiting" whenever every seat is taken, with or without a Worker; whether the building is
        /// staffed is the row's other line ("Restaurant: No Worker (slow)" in red), so small and empty stay apart (AC2d).
        /// </summary>
        public static string NeedQueue(NeedStatus status, BuildingRuntime building)
        {
            string waiting = $"{status.Waiting} waiting";
            bool isFull = status.Seated >= building.Seats;
            return isFull ? $"Full: {status.Seated}/{building.Seats} seats, {waiting}" : waiting;
        }

        // OUR-45: the Worker Allocation sheet (S3).
        public const string CloseLabel = "CLOSE";

        public static string WorkerSheetTitle(string buildingName) => $"WORKER ALLOCATION · {buildingName.ToUpperInvariant()}";

        /// <summary>"TAKE FROM BEACH BAR": what the other building is doing, and that it will be left without a Worker.</summary>
        public static string TakeWorkerOption(ResortGame game, BuildingRuntime other)
        {
            string otherName = other.Definition.displayName;
            return $"TAKE FROM {otherName.ToUpperInvariant()}\n<size=75%>{WorkerSheetActivity(game, other)} · {otherName} will be left without a Worker</size>";
        }

        /// <summary>"MOVE TO RESTAURANT": what the other building is doing, and that this one will be left without a Worker.</summary>
        public static string MoveWorkerOption(ResortGame game, BuildingRuntime here, BuildingRuntime other)
        {
            string otherName = other.Definition.displayName;
            return $"MOVE TO {otherName.ToUpperInvariant()}\n<size=75%>{WorkerSheetActivity(game, other)} · {here.Definition.displayName} will be left without a Worker</size>";
        }

        public static string WorkerSheetSubtitle(ResortGame game, BuildingRuntime building)
        {
            string activity = WorkerSheetActivity(game, building);
            if (!building.HasWorker)
            {
                return $"{NoWorkerLabel}: serving slowly. {activity}. Take a Worker from another building:";
            }

            // Too small only while the queue still grows with a Worker (BOTTLENECK), not while it is catching up.
            if (game.GetNeedState(building.Need) == NeedState.Bottleneck)
            {
                int waiting = game.GetNeedStatus(building.Need).Waiting;
                return $"Has its Worker, but the queue is long ({waiting}): the building is too small. Upgrade it after the wave.";
            }

            return $"Has its Worker. {activity}. Send it to the building without one:";
        }

        /// <summary>What a building is doing: the next wave's demand before the wave, its guests during it.</summary>
        public static string WorkerSheetActivity(ResortGame game, BuildingRuntime building)
        {
            string need = Need(game, building.Need);
            if (game.Phase == GamePhase.AwaitingWave)
            {
                WaveForecast forecast = game.GetNextWaveForecast();
                int units = forecast != null ? forecast.GetDemand(building.Need) : 0;
                return $"Next wave: {need} {units}";
            }

            NeedStatus status = game.GetNeedStatus(building.Need);
            return $"{need}: {status.Served}/{status.Total} served, {status.Waiting} waiting";
        }

        // OUR-40: Wave Complete.
        public const string GuestsServedLabel = "Guests served";

        // OUR-29 (UI doc S4): the card's main button adds what the wave earned and returns to the island.
        public const string ClaimRewardsLabel = "CLAIM REWARDS";

        public static string WaveCompleteTitle(int waveNumber) => $"WAVE {waveNumber} COMPLETE";

        /// <summary>Everyone is always served (WR4), so both numbers are the wave's guests.</summary>
        public static string GuestsServed(WaveResult result) => $"{result.Guests}/{result.Guests}";

        // Wave evaluation: the rating stars and Wave Satisfaction, shown for the first time on Wave Complete.
        public const string PerfectLabel = "PERFECT!";
        public const string WaveSatisfactionLabel = "Wave Satisfaction";

        /// <summary>"88%". Rounded down, so the shown % never reaches a star threshold the wave missed.</summary>
        public static string WaveSatisfaction(WaveResult result) => $"{(int)Math.Floor(result.Satisfaction + 1e-6)}%";

        // Wave evaluation details: the PERFORMANCE part of Wave Complete and its "What went well / Needs improvement" lines.
        public const string PerformanceLabel = "PERFORMANCE";

        /// <summary>"Rooms & Drinks went great!"</summary>
        public static string WentGreat(ResortGame game, IReadOnlyList<NeedId> needs) => $"{JoinNeeds(game, needs)} went great!";

        /// <summary>"Food needs a Worker", or "Drinks & Food need Workers".</summary>
        public static string NeedsWorker(ResortGame game, IReadOnlyList<NeedId> needs) =>
            needs.Count == 1 ? $"{JoinNeeds(game, needs)} needs a Worker" : $"{JoinNeeds(game, needs)} need Workers";

        /// <summary>"Food capacity needs improvement".</summary>
        public static string NeedsCapacity(ResortGame game, IReadOnlyList<NeedId> needs) => $"{JoinNeeds(game, needs)} capacity needs improvement";

        /// <summary>OUR-30: the motivation for the next upgrade, "Next upgrade: more seats at the Restaurant".</summary>
        public static string NextUpgrade(ResortGame game, NeedId need) => $"Next upgrade: more seats at the {BuildingForNeed(game, need)}";

        /// <summary>"Food", "Rooms & Drinks", "Rooms, Drinks & Food".</summary>
        private static string JoinNeeds(ResortGame game, IReadOnlyList<NeedId> needs)
        {
            var names = new List<string>();
            foreach (NeedId need in needs) names.Add(Need(game, need));
            if (names.Count <= 1) return names.Count == 1 ? names[0] : string.Empty;
            return $"{string.Join(", ", names.GetRange(0, names.Count - 1))} & {names[names.Count - 1]}";
        }

        // Coins: the balance in the top bar, and what a wave paid on Wave Complete.
        public const string CoinsLabel = "Coins";

        /// <summary>"1,250" for the top bar.</summary>
        public static string Coins(int value) => value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>"+352". Never "+0" after a wave with guests: even 1 star pays.</summary>
        public static string CoinsGain(WaveResult result) => $"+{Coins(result.CoinsGain)}";

        /// <summary>
        /// A price for the player's balance (UI doc S5): "500 Coins" when they have enough, "Missing: 300 Coins" when they
        /// are short, "Free" for 0.
        /// </summary>
        public static string Price(int cost, int coins) =>
            cost <= 0 ? "Free" : coins >= cost ? $"{Coins(cost)} Coins" : Missing(cost - coins);

        /// <summary>UI doc S5's "not affordable" state: "Missing: 400 Coins".</summary>
        public static string Missing(int coinsShort) => $"Missing: {Coins(coinsShort)} Coins";

        /// <summary>A card's price line: "Cost: 1,200 Coins", or "Cost: 1,200 Coins · Missing: 400 Coins" when short; "Cost: Free" for 0.</summary>
        public static string CostLine(int cost, int coins) =>
            cost <= 0 ? UnlockCostFree : coins >= cost ? $"Cost: {Coins(cost)} Coins" : $"Cost: {Coins(cost)} Coins · {Missing(cost - coins)}";

        // Shop (OUR-20): spending Coins between waves on seats (UI doc S5: 3 to 5 to 7 seats, the price, "Missing: 400
        // Coins") and on Managers (Build doc §5.3.2: one decision from one wallet).
        public const string ShopLabel = "SHOP";
        public const string ShopTitle = "SHOP";
        public const string ShopNote = "Between waves: more seats, or a Manager for faster service.";
        public const string MaxLevelLabel = "MAX LEVEL";

        public static string ShopBalance(int coins) => $"You have {Coins(coins)} Coins";

        /// <summary>Under a building's name in the Shop: "3 seats", or "3 seats + Chef" once its Manager works there.</summary>
        public static string ShopSeats(BuildingRuntime building) => $"{building.Seats} seats{ManagerSuffix(building)}";

        /// <summary>The Shop's upgrade button: "UPGRADE TO 5 SEATS" over "500 Coins" (or "Missing: ..."); "MAX LEVEL" at the top.</summary>
        public static string ShopUpgrade(BuildingRuntime building, int cost, int coins) =>
            building.HasNextLevel
                ? $"UPGRADE TO {building.NextLevelSeats} SEATS\n<size=75%>{Price(cost, coins)}</size>"
                : $"{MaxLevelLabel}\n<size=75%>{building.Seats} seats</size>";

        /// <summary>The Shop's Manager button: "HIRE CHEF" over "800 Coins · 1.2x faster"; "CHEF HIRED" once hired.</summary>
        public static string ShopManager(BuildingRuntime building, ManagerSettings managers, int cost, int coins)
        {
            string title = building.ManagerTitle.ToUpperInvariant();
            string faster = $"{Multiplier(managers.serviceMultiplier)} faster";
            return building.HasManager
                ? $"{title} HIRED\n<size=75%>{faster}</size>"
                : $"HIRE {title}\n<size=75%>{Price(cost, coins)} · {faster}</size>";
        }

        // Resort Value: the status number in the top bar, and what a wave added on Wave Complete.
        public const string ResortValueLabel = "Resort Value";

        /// <summary>"1,250" for the top bar.</summary>
        public static string ResortValue(int value) => value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>"+100", or "+0" after a weak wave: Resort Value never drops.</summary>
        public static string ResortValueGain(WaveResult result) => $"+{ResortValue(result.ResortValueGain)}";

        // Energy: the count in the top bar, Speed Up on an overloaded building, and what a wave added on Wave Complete.
        // No lightning glyph: LiberationSans SDF has no ⚡.
        public const string EnergyLabel = "Energy";

        /// <summary>"12" for the top bar.</summary>
        public static string Energy(int value) => value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>"+3", or "+0" after a weak wave.</summary>
        public static string EnergyGain(WaveResult result) => $"+{Energy(result.EnergyGain)}";

        /// <summary>"SPEED UP" with its cost under it ("3 Energy") on an overloaded building.</summary>
        public static string SpeedUpButton(EnergySettings energy) =>
            $"SPEED UP\n<size=75%>{Energy(energy.speedUpCost)} {EnergyLabel}</size>";

        /// <summary>"FASTER 12 s" while a Speed Up runs on a building (wave time left, rounded up).</summary>
        public static string SpeedUpRunning(double secondsLeft) =>
            $"FASTER {Math.Max(1, (int)Math.Ceiling(secondsLeft - 1e-6))} s";

        // Area unlock (UI doc S9): "New Area Available: Pool · Adds: Relax demand · Includes: 1 Worker · Cost: ... · [Unlock]".
        // The cost line shows the Coins (Build doc §4.8: 1,200 / 2,500), and what is missing when the player is short.
        public const string UnlockBadge = "NEW AREA";
        public const string UnlockLabel = "UNLOCK";
        public const string UnlockLaterLabel = "LATER";
        public const string UnlockIncludesWorker = "Includes: 1 Worker";
        public const string UnlockCostFree = "Cost: Free";

        /// <summary>S9: "Cost: 1,200 Coins", or "Cost: 1,200 Coins · Missing: 400 Coins" when short; "Cost: Free" for 0.</summary>
        public static string UnlockCost(int cost, int coins) => CostLine(cost, coins);
        public const string UnlockLaterNote = "Later: tap the construction site on the island.";
        public const string ConstructionSiteLabel = "Tap to unlock";

        /// <summary>S9: "New Area Available: Pool".</summary>
        public static string UnlockTitle(ResortGame game, BuildingId building) => $"New Area Available: {Building(game, building)}";

        /// <summary>S9: "Adds: Relax demand".</summary>
        public static string UnlockAddsNeed(ResortGame game, BuildingDefinition building) => $"Adds: {Need(game, building.need)} demand";

        /// <summary>
        /// S9 fires twice (Pool, Bungalows), and the second time must not feel recycled (UI doc S9, design-conflicts row 9):
        /// each area has its own line about what it brings.
        /// </summary>
        public static string UnlockPitch(BuildingId building)
        {
            switch (building)
            {
                case BuildingId.Pool: return "Your guests want somewhere to relax. Open a pool!";
                case BuildingId.Bungalows: return "Premium stays with an ocean view. Guests value it most.";
                default: return "Your resort is ready to grow.";
            }
        }

        /// <summary>Toast in the top bar once it's unlocked: "Pool is open! +1 Worker". Short, so it fits the toast on a narrow screen too.</summary>
        public static string Unlocked(ResortGame game, BuildingId building) => $"{Building(game, building)} is open! +1 Worker";

        // OUR-51 (UI doc S5): the upgrade suggestion for the worst-performing building, right after Wave Complete.
        public const string UpgradeSuggestionBadge = "UPGRADE";
        public const string UpgradeNowLabel = "UPGRADE NOW";
        public const string UpgradeLaterLabel = "LATER";
        public const string UpgradeBeforeLabel = "NOW";
        public const string UpgradeAfterLabel = "AFTER UPGRADE";

        /// <summary>"Upgrade the Restaurant".</summary>
        public static string UpgradeSuggestionTitle(ResortGame game, BuildingId building) => $"Upgrade the {Building(game, building)}";

        /// <summary>S5: "Cost: 500 Coins", or "Cost: 500 Coins · Missing: 200 Coins" when short (Build doc §4.8 upgrade_cost).</summary>
        public static string UpgradeCost(int cost, int coins) => CostLine(cost, coins);

        /// <summary>OUR-53: toast in the top bar once it's upgraded, "Restaurant: 5 seats now!". Short, so the Energy pill doesn't cover it.</summary>
        public static string Upgraded(ResortGame game, BuildingRuntime building) => $"{Building(game, building.Id)}: {Seats(building.Seats)} now!";

        /// <summary>OUR-52: one side of the S5 before/after, "3 seats" or "1 seat".</summary>
        public static string Seats(int seats) => seats == 1 ? "1 seat" : $"{seats} seats";

        /// <summary>OUR-52: what the extra seats do, "+2 guests served at the same time."</summary>
        public static string UpgradeSuggestionBenefit(BuildingRuntime building) =>
            $"+{building.NextLevelSeats - building.Seats} guests served at the same time.";

        /// <summary>"Its Food queue was too long for 34 s of the wave." Rounded up, so a short bottleneck never reads 0 s.</summary>
        public static string UpgradeSuggestionReason(ResortGame game, NeedId need, double bottleneckSeconds) =>
            $"Its {Need(game, need)} queue was too long for {(int)Math.Ceiling(bottleneckSeconds - 1e-6)} s of the wave.";

        // VIP guests (OUR-8): the offer before a wave, the VIPs arriving in it and their own result on Wave Complete.
        public const string VipAcceptLabel = "ACCEPT";
        public const string VipDeclineLabel = "DECLINE";
        public const string VipNoPenalty = "They come on top of the wave's guests. Declining has no penalty.";
        public const string VipArrivingTitle = "VIP guests arriving!";
        public const string VipArrivingDetail = "They are picky - serve them fast!";
        public const string VipLabel = "VIP guests";

        /// <summary>"A VIP group wants to join wave 2!"</summary>
        public static string VipOfferTitle(ResortGame game) => $"A VIP group wants to join wave {game.CompletedWaves + 1}!";

        /// <summary>"4 VIP guests, each wants Rooms, Drinks & Food" for the next wave's needs on the island.</summary>
        public static string VipOfferNeeds(ResortGame game) =>
            $"{game.VipGroupSize} VIP guests, each wants {JoinNeeds(game, game.GetVipNeeds())}";

        /// <summary>"4 stars  +200  +5 Energy", "Perfect  +400  +8 Energy" for the VIP row on Wave Complete.</summary>
        public static string VipOutcome(VipResult vip)
        {
            string rating = vip.Rating == WaveRating.Perfect ? "Perfect" : (int)vip.Rating == 1 ? "1 star" : $"{(int)vip.Rating} stars";
            string energy = vip.EnergyGain > 0 ? $"  +{Energy(vip.EnergyGain)} {EnergyLabel}" : string.Empty;
            return $"{rating}  +{ResortValue(vip.ResortValueGain)}{energy}";
        }

        /// <summary>"Very picky: happy only if served within 4 s"</summary>
        public static string VipOfferStrict(VipSettings vip) =>
            $"Very picky: happy only if served within {vip.patienceGrace:0.#} s";

        /// <summary>"Reward: up to +400 Resort Value, +8 Energy"</summary>
        public static string VipOfferReward(VipSettings vip)
        {
            int best = 0;
            foreach (WaveRating rating in Enum.GetValues(typeof(WaveRating))) best = Math.Max(best, vip.GetGain(rating));
            int bestEnergy = 0;
            foreach (WaveRating rating in Enum.GetValues(typeof(WaveRating))) bestEnergy = Math.Max(bestEnergy, vip.GetEnergyGain(rating));
            return bestEnergy > 0
                ? $"Reward: up to +{ResortValue(best)} {ResortValueLabel}, +{Energy(bestEnergy)} {EnergyLabel}"
                : $"Reward: up to +{ResortValue(best)} {ResortValueLabel}";
        }

        // After the last wave: the same card, with Play Again.
        public const string AllWavesPlayedTitle = "ALL WAVES PLAYED";
        public const string AllWavesPlayedMessage = "Every wave of guests had a great stay!";
        public const string WavesCompletedLabel = "Waves completed";
        public const string PlayAgainLabel = "PLAY AGAIN";

        public static string WavesCompleted(ResortGame game) => $"{game.CompletedWaves}/{game.Config.waves.Count}";

        // Settings: the menu behind the gear in the top-right corner.
        public const string SettingsTitle = "Settings";
        public const string SoundLabel = "Sound";
        public const string SoundOnLabel = "ON";
        public const string SoundOffLabel = "OFF";
        public const string TutorialReplayLabel = "PLAY TUTORIAL AGAIN";
        public const string TutorialReplayNote = "A short practice wave. Your resort waits just as you left it.";

        // Tutorial: its bubbles over the practice wave (Tutorial scene).
        public const string TutorialNextLabel = "NEXT";
        public const string TutorialSkipLabel = "SKIP TUTORIAL";
        public const string TutorialFinishLabel = "START MY RESORT";
        public const string TutorialBackLabel = "BACK TO MY RESORT"; // a replay from the settings

        public const string TutorialWelcomeTitle = "Welcome to Paradise!";
        public const string TutorialWelcome =
            "Guests come to your island by boat, in waves. Keep them happy by sending your Workers where they're needed most.";

        public const string TutorialBuildingsTitle = "Your buildings";

        /// <summary>"Each building serves one need: Reception gives Rooms, ...". Names come from the config.</summary>
        public static string TutorialBuildings(ResortGame game)
        {
            var services = new System.Collections.Generic.List<string>();
            foreach (BuildingRuntime building in game.Buildings)
            {
                services.Add($"{building.Definition.displayName}: {Need(game, building.Need)}");
            }

            return $"Each building serves one need ({string.Join(", ", services)}). Every square is a seat for one guest.";
        }

        public const string TutorialWorkersTitle = "Workers";

        /// <summary>How much slower a building is without a Worker, from the config (about 3 times in the prototype).</summary>
        public static string TutorialWorkers(ResortGame game)
        {
            double times = game.Config.wave.utilizationStaffed / game.Config.wave.utilizationEmpty;
            return $"A green {WorkerBadge} means a Worker is here, so the building serves at full speed. Without one, it's about {Math.Round(times)} times slower.";
        }

        public const string TutorialForecastTitle = "The forecast";
        public const string TutorialForecast = "Before every wave you see what the guests will need. Plan your Workers before the boat arrives.";

        public const string TutorialMoveWorkerTitle = "Move a Worker";

        public static string TutorialMoveWorker(ResortGame game, BuildingId emptyBuilding) =>
            $"You have {game.WorkerCount} Workers for {game.Buildings.Count} buildings. Try it: tap the {Building(game, emptyBuilding)} and take a Worker over. Moving is free and instant.";

        public const string TutorialWelcomeGuestsTitle = "Ready?";
        public const string TutorialWelcomeGuests = "Tap Welcome Guests to bring the boat in.";

        public const string TutorialBoatArriving = "Here they come!";

        public const string TutorialNeedsPanelTitle = "The needs panel";
        public const string TutorialNeedsPanel =
            "During the wave this panel shows every need: how many guests are served, and how many wait in line. The wave waits while you read.";

        public const string TutorialWatchQueues = "Watch the buildings. A growing queue means a building needs help.";

        public static string TutorialOverloadTitle(ResortGame game, BuildingId building) => $"The {Building(game, building)} can't keep up!";

        public static string TutorialOverload(ResortGame game, BuildingId building) =>
            $"It has no Worker. Tap the {Building(game, building)} and bring a Worker over. The wave waits for you.";

        public const string TutorialCatchingUpTitle = "Nice move!";

        public static string TutorialCatchingUp(ResortGame game, BuildingId building) =>
            $"The {Building(game, building)} is catching up. You can move Workers during a wave too, whenever a queue grows.";

        public const string TutorialFinishWave = "Now let the guests finish their stay. If another queue grows, move a Worker again.";

        public const string TutorialResultTitle = "Wave complete!";
        public const string TutorialResult =
            "Quick service makes happy guests and more stars. That was a practice wave: your first real guests are next!";

        public const string TutorialResultReplay =
            "Quick service makes happy guests and more stars. That was a practice wave: your resort is waiting just as you left it.";
    }
}
