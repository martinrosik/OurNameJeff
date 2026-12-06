using System;
using System.Collections.Generic;

namespace ResortEmpire.Core
{
    /// <summary>
    /// The game in plain C# (no Unity scene access), so it runs the same in EditMode tests and in the game.
    /// <para>
    /// Implemented now: the starting island (OUR-31), Workers placed from the config (shown by OUR-48),
    /// building capacity (shown by OUR-50), the next-wave forecast (OUR-33), the manual wave start (OUR-27):
    /// AWAITING_WAVE → WAVE_INCOMING (boat) → WAVE_ACTIVE, guest arrivals over the 90 s arrival phase
    /// (OUR-34, <see cref="WaveSimulation"/>), the drain after it (OUR-41) and the wave end (OUR-35):
    /// WAVE_ACTIVE → WAVE_RESOLVING (everyone served, guests return to the boat) → WAVE_COMPLETE, with the wave
    /// evaluation (Wave Satisfaction and rating, <see cref="WaveSatisfaction"/>). Each ticket has a <c>// OUR-xx</c>
    /// hook below and a guide in <c>docs/tasks/</c>; later sprints are listed in <c>docs/tasks/later.md</c>.
    /// </para>
    /// The Game layer calls <see cref="Tick"/> every frame and forwards player intents; views read state.
    /// </summary>
    public sealed class ResortGame
    {
        private static readonly int BuildingCount = Enum.GetValues(typeof(BuildingId)).Length;

        private readonly BuildingRuntime[] _buildings;
        private readonly List<BuildingRuntime> _buildingList = new List<BuildingRuntime>();
        private double _incomingRemaining;
        private readonly Random _random;

        /// <param name="random">
        /// Sudden rush: decides whether a wave after <see cref="WaveSettings.suddenRushWave"/> gets one too
        /// (<see cref="WaveSettings.suddenRushChance"/>). Null: only the rush wave itself has one. The game passes one
        /// (<c>GameController</c>).
        /// </param>
        public ResortGame(GameConfig config, Random random = null)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            _random = random;

            _buildings = new BuildingRuntime[BuildingCount];
            // Area unlocks (S9): a building with unlockAfterWave isn't on the island until the player unlocks it.
            foreach (BuildingDefinition definition in config.buildings)
            {
                if (definition.IsOnIslandAtStart) AddBuilding(definition, hasWorker: definition.staffedAtStart);
            }

            Coins = Math.Max(0, config.coins?.startingCoins ?? 0);
            ResortValue = Math.Max(0, config.resortValue?.startingValue ?? 0);
            Energy = Math.Max(0, config.energy?.startingEnergy ?? 0);
            Phase = GamePhase.AwaitingWave;
            OfferVipForNextWave();
        }

        private bool _vipOffered;

        /// <summary>The ordinary wave index the last VIP offer came before (accepted or not); -1 before the first one.</summary>
        private int _lastVipOfferWave = -1;

        /// <summary>
        /// VIP guests (OUR-15): a VIP group asks to join the next wave and the player hasn't answered yet
        /// (AWAITING_WAVE only). The player accepts (<see cref="AcceptVip"/>) or declines (<see cref="DeclineVip"/>) with
        /// no penalty.
        /// </summary>
        public bool IsVipOffered => Phase == GamePhase.AwaitingWave && _vipOffered && VipAccepted == null;

        /// <summary>
        /// VIP guests: the player's answer to the current offer: true accepted, false declined, null not asked or not
        /// answered yet. Starting without an answer counts as declined.
        /// </summary>
        public bool? VipAccepted { get; private set; }

        /// <summary>VIP guests: the accepted VIP group comes with the next wave.</summary>
        public bool HasVipsNextWave => Phase == GamePhase.AwaitingWave && _vipOffered && VipAccepted == true;

        /// <summary>VIP guests: the group joins the next wave, on top of its ordinary guests.</summary>
        public bool AcceptVip()
        {
            if (!IsVipOffered) return false;
            VipAccepted = true;
            return true;
        }

        /// <summary>VIP guests: the group doesn't come; the wave plays with its ordinary guests only. No penalty.</summary>
        public bool DeclineVip()
        {
            if (!IsVipOffered) return false;
            VipAccepted = false;
            return true;
        }

        private void OfferVipForNextWave()
        {
            _vipOffered = HasVip(CompletedWaves);
            if (_vipOffered) _lastVipOfferWave = CompletedWaves;
            VipAccepted = null;
        }

        /// <summary>VIP guests (OUR-10): how many VIP guests a group has (<see cref="VipSettings.groupSize"/>).</summary>
        public int VipGroupSize => Math.Max(1, Config.vip?.groupSize ?? 1);

        /// <summary>
        /// VIP guests: what each VIP of the group wants: every need of the next wave (the needs with a building on the
        /// island). Higher demands than an ordinary guest's, who wants about 2.
        /// </summary>
        public IReadOnlyList<NeedId> GetVipNeeds()
        {
            var needs = new List<NeedId>();
            WaveForecast next = HasNextWave ? GetForecast(CompletedWaves) : null;
            if (next == null) return needs;
            foreach (NeedDemand demand in next.Demand)
            {
                if (demand.Units > 0) needs.Add(demand.Need);
            }

            return needs;
        }

        /// <summary>
        /// Coins (GDD §9, Build doc §4.8): what finished waves paid (<see cref="WaveResult.CoinsGain"/>), added when the
        /// player claims each wave's rewards (<see cref="ClaimRewards"/>). They only come from waves, never tick up over
        /// time, and are spent between waves: building upgrades, area unlocks and Managers. Resort Value and Energy arrive
        /// with the same claim.
        /// </summary>
        public int Coins { get; private set; }

        /// <summary>
        /// Resort Value (GDD §7.6, Build doc §5.5): the resort's status number. It grows after each wave by the wave's
        /// rating (<see cref="ResortValueSettings.gainPerRating"/>) and never drops or gets spent.
        /// </summary>
        public int ResortValue { get; private set; }

        /// <summary>
        /// Energy (GDD §7.5, Build doc §4.6): an optional boost, never a gate. Earned after each finished wave and VIP
        /// visit by its rating, spent on <see cref="SpeedUp"/>. No cap in the prototype, no regeneration over time.
        /// </summary>
        public int Energy { get; private set; }

        /// <summary>Energy: a Speed Up started on a building (Energy spent, the building serves faster).</summary>
        public event Action<BuildingId> SpeedUpStarted;

        /// <summary>Energy: a building's Speed Up ran out; it serves at its normal speed again.</summary>
        public event Action<BuildingId> SpeedUpEnded;

        /// <summary>
        /// Energy: whether <see cref="SpeedUp"/> would work on <paramref name="building"/> right now: during the wave, on an
        /// overloaded building (its queue is over the bottleneck threshold: BOTTLENECK, or RECOVERING while it still is),
        /// that hasn't had its Speed Up in this wave, with enough Energy.
        /// </summary>
        public bool CanSpeedUp(BuildingId building) => CheckSpeedUp(building) == SpeedUpResult.Started;

        /// <summary>
        /// Energy Speed Up (Build doc §4.6, AC4c): spends <see cref="EnergySettings.speedUpCost"/> Energy, and the building
        /// serves <see cref="EnergySettings.SpeedUpFactor"/> times faster for <see cref="EnergySettings.speedUpDuration"/>
        /// seconds of wave time, also for the guests already seated. Once per building per wave. Seats never change (HR7).
        /// Without Energy nothing happens and the building keeps serving (HR1).
        /// </summary>
        public SpeedUpResult SpeedUp(BuildingId building) => SpeedUp(building, requireOverload: true);

        /// <summary>
        /// Energy: whether the Sudden rush card's "Use Energy" choice would work right now. The rush building gets its
        /// Speed Up before its queue is over the threshold: the rush is about to overload it. Otherwise as
        /// <see cref="CanSpeedUp"/>.
        /// </summary>
        public bool CanSpeedUpSuddenRush =>
            CurrentWave?.SuddenRush is SuddenRush rush && CheckSpeedUp(rush.Building, requireOverload: false) == SpeedUpResult.Started;

        /// <summary>
        /// Energy: the Sudden rush card's "Use Energy to serve faster" (Build doc §4.6) — the <see cref="SpeedUp"/> of the
        /// building the rush hits, also while its queue is still short. The same one Speed Up per building per wave.
        /// </summary>
        public SpeedUpResult SpeedUpSuddenRush()
        {
            if (!(CurrentWave?.SuddenRush is SuddenRush rush)) return SpeedUpResult.NotAllowedNow;
            return SpeedUp(rush.Building, requireOverload: false);
        }

        private SpeedUpResult SpeedUp(BuildingId building, bool requireOverload)
        {
            SpeedUpResult check = CheckSpeedUp(building, requireOverload);
            if (check != SpeedUpResult.Started) return check;

            EnergySettings energy = Config.energy;
            if (!CurrentWave.StartSpeedUp(GetBuilding(building).Need, energy.SpeedUpFactor, energy.speedUpDuration))
            {
                return SpeedUpResult.AlreadyUsed;
            }

            Energy -= energy.speedUpCost;
            SpeedUpStarted?.Invoke(building);
            return SpeedUpResult.Started;
        }

        /// <summary>Energy Speed Up: one runs on this building right now.</summary>
        public bool IsSpeedUpActive(BuildingId building)
        {
            BuildingRuntime runtime = GetBuilding(building);
            return runtime != null && CurrentWave != null && Phase == GamePhase.WaveActive && CurrentWave.IsSpeedUpActive(runtime.Need);
        }

        /// <summary>Energy Speed Up: this building already had its one Speed Up in the current wave (running or over).</summary>
        public bool HasUsedSpeedUp(BuildingId building)
        {
            BuildingRuntime runtime = GetBuilding(building);
            return runtime != null && CurrentWave != null && CurrentWave.HasUsedSpeedUp(runtime.Need);
        }

        private SpeedUpResult CheckSpeedUp(BuildingId building, bool requireOverload = true)
        {
            if (Phase != GamePhase.WaveActive || CurrentWave == null || Config.energy == null) return SpeedUpResult.NotAllowedNow;

            BuildingRuntime runtime = GetBuilding(building);
            if (runtime == null || CurrentWave.GetTotal(runtime.Need) == 0) return SpeedUpResult.BuildingNotOnIsland;
            if (CurrentWave.HasUsedSpeedUp(runtime.Need)) return SpeedUpResult.AlreadyUsed;

            NeedState state = CurrentWave.GetState(runtime.Need);
            if (requireOverload && state != NeedState.Bottleneck && state != NeedState.Recovering) return SpeedUpResult.NotOverloaded;

            return Energy >= Config.energy.speedUpCost ? SpeedUpResult.Started : SpeedUpResult.NotEnoughEnergy;
        }

        public GameConfig Config { get; }
        public GamePhase Phase { get; private set; }

        /// <summary>Waves finished so far; also the index of the next wave. Grows when a wave completes (OUR-35).</summary>
        public int CompletedWaves { get; private set; }

        public bool HasNextWave => CompletedWaves < Config.waves.Count;

        /// <summary>Index of the wave being played (valid from WAVE_INCOMING to WAVE_RESOLVING).</summary>
        public int CurrentWaveIndex => CompletedWaves;

        /// <summary>Seconds of WAVE_ACTIVE so far. OUR-34 uses it for the 90 s arrival phase.</summary>
        public double WaveTime { get; private set; }

        /// <summary>
        /// OUR-34: the wave being played (arrivals, queues, seats). Created by <see cref="StartWave"/>, null before
        /// the first wave.
        /// </summary>
        public WaveSimulation CurrentWave { get; private set; }

        /// <summary>Seconds left of WAVE_INCOMING (the boat sailing in).</summary>
        public double IncomingRemaining => Phase == GamePhase.WaveIncoming ? _incomingRemaining : 0;

        /// <summary>Buildings on the island, in config order.</summary>
        public IReadOnlyList<BuildingRuntime> Buildings => _buildingList;

        public int WorkerCount
        {
            get
            {
                int count = 0;
                foreach (BuildingRuntime building in _buildingList)
                {
                    if (building.HasWorker) count++;
                }

                return count;
            }
        }

        public event Action<GamePhase, GamePhase> PhaseChanged;

        /// <summary>OUR-35: raised when a wave reaches WAVE_COMPLETE. OUR-40 tells the player.</summary>
        public event Action<WaveResult> WaveCompleted;

        /// <summary>OUR-38 / OUR-39: a need (and its building) changed state during the wave: need, from, to.</summary>
        public event Action<NeedId, NeedState, NeedState> NeedStateChanged;

        /// <summary>Sudden rush: the building without a Worker got extra guests (Build doc §4.6).</summary>
        public event Action<SuddenRush> SuddenRushStarted;

        /// <summary>OUR-45: a Worker moved from the first building to the second.</summary>
        public event Action<BuildingId, BuildingId> WorkerMoved;

        /// <summary>OUR-35: the result of the last finished wave (null before the first one).</summary>
        public WaveResult LastWaveResult { get; private set; }

        /// <summary>A building on the island, or null while it isn't there (not in the config, or not unlocked yet).</summary>
        public BuildingRuntime GetBuilding(BuildingId id) => _buildings[(int)id];

        /// <summary>The building on the island that serves <paramref name="need"/>, or null when there is none (yet).</summary>
        public BuildingRuntime GetBuildingForNeed(NeedId need) =>
            Config.GetBuildingForNeed(need) is BuildingDefinition definition ? GetBuilding(definition.building) : null;

        /// <summary>Whether the building stands on the island now.</summary>
        public bool IsOnIsland(BuildingId id) => GetBuilding(id) != null;

        /// <summary>Area unlock (S9): a building was unlocked and stands on the island now, with its own new Worker.</summary>
        public event Action<BuildingId> BuildingUnlocked;

        private BuildingDefinition _unlockOffer;

        /// <summary>
        /// Area unlock (S9, Build doc §4.8): the building offered right after the wave that reaches its
        /// <see cref="BuildingDefinition.unlockAfterWave"/> (Pool after wave 3, Bungalows after wave 6), until the player
        /// answers; null otherwise. Like the VIP offer it waits in AWAITING_WAVE, before the next wave. The player unlocks it
        /// (<see cref="UnlockBuilding"/>) or leaves it for later (<see cref="SkipUnlock"/>); starting the wave without an
        /// answer counts as later. A building left for later isn't offered again: its construction site is.
        /// </summary>
        public BuildingDefinition UnlockOffer =>
            Phase == GamePhase.AwaitingWave && _unlockOffer != null && !IsOnIsland(_unlockOffer.building) ? _unlockOffer : null;

        /// <summary>Area unlock (S9): a building is offered now (<see cref="UnlockOffer"/>).</summary>
        public bool IsUnlockOffered => UnlockOffer != null;

        private void OfferUnlockForNextWave()
        {
            _unlockOffer = null;
            foreach (BuildingDefinition definition in Config.buildings)
            {
                if (definition != null && !definition.IsOnIslandAtStart && definition.unlockAfterWave == CompletedWaves && !IsOnIsland(definition.building))
                {
                    _unlockOffer = definition;
                    return;
                }
            }
        }

        /// <summary>
        /// Area unlock: the building's wave is complete but it isn't unlocked yet (the island shows a construction site),
        /// whatever the phase.
        /// </summary>
        public bool IsUnlockReached(BuildingId building)
        {
            UnlockResult check = CheckUnlock(building);
            return check == UnlockResult.Unlocked || check == UnlockResult.NotAllowedNow || check == UnlockResult.NotEnoughCoins;
        }

        /// <summary>Area unlock: whether <see cref="UnlockBuilding"/> would work on this building right now.</summary>
        public bool CanUnlock(BuildingId building) => CheckUnlock(building) == UnlockResult.Unlocked;

        /// <summary>
        /// Area unlock (S9): whether the card may offer this building now: its wave is complete, it isn't unlocked yet, and
        /// it's between waves. Coins don't matter here: a player who is short still sees the card, with the cost, what is
        /// missing and UNLOCK greyed, so they know what they are saving for.
        /// </summary>
        public bool CanOfferUnlock(BuildingId building)
        {
            UnlockResult check = CheckUnlock(building);
            return check == UnlockResult.Unlocked || check == UnlockResult.NotEnoughCoins;
        }

        /// <summary>Area unlock: what <see cref="UnlockBuilding"/> would do on this building right now, and why not.</summary>
        public UnlockResult CheckUnlock(BuildingId building) => CheckUnlock(Config.GetBuilding(building));

        /// <summary>Area unlock: the Coins the building's unlock costs (<see cref="BuildingDefinition.unlockCost"/>), 0 when free.</summary>
        public int GetUnlockCost(BuildingId building) => Math.Max(0, Config.GetBuilding(building)?.unlockCost ?? 0);

        /// <summary>
        /// Area unlock (S9, Build doc §4.8): the building joins the island with <b>one new Worker</b> on it, so the player
        /// never waits for a second purchase. Its need spawns from the next wave on (until then it never does, WR9).
        /// Between waves only (AWAITING_WAVE, WR6): from the offer after Wave Complete, or from a construction site tap.
        /// Costs <see cref="BuildingDefinition.unlockCost"/> Coins (Build doc §4.8: Pool 1,200, Bungalows 2,500); without
        /// enough nothing changes (<see cref="UnlockResult.NotEnoughCoins"/>).
        /// </summary>
        public UnlockResult UnlockBuilding(BuildingId building)
        {
            BuildingDefinition definition = Config.GetBuilding(building);
            UnlockResult check = CheckUnlock(definition);
            if (check != UnlockResult.Unlocked) return check;

            Coins -= GetUnlockCost(building);
            AddBuilding(definition, hasWorker: true);
            if (_unlockOffer == definition) _unlockOffer = null;
            BuildingUnlocked?.Invoke(building);
            return UnlockResult.Unlocked;
        }

        /// <summary>
        /// Area unlock: the player leaves the offered building for later. It stays a construction site on the island, and
        /// a tap on it offers the unlock again. Its need doesn't spawn until then (WR9).
        /// </summary>
        public bool SkipUnlock()
        {
            if (!IsUnlockOffered) return false;
            _unlockOffer = null;
            return true;
        }

        private BuildingId? _upgradeSuggestion;

        /// <summary>
        /// OUR-51 (UI doc S5, Build doc AC6): the worst-performing building of the last wave, suggested for an upgrade
        /// right after Wave Complete: the one whose need was in BOTTLENECK longest (<see cref="WaveBreakdown.UpgradeNeed"/>),
        /// if it can still get more seats. It waits in AWAITING_WAVE until the player answers
        /// (<see cref="DismissUpgradeSuggestion"/>) or starts the next wave; null otherwise.
        /// </summary>
        public BuildingRuntime UpgradeSuggestion =>
            Phase == GamePhase.AwaitingWave && _upgradeSuggestion is BuildingId building ? GetBuilding(building) : null;

        /// <summary>OUR-51: the player closed the upgrade suggestion. False when none was shown.</summary>
        public bool DismissUpgradeSuggestion()
        {
            if (UpgradeSuggestion == null) return false;
            _upgradeSuggestion = null;
            return true;
        }

        /// <summary>
        /// OUR-30, OUR-51: the building worth upgrading after the last wave: the one whose need was in BOTTLENECK longest
        /// (<see cref="WaveBreakdown.UpgradeNeed"/>), if it can still get more seats and a wave is still to come; null
        /// otherwise. Wave Complete names it, and after CONTINUE it is the <see cref="UpgradeSuggestion"/>.
        /// </summary>
        public BuildingRuntime UpgradeCandidate
        {
            get
            {
                if (!HasNextWave || !(LastWaveResult?.Breakdown.UpgradeNeed is NeedId need)) return null;

                BuildingRuntime building = GetBuildingForNeed(need);
                return building != null && building.HasNextLevel ? building : null;
            }
        }

        /// <summary>Managers: a Manager was hired and works at this building now.</summary>
        public event Action<BuildingId> ManagerHired;

        /// <summary>Managers: whether <see cref="HireManager"/> would work on this building right now.</summary>
        public bool CanHireManager(BuildingId building) => CheckHireManager(building) == ManagerHireResult.Hired;

        /// <summary>
        /// Managers (GDD §7.2, Build doc §5): hires the building's Manager (its Chef, Bartender, ...). From then on the
        /// building serves <see cref="ManagerSettings.serviceMultiplier"/> times faster, with or without a Worker, in every
        /// wave. One per building, between waves only (AWAITING_WAVE), for <see cref="ManagerSettings.hireCost"/> Coins
        /// once (Build doc §5.3.2: e.g. 800); without enough nothing changes (<see cref="ManagerHireResult.NotEnoughCoins"/>).
        /// </summary>
        public ManagerHireResult HireManager(BuildingId building)
        {
            ManagerHireResult check = CheckHireManager(building);
            if (check != ManagerHireResult.Hired) return check;

            Coins -= ManagerHireCost;
            GetBuilding(building).HasManager = true;
            ManagerHired?.Invoke(building);
            return ManagerHireResult.Hired;
        }

        /// <summary>Managers: how many buildings have their Manager.</summary>
        public int ManagerCount
        {
            get
            {
                int count = 0;
                foreach (BuildingRuntime building in _buildingList)
                {
                    if (building.HasManager) count++;
                }

                return count;
            }
        }

        /// <summary>Managers: the Coins one Manager costs (<see cref="ManagerSettings.hireCost"/>), 0 when free.</summary>
        public int ManagerHireCost => Math.Max(0, Config.managers?.hireCost ?? 0);

        /// <summary>Managers: what <see cref="HireManager"/> would do on this building right now, and why not.</summary>
        public ManagerHireResult CheckHireManager(BuildingId building)
        {
            BuildingDefinition definition = Config.GetBuilding(building);
            if (Config.managers == null || !Config.managers.enabled || definition == null || string.IsNullOrEmpty(definition.managerTitle))
            {
                return ManagerHireResult.NoManagerHere;
            }

            BuildingRuntime runtime = GetBuilding(building);
            if (runtime == null) return ManagerHireResult.BuildingNotOnIsland;
            if (runtime.HasManager) return ManagerHireResult.AlreadyHired;
            if (Phase != GamePhase.AwaitingWave || !HasNextWave) return ManagerHireResult.NotAllowedNow;
            if (Coins < ManagerHireCost) return ManagerHireResult.NotEnoughCoins;
            return ManagerHireResult.Hired;
        }

        /// <summary>Building upgrades: a building went up a level and has more seats now.</summary>
        public event Action<BuildingId> BuildingUpgraded;

        /// <summary>Building upgrades: whether <see cref="UpgradeBuilding"/> would work on this building right now.</summary>
        public bool CanUpgrade(BuildingId building) => CheckUpgrade(building) == UpgradeResult.Upgraded;

        /// <summary>
        /// Building upgrades: the Coins the building's next level costs (<see cref="BuildingRuntime.NextLevelCost"/>, from
        /// <see cref="BuildingLevel.upgradeCost"/>: 500 for level 2, 1,200 for level 3 in the prototype), or 0 when it
        /// isn't on the island or is at its top level.
        /// </summary>
        public int GetUpgradeCost(BuildingId building) => Math.Max(0, GetBuilding(building)?.NextLevelCost ?? 0);

        /// <summary>Building upgrades: what <see cref="UpgradeBuilding"/> would do on this building right now, and why not.</summary>
        public UpgradeResult CheckUpgrade(BuildingId building)
        {
            BuildingRuntime runtime = GetBuilding(building);
            if (runtime == null) return UpgradeResult.NotOnIsland;
            if (!runtime.HasNextLevel) return UpgradeResult.MaxLevel;
            if (Phase != GamePhase.AwaitingWave || !HasNextWave) return UpgradeResult.NotAllowedNow; // never during a wave (WR6)
            if (Coins < GetUpgradeCost(building)) return UpgradeResult.NotEnoughCoins;
            return UpgradeResult.Upgraded;
        }

        /// <summary>
        /// Building upgrades (UI doc S5, Build doc §4.8): the building goes up one level and gets that level's seats
        /// (3 → 5 → 7 in the prototype), for the level's cost in Coins. Bought in the Shop or from the upgrade suggestion
        /// after Wave Complete, which it answers when it was that building. Seats only: no speed (that is Energy) and no
        /// Resort Value (the docs give no number). Between waves only (AWAITING_WAVE, WR6), so a wave never changes size
        /// while it runs; the next wave gets the new seats. Without enough Coins nothing changes
        /// (<see cref="UpgradeResult.NotEnoughCoins"/>).
        /// </summary>
        public UpgradeResult UpgradeBuilding(BuildingId building)
        {
            UpgradeResult check = CheckUpgrade(building);
            if (check != UpgradeResult.Upgraded) return check;

            Coins -= GetUpgradeCost(building);
            GetBuilding(building).Level++;
            if (_upgradeSuggestion == building) _upgradeSuggestion = null;
            BuildingUpgraded?.Invoke(building);
            return UpgradeResult.Upgraded;
        }

        /// <summary>Managers: the service speed factor of a building (the multiplier with a Manager, 1 without).</summary>
        private double GetManagerFactor(BuildingRuntime building) =>
            building != null && building.HasManager && Config.managers != null ? Math.Max(1.0, Config.managers.serviceMultiplier) : 1.0;

        private UnlockResult CheckUnlock(BuildingDefinition definition)
        {
            if (definition == null || definition.IsOnIslandAtStart) return UnlockResult.NotUnlockable;
            if (IsOnIsland(definition.building)) return UnlockResult.AlreadyOnIsland;
            if (CompletedWaves < definition.unlockAfterWave) return UnlockResult.NotReachedYet;
            if (Phase != GamePhase.AwaitingWave || !HasNextWave) return UnlockResult.NotAllowedNow; // between waves only (WR6)
            if (Coins < Math.Max(0, definition.unlockCost)) return UnlockResult.NotEnoughCoins;
            return UnlockResult.Unlocked;
        }

        private void AddBuilding(BuildingDefinition definition, bool hasWorker)
        {
            var building = new BuildingRuntime(definition) { HasWorker = hasWorker };
            _buildings[(int)definition.building] = building;

            // Keep config order, so the panels list the needs the same way before and after an unlock.
            int index = 0;
            while (index < _buildingList.Count && Config.buildings.IndexOf(_buildingList[index].Definition) < Config.buildings.IndexOf(definition))
            {
                index++;
            }

            _buildingList.Insert(index, building);
        }

        /// <summary>
        /// Guests currently being served at a building (fills OUR-50's seat squares).
        /// Seats fill as guests arrive (OUR-34) and empty as they are served (OUR-46/47).
        /// </summary>
        public int GetSeatedCount(BuildingId building)
        {
            BuildingRuntime runtime = GetBuilding(building);
            return runtime == null ? 0 : GetNeedStatus(runtime.Need).Seated;
        }

        /// <summary>
        /// OUR-46 / OUR-47: seconds one seat of a building takes to serve one guest right now
        /// (serviceTime ÷ utilization: 12 s with a Worker, about 36 s without, with the prototype config).
        /// Energy: a running Speed Up divides it by <see cref="EnergySettings.SpeedUpFactor"/> (6 s with a Worker).
        /// Managers: a Manager divides it by <see cref="ManagerSettings.serviceMultiplier"/> (10 s with a Worker at ×1.2).
        /// </summary>
        public double GetServiceSeconds(BuildingId building)
        {
            BuildingRuntime runtime = GetBuilding(building);
            double seconds = Config.wave.GetServiceSeconds(runtime != null && runtime.HasWorker) / GetManagerFactor(runtime);
            return IsSpeedUpActive(building) && Config.energy != null ? seconds / Config.energy.SpeedUpFactor : seconds;
        }

        /// <summary>OUR-34: live numbers of a need in the current wave (all zero outside a wave).</summary>
        public NeedStatus GetNeedStatus(NeedId need) =>
            CurrentWave != null ? CurrentWave.GetNeedStatus(need) : new NeedStatus(need, 0, 0, 0, 0, 0);

        /// <summary>
        /// OUR-38 / OUR-39: state of a need and its building. <see cref="NeedState.Locked"/> when the building isn't on
        /// the island; <see cref="NeedState.Ok"/> outside a wave.
        /// </summary>
        public NeedState GetNeedState(NeedId need)
        {
            if (GetBuildingForNeed(need) == null) return NeedState.Locked;
            NeedState state = CurrentWave != null ? CurrentWave.GetState(need) : NeedState.Ok;

            // Area unlock: unlocked after the last wave, so that wave never had it; it's on the island now.
            return state == NeedState.Locked ? NeedState.Ok : state;
        }

        /// <summary>OUR-38 / OUR-39: state of a building (the state of the need it serves).</summary>
        public NeedState GetBuildingState(BuildingId building)
        {
            BuildingRuntime runtime = GetBuilding(building);
            return runtime == null ? NeedState.Locked : GetNeedState(runtime.Need);
        }

        /// <summary>OUR-33: "Next wave: Rooms 8 · Drinks 8 · Food 6" before Start Wave. Null after the last wave.</summary>
        public WaveForecast GetNextWaveForecast() => HasNextWave ? GetForecast(CompletedWaves) : null;

        /// <summary>
        /// Demand for a wave, limited to needs that have a building on the island now (WR9): an area unlock adds its
        /// need to the next waves.
        /// </summary>
        /// <remarks>Always bigger than the wave before it (<see cref="WaveProgression"/>).</remarks>
        public WaveForecast GetForecast(int waveIndex) =>
            WaveProgression.GetForecast(Config, waveIndex, need => GetBuildingForNeed(need) != null);

        /// <summary>
        /// OUR-45: Workers can be moved before the wave (AWAITING_WAVE), while the boat comes in and during the wave,
        /// including the drain after 90 s. Not while the wave resolves or on the result.
        /// </summary>
        public bool CanMoveWorkers =>
            Phase == GamePhase.AwaitingWave || Phase == GamePhase.WaveIncoming || Phase == GamePhase.WaveActive;

        /// <summary>
        /// OUR-45: moves a Worker between buildings. Free and instant, no confirmation (WR5). Workers are anonymous;
        /// with one slot per building and one fewer Worker than buildings, a move is always "pick which building to
        /// leave empty". During a wave the new speeds apply at once, also to guests already seated (OUR-46/47).
        /// The placement stays for the next waves.
        /// </summary>
        public WorkerMoveResult MoveWorker(BuildingId from, BuildingId to)
        {
            if (!CanMoveWorkers) return WorkerMoveResult.NotAllowedNow;

            BuildingRuntime source = GetBuilding(from);
            BuildingRuntime target = GetBuilding(to);
            if (source == null || target == null) return WorkerMoveResult.BuildingNotOnIsland;
            if (from == to) return WorkerMoveResult.SameBuilding;
            if (!source.HasWorker) return WorkerMoveResult.NoWorkerAtSource;
            if (target.HasWorker) return WorkerMoveResult.TargetFull;

            // The time up to now was already simulated at the old speeds; the next Tick uses the new ones.
            source.HasWorker = false;
            target.HasWorker = true;

            // OUR-39: "catching up" shows in the same moment as the move (AC2), not on the next tick.
            if (Phase == GamePhase.WaveActive) CurrentWave?.RefreshStates();

            WorkerMoved?.Invoke(from, to);
            return WorkerMoveResult.Moved;
        }

        /// <summary>OUR-27: the player starts the wave manually. AWAITING_WAVE → WAVE_INCOMING.</summary>
        public bool StartWave()
        {
            if (Phase != GamePhase.AwaitingWave || !HasNextWave)
            {
                return false;
            }

            // VIP guests: an accepted group joins this wave, on top of its ordinary guests (whose demand stays the same).
            int vipGroup = HasVipsNextWave ? VipGroupSize : 0;
            _vipOffered = false;
            VipAccepted = null;
            _unlockOffer = null; // Area unlock: starting without an answer leaves it for later (its construction site stays)
            _upgradeSuggestion = null; // OUR-51: starting the wave answers the suggestion with "later"

            WaveTime = 0;
            CurrentWave = new WaveSimulation(
                GetForecast(CompletedWaves),
                Config.wave.waveTimer,
                need => GetBuildingForNeed(need)?.Seats ?? 0,
                GetServiceSpeed,
                Config.wave,
                HasSuddenRush(CompletedWaves) ? (Func<NeedId?>)PickRushNeed : null,
                need => Config.GetBuildingForNeed(need)?.building ?? default,
                vipGroup,
                Config.vip?.arrivalTime ?? 0,
                Config.vip?.arrivalSpread ?? 0);
            CurrentWave.StateChanged += (need, from, to) => NeedStateChanged?.Invoke(need, from, to);
            CurrentWave.SuddenRushStarted += rush => SuddenRushStarted?.Invoke(rush);
            CurrentWave.SpeedUpEnded += need =>
            {
                if (GetBuildingForNeed(need) is BuildingRuntime b) SpeedUpEnded?.Invoke(b.Id);
            };
            _incomingRemaining = Config.wave.incomingDuration;
            SetPhase(_incomingRemaining > 0 ? GamePhase.WaveIncoming : GamePhase.WaveActive);
            return true;
        }

        /// <summary>Advances the game by <paramref name="deltaSeconds"/>.</summary>
        public void Tick(double deltaSeconds)
        {
            if (deltaSeconds <= 0)
            {
                return;
            }

            if (Phase == GamePhase.WaveIncoming)
            {
                _incomingRemaining -= deltaSeconds;
                if (_incomingRemaining > 0)
                {
                    return;
                }

                deltaSeconds = -_incomingRemaining;
                _incomingRemaining = 0;
                SetPhase(GamePhase.WaveActive);
            }

            if (Phase != GamePhase.WaveActive)
            {
                return;
            }

            WaveTime += deltaSeconds;

            // OUR-34: release this wave's demand evenly over the 90 s arrival phase (unit k at (k+1)·90/N s).
            // OUR-46 / OUR-47: serve seated guests at full speed with a Worker, about a third of it without.
            CurrentWave.AdvanceTo(WaveTime);

            // OUR-38 / OUR-39: each need's state (queue growing → BOTTLENECK, catching up → RECOVERING) is updated inside
            // AdvanceTo, at every event and on a 0.25 s grid; NeedStateChanged reports the changes.
            // OUR-41: after 90 s no new guests come (CurrentWave.ArrivalsClosed), but nobody leaves: the queues are
            // still served until they are empty (WR3, WR4). Nothing ends the wave on a timer.
            // OUR-35: once everyone is served, the wave resolves. The guests then walk back to the boat (Game layer)
            // and FinishResolving() completes the wave. OUR-40 tells the player.
            if (CurrentWave.IsFinished)
            {
                // Wave evaluation: Wave Satisfaction is computed only now, from every unit's wait (Build doc §4.4).
                // VIP guests: their visits are judged with the VIPs' shorter patience, in Wave Satisfaction too. The group
                // also gets its own rating, which pays the VIP reward on top of the wave's.
                SatisfactionSettings vipPatience = GetVipPatience();
                double satisfaction = WaveSatisfaction.Calculate(CurrentWave, Config.satisfaction, vipPatience);
                WaveRating rating = WaveSatisfaction.GetRating(satisfaction, Config.satisfaction);
                int gain = Config.resortValue?.GetGain(rating) ?? 0;

                // Energy: earned by finishing the wave, by its rating. Never regenerated over time.
                int energyGain = Config.energy?.GetGain(rating) ?? 0;

                // Coins (Build doc §4.8): every unit served pays, the Sudden rush's and the VIPs' too, times the rating's
                // multiplier. Everyone is always served (WR4), so only the rating changes the pay.
                int coinsGain = Config.coins?.GetGain(CurrentWave.TotalServed, rating) ?? 0;

                VipResult vip = null;
                double? vipSatisfaction = WaveSatisfaction.CalculateVip(CurrentWave, vipPatience);
                if (vipSatisfaction.HasValue)
                {
                    WaveRating vipRating = WaveSatisfaction.GetRating(vipSatisfaction.Value, Config.satisfaction);
                    vip = new VipResult(
                        CurrentWave.VipGuestCount, vipSatisfaction.Value, vipRating,
                        Config.vip.GetGain(vipRating), Config.vip.GetEnergyGain(vipRating));
                }

                LastWaveResult = new WaveResult(
                    CurrentWave.WaveIndex, CurrentWave.GuestCount, CurrentWave.TotalServed, CurrentWave.TotalUnits, WaveTime,
                    satisfaction, rating, gain,
                    WaveBreakdown.Create(CurrentWave, WaveTime, Config.satisfaction, Config.breakdown), vip, energyGain, coinsGain);
                SetPhase(GamePhase.WaveResolving);
            }
        }

        /// <summary>
        /// OUR-35: WAVE_RESOLVING → WAVE_COMPLETE. The Game layer calls it once every guest is back on the boat
        /// (or right away when there are no guest views). Counts the wave and shows its result. What the wave earned
        /// waits on the result until the player claims it (<see cref="ClaimRewards"/>).
        /// </summary>
        public bool FinishResolving()
        {
            if (Phase != GamePhase.WaveResolving) return false;

            CompletedWaves++;
            SetPhase(GamePhase.WaveComplete);
            WaveCompleted?.Invoke(LastWaveResult);
            return true;
        }

        /// <summary>
        /// OUR-29 (UI doc S4, Build doc §4.3 "WAVE_COMPLETE —player: Claim→"): the player pressed Claim Rewards on Wave
        /// Complete. Adds what the wave earned, exactly once:
        /// <list type="bullet">
        /// <item>Coins: units served × Coins per unit × the rating's multiplier;</item>
        /// <item>Resort Value: by the rating, plus the VIPs'; a weak wave adds 0, never less (it only ever grows);</item>
        /// <item>Energy: by the rating, plus the VIPs'. No cap in the prototype (Build doc §4.6).</item>
        /// </list>
        /// Then WAVE_COMPLETE → AWAITING_WAVE with the next wave's forecast. Upgrades happen in AWAITING_WAVE (the Shop and
        /// the S5 card), so UPGRADE stays unused. Area unlock (S9): a building whose wave this was is offered before the
        /// next wave (<see cref="UnlockOffer"/>). OUR-51: the worst-performing building is suggested for an upgrade
        /// (<see cref="UpgradeSuggestion"/>). Refused (false, nothing added) in any other phase, so a second claim pays
        /// nothing.
        /// </summary>
        public bool ClaimRewards()
        {
            if (Phase != GamePhase.WaveComplete) return false;

            WaveResult result = LastWaveResult;
            Coins += result?.CoinsGain ?? 0;
            ResortValue += result?.TotalResortValueGain ?? 0;
            Energy += result?.TotalEnergyGain ?? 0;

            OfferVipForNextWave();
            if (HasNextWave)
            {
                OfferUnlockForNextWave();
                _upgradeSuggestion = UpgradeCandidate?.Id;
            }
            SetPhase(GamePhase.AwaitingWave);
            return true;
        }

        /// <summary>
        /// OUR-40's name for leaving Wave Complete, from before its button became Claim Rewards: the same as
        /// <see cref="ClaimRewards"/>, so leaving the card always pays the wave.
        /// </summary>
        public bool ContinueAfterWave() => ClaimRewards();

        /// <summary>
        /// Sudden rush: whether wave <paramref name="waveIndex"/> gets one (Build doc §4.6, §4.8). Always in the rush
        /// wave (wave 2); in later waves by <see cref="WaveSettings.suddenRushChance"/>; never before the rush wave, and
        /// never in a wave that debuts a need (W4 Relax, W7 Ocean View), so two new things don't come at once.
        /// </summary>
        public bool HasSuddenRush(int waveIndex) => HasSuddenRush(Config, waveIndex, _random);

        internal static bool HasSuddenRush(GameConfig config, int waveIndex, Random random)
        {
            WaveSettings settings = config.wave;
            if (!settings.suddenRushEnabled || waveIndex < 0 || waveIndex >= config.waves.Count) return false;

            int rushWaveIndex = settings.suddenRushWave - 1;
            if (waveIndex < rushWaveIndex || IsDebutWave(config, waveIndex)) return false;
            if (waveIndex == rushWaveIndex) return true;
            return random != null && random.NextDouble() < settings.suddenRushChance;
        }

        /// <summary>
        /// A wave that debuts a need: the wave table gives it demand for a need the wave before didn't have
        /// (W4 Relax, W7 Ocean View). Read from the table, whether or not the building is built yet.
        /// </summary>
        public static bool IsDebutWave(GameConfig config, int waveIndex)
        {
            if (waveIndex <= 0 || waveIndex >= config.waves.Count) return false;
            WaveDefinition wave = config.waves[waveIndex];
            WaveDefinition previous = config.waves[waveIndex - 1];
            foreach (NeedId need in Enum.GetValues(typeof(NeedId)))
            {
                if (wave.GetDemand(need) > 0 && previous.GetDemand(need) == 0) return true;
            }

            return false;
        }

        /// <summary>
        /// VIP guests: the satisfaction rules a VIP's visit is judged by: the ordinary ones with the VIPs' shorter patience.
        /// The mood bubbles and the live bar use the same.
        /// </summary>
        public SatisfactionSettings GetVipPatience() =>
            Config.vip != null ? Config.vip.GetPatience(Config.satisfaction) : Config.satisfaction;

        /// <summary>
        /// VIP guests: whether a VIP group asks to join wave <paramref name="waveIndex"/> (the player still
        /// decides). Always before <see cref="VipSettings.firstWave"/>; never earlier. Only now and then after it: at least
        /// <see cref="VipSettings.wavesBetween"/> waves without an offer since the last one, then by <see cref="VipSettings.chance"/>.
        /// </summary>
        public bool HasVip(int waveIndex) => HasVip(Config, waveIndex, _random, _lastVipOfferWave);

        internal static bool HasVip(GameConfig config, int waveIndex, Random random, int lastOfferWave = -1)
        {
            VipSettings vip = config.vip;
            if (vip == null || !vip.enabled || waveIndex < 0 || waveIndex >= config.waves.Count) return false;

            int firstIndex = vip.firstWave - 1;
            if (waveIndex < firstIndex) return false;
            if (waveIndex == firstIndex) return true;
            if (lastOfferWave >= 0 && waveIndex - lastOfferWave <= vip.wavesBetween) return false;
            return random != null && random.NextDouble() < vip.chance;
        }

        /// <summary>Sudden rush: the need of the building that has no Worker right now (the first one, if several).</summary>
        private NeedId? PickRushNeed()
        {
            foreach (BuildingRuntime building in _buildingList)
            {
                if (!building.HasWorker) return building.Need;
            }

            return null;
        }

        /// <summary>
        /// OUR-46 / OUR-47: progress per second of a seated unit of <paramref name="need"/>, with or without a Worker,
        /// times the Manager's multiplier when the building has one. Before any Speed Up: the wave applies that on top.
        /// </summary>
        private double GetServiceSpeed(NeedId need)
        {
            BuildingRuntime runtime = GetBuildingForNeed(need);
            return runtime == null ? 0 : GetManagerFactor(runtime) / Config.wave.GetServiceSeconds(runtime.HasWorker);
        }

        private void SetPhase(GamePhase phase)
        {
            if (Phase == phase) return;
            GamePhase previous = Phase;
            Phase = phase;
            PhaseChanged?.Invoke(previous, phase);
        }
    }
}
