using System;
using System.Collections.Generic;

namespace ResortEmpire.Core
{
    /// <summary>
    /// One wave in progress (Build doc §4.4). Created by <see cref="ResortGame.StartWave"/> and advanced to the
    /// current wave time by <see cref="ResortGame.Tick"/>.
    /// <para>
    /// <b>OUR-34 arrivals:</b> each need's demand arrives evenly over <see cref="WaveSettings.waveTimer"/>:
    /// unit k (0-based) arrives at (k + 1) × waveTimer ÷ demand, so the last unit arrives exactly when the timer
    /// runs out. Arrivals are processed in time order from a precomputed schedule, so the result never depends on
    /// the frame rate. Only needs with a building on the island spawn (WR9). An arriving unit takes a free seat,
    /// or waits in the building's FIFO queue (the arrival time is kept for waiting time and satisfaction later).
    /// Each unit's delay (arrival → served, minus a staffed service time, so a slow building counts too) is recorded
    /// when it is served (<see cref="GetDelays"/>) for the Wave Satisfaction on Wave Complete.
    /// </para>
    /// <para>
    /// <b>OUR-41 drain:</b> after the arrival timer nobody new comes, but nobody leaves either (WR4): every unit
    /// that arrived stays until it is served. <see cref="IsFinished"/> turns true once arrivals are closed and every
    /// queue and seat is empty; that ends the wave (OUR-35).
    /// </para>
    /// <para>
    /// <b>OUR-46 / OUR-47 service:</b> each seated unit's progress goes from 0 to 1 at the building's service speed
    /// (utilization ÷ serviceTime per second, read every step, so a Worker arriving or leaving changes it at once for
    /// everyone seated). A finished unit leaves its seat and the first one in the queue sits down at that moment.
    /// Arrivals and service ends are processed as one time-ordered sequence, so big and small steps give the same
    /// result.
    /// </para>
    /// <para>
    /// <b>Sudden rush</b> (Build doc §4.6): when the wave is created with a rush, at <see cref="WaveSettings.suddenRushTime"/>
    /// the building without a Worker gets <see cref="WaveSettings.suddenRushUnits"/> extra units of its need, arriving
    /// over <see cref="WaveSettings.suddenRushDuration"/> seconds on top of the wave's demand (<see cref="SuddenRush"/>).
    /// <see cref="ResortGame"/> decides which waves get one.
    /// </para>
    /// <para>
    /// <b>Energy Speed Up</b> (Build doc §4.6): <see cref="StartSpeedUp"/> makes one need's building serve faster for a
    /// while, once per wave. Its end is an event in the time-ordered sequence, so it doesn't depend on the frame rate either.
    /// </para>
    /// <para>
    /// <b>OUR-38 / OUR-39 need states:</b> each need has a <see cref="NeedState"/> (Build doc §4.4). States are
    /// checked at every event and every <see cref="StateCheckInterval"/> s of wave time (a fixed grid, never at
    /// frame times), so they don't depend on the frame rate either, and right after a Worker move
    /// (<see cref="RefreshStates"/>).
    /// </para>
    /// </summary>
    public sealed class WaveSimulation
    {
        /// <summary>Tolerance for comparing accumulated frame times against the schedule.</summary>
        private const double TimeEpsilon = 1e-6;

        /// <summary>States are re-checked at least this often (wave time), besides every event.</summary>
        public const double StateCheckInterval = 0.25;

        private readonly Dictionary<NeedId, NeedQueue> _needs = new Dictionary<NeedId, NeedQueue>();
        private readonly List<NeedQueue> _needList = new List<NeedQueue>();
        private readonly Func<NeedId, double> _serviceSpeedForNeed;
        private readonly int _bottleneckThreshold;
        private readonly double _bottleneckHysteresis;
        private double _nextStateCheck;
        private double _lastStateCheck;
        private readonly int _rushUnits;
        private readonly double _rushDuration;
        private readonly Func<NeedId?> _pickRushNeed;
        private readonly Func<NeedId, BuildingId> _buildingForNeed;

        /// <param name="forecast">Demand for the needs on the island (already filtered by WR9).</param>
        /// <param name="waveTimer">Length of the arrival phase in seconds.</param>
        /// <param name="seatsForNeed">Seats of the building that serves a need.</param>
        /// <param name="serviceSpeedForNeed">
        /// OUR-46 / OUR-47: progress per second of one seated unit of a need (utilization ÷ serviceTime). Read on every
        /// step. Null: nobody is served automatically (only <see cref="FinishService"/>).
        /// </param>
        /// <param name="settings">
        /// OUR-38 / OUR-39: bottleneck threshold and hysteresis, and the mini-event settings. Null uses the Build doc
        /// defaults of <see cref="WaveSettings"/>.
        /// </param>
        /// <param name="pickRushNeed">
        /// Sudden rush: null when this wave has none. Otherwise asked at <see cref="WaveSettings.suddenRushTime"/> which
        /// need gets it (the one whose building has no Worker then); it may answer null, and then nothing happens.
        /// </param>
        /// <param name="buildingForNeed">Sudden rush: the building that serves a need (for <see cref="SuddenRush.Building"/>).</param>
        /// <param name="vipGroup">
        /// VIP guests: how many VIP guests join this wave (0: none). Each brings one extra unit of every need in the wave,
        /// on top of its demand, arriving between <paramref name="vipArrivalTime"/> and that plus
        /// <paramref name="vipArrivalSpread"/> (VIP i at arrivalTime + i × spread ÷ group).
        /// </param>
        public WaveSimulation(
            WaveForecast forecast,
            double waveTimer,
            Func<NeedId, int> seatsForNeed,
            Func<NeedId, double> serviceSpeedForNeed = null,
            WaveSettings settings = null,
            Func<NeedId?> pickRushNeed = null,
            Func<NeedId, BuildingId> buildingForNeed = null,
            int vipGroup = 0,
            double vipArrivalTime = 0,
            double vipArrivalSpread = 0)
        {
            if (forecast == null) throw new ArgumentNullException(nameof(forecast));
            if (seatsForNeed == null) throw new ArgumentNullException(nameof(seatsForNeed));
            if (waveTimer <= 0) throw new ArgumentOutOfRangeException(nameof(waveTimer), "The arrival phase must be longer than 0 s.");

            _serviceSpeedForNeed = serviceSpeedForNeed;
            settings = settings ?? new WaveSettings();
            _bottleneckThreshold = Math.Max(1, settings.bottleneckThreshold);
            _bottleneckHysteresis = Math.Max(TimeEpsilon, settings.bottleneckHysteresis);
            _nextStateCheck = StateCheckInterval;
            _rushUnits = Math.Max(1, settings.suddenRushUnits);
            _rushDuration = Math.Max(TimeEpsilon, settings.suddenRushDuration);
            _pickRushNeed = pickRushNeed;
            _buildingForNeed = buildingForNeed;
            ScheduledRushTime = pickRushNeed != null ? Math.Max(0, settings.suddenRushTime) : double.PositiveInfinity;
            WaveIndex = forecast.WaveIndex;
            GuestCount = forecast.Guests;
            WaveTimer = waveTimer;
            foreach (NeedDemand demand in forecast.Demand)
            {
                double normalServiceSeconds = settings.GetServiceSeconds(true);
                var queue = new NeedQueue(demand.Need, demand.Units, waveTimer, seatsForNeed(demand.Need), normalServiceSeconds);
                _needs[demand.Need] = queue;
                _needList.Add(queue);
            }

            // VIP guests: their units join every need of the wave, merged into its schedule by arrival time.
            VipGuestCount = Math.Max(0, vipGroup);
            if (VipGuestCount > 0)
            {
                var times = new double[VipGuestCount];
                for (int i = 0; i < VipGuestCount; i++)
                {
                    times[i] = Math.Min(waveTimer, Math.Max(0, vipArrivalTime) + i * Math.Max(0, vipArrivalSpread) / VipGuestCount);
                }

                foreach (NeedQueue queue in _needList)
                {
                    if (queue.Total > 0) queue.AddUnits(times, vip: true);
                }

                VipArrivalTime = times[0];
            }

            ReadSpeeds();
        }

        /// <summary>VIP guests: how many VIP guests are in this wave (0: none).</summary>
        public int VipGuestCount { get; }

        /// <summary>VIP guests: whether this wave has any.</summary>
        public bool HasVips => VipGuestCount > 0;

        /// <summary>VIP guests: wave time the first VIP arrives (0 without VIPs).</summary>
        public double VipArrivalTime { get; }

        /// <summary>VIP guests: whether unit <paramref name="unit"/> (0-based, arrival order) of a need is a VIP's.</summary>
        public bool IsVipUnit(NeedId need, int unit) =>
            _needs.TryGetValue(need, out NeedQueue queue) && unit >= 0 && unit < queue.VipUnits.Count && queue.VipUnits[unit];

        /// <summary>VIP guests: the VIPs' unit indices of a need, in arrival order (VIP i's unit is the i-th).</summary>
        public IReadOnlyList<int> GetVipUnits(NeedId need)
        {
            var units = new List<int>();
            if (_needs.TryGetValue(need, out NeedQueue queue))
            {
                for (int i = 0; i < queue.VipUnits.Count; i++)
                {
                    if (queue.VipUnits[i]) units.Add(i);
                }
            }

            return units;
        }

        /// <summary>OUR-38 / OUR-39: a need changed state (need, from, to).</summary>
        public event Action<NeedId, NeedState, NeedState> StateChanged;

        /// <summary>Sudden rush: it started (at <see cref="SuddenRush.StartTime"/>).</summary>
        public event Action<SuddenRush> SuddenRushStarted;

        /// <summary>Sudden rush: when it is due (infinity when this wave has none or it already started).</summary>
        public double ScheduledRushTime { get; private set; }

        /// <summary>Whether this wave was created with a Sudden rush (it may not have started yet).</summary>
        public bool HasRushPlanned => _pickRushNeed != null;

        /// <summary>Sudden rush once it has started; null before, or when the wave has none.</summary>
        public SuddenRush SuddenRush { get; private set; }

        /// <summary>
        /// OUR-38 / OUR-39: the need's state. <see cref="NeedState.Locked"/> for a need that isn't in this wave
        /// (its building isn't on the island).
        /// </summary>
        public NeedState GetState(NeedId need) => _needs.TryGetValue(need, out NeedQueue queue) ? queue.State : NeedState.Locked;

        /// <summary>Seconds of wave time the need has spent in BOTTLENECK (AC6 recommends the upgrade for the longest one).</summary>
        public double GetBottleneckSeconds(NeedId need) => _needs.TryGetValue(need, out NeedQueue queue) ? queue.BottleneckSeconds : 0;

        /// <summary>
        /// Wave Complete breakdown: seconds of wave time the need's building served slower than a staffed one, i.e.
        /// without a Worker (0 for a need that isn't in this wave).
        /// </summary>
        public double GetSlowServiceSeconds(NeedId need) => _needs.TryGetValue(need, out NeedQueue queue) ? queue.SlowServiceSeconds : 0;

        /// <summary>
        /// OUR-39: re-reads the service speeds and re-checks every state now. Called right after a Worker move, so
        /// "catching up" shows in the same moment as the player's decision (AC2), not on the next tick.
        /// </summary>
        public void RefreshStates()
        {
            ReadSpeeds();
            CheckStates();
        }

        /// <summary>Energy Speed Up: a need's Speed Up ran out (its building serves at its normal speed again).</summary>
        public event Action<NeedId> SpeedUpEnded;

        /// <summary>
        /// Energy Speed Up (Build doc §4.6): from now on, seated units of <paramref name="need"/> progress
        /// <paramref name="factor"/> times faster for <paramref name="duration"/> seconds of wave time, then at their normal
        /// speed again. Like a Worker move, the change applies at once to guests already seated. Once per need per wave.
        /// <see cref="ResortGame.SpeedUp"/> checks the rest (Energy, overload).
        /// </summary>
        /// <returns>False for a need that isn't in this wave, or one that already had its Speed Up.</returns>
        internal bool StartSpeedUp(NeedId need, double factor, double duration)
        {
            if (!_needs.TryGetValue(need, out NeedQueue queue) || queue.SpeedUpUsed || factor <= 0 || duration <= 0) return false;
            queue.StartSpeedUp(Time, factor, duration);
            CheckStates(); // "catching up" can show in the same moment as the tap, like after a Worker move
            return true;
        }

        /// <summary>Energy Speed Up: the need already had its one Speed Up in this wave (running or over).</summary>
        public bool HasUsedSpeedUp(NeedId need) => _needs.TryGetValue(need, out NeedQueue queue) && queue.SpeedUpUsed;

        /// <summary>Energy Speed Up: one runs on this need right now.</summary>
        public bool IsSpeedUpActive(NeedId need) => _needs.TryGetValue(need, out NeedQueue queue) && queue.SpeedUpActive;

        /// <summary>Energy Speed Up: seconds of wave time left of the running one (0 when none runs).</summary>
        public double GetSpeedUpRemaining(NeedId need) =>
            _needs.TryGetValue(need, out NeedQueue queue) && queue.SpeedUpActive ? Math.Max(0, queue.SpeedUpEnd - Time) : 0;

        /// <summary>Progress per second of one seated unit of <paramref name="need"/> right now, Speed Up included (0 if not in this wave).</summary>
        public double GetServiceSpeed(NeedId need) => _needs.TryGetValue(need, out NeedQueue queue) ? queue.Speed : 0;

        public int WaveIndex { get; }
        public int WaveNumber => WaveIndex + 1;


        /// <summary>Guests shown arriving (visual; each carries about 2 of the need units). See <see cref="GuestPlan"/>.</summary>
        public int GuestCount { get; }

        /// <summary>Length of the arrival phase (90 s by default).</summary>
        public double WaveTimer { get; }

        /// <summary>Wave time the simulation has been advanced to.</summary>
        public double Time { get; private set; }

        /// <summary>
        /// True once the arrival timer has run out and every unit has arrived. No more guests come; the queues
        /// still have to be served (OUR-41).
        /// </summary>
        public bool ArrivalsClosed
        {
            get
            {
                if (Time < WaveTimer - TimeEpsilon) return false;
                foreach (NeedQueue need in _needList)
                {
                    if (need.Arrived < need.Total) return false;
                }

                return true;
            }
        }

        /// <summary>
        /// OUR-41 / OUR-35: arrivals are closed and every unit has been served (no queue, no seated guest). The wave
        /// may end. Nobody is ever sent away, so a wave only finishes by serving everyone (WR3, WR4, AC3).
        /// </summary>
        public bool IsFinished
        {
            get
            {
                if (!ArrivalsClosed) return false;
                foreach (NeedQueue need in _needList)
                {
                    if (need.Seated > 0 || need.Waiting.Count > 0) return false;
                }

                return true;
            }
        }

        /// <summary>Units served so far over every need.</summary>
        public int TotalServed
        {
            get
            {
                int served = 0;
                foreach (NeedQueue need in _needList) served += need.Served;
                return served;
            }
        }

        /// <summary>Units in the whole wave over every need.</summary>
        public int TotalUnits
        {
            get
            {
                int total = 0;
                foreach (NeedQueue need in _needList) total += need.Total;
                return total;
            }
        }

        /// <summary>
        /// One seated unit of <paramref name="need"/> is done: it leaves its seat, <see cref="NeedStatus.Served"/>
        /// goes up, and the first unit in the queue sits down at once (first come, first served).
        /// <para><see cref="AdvanceTo"/> does this when a unit's progress reaches 1; tests may call it directly.</para>
        /// </summary>
        /// <returns>False when nobody of that need is seated.</returns>
        internal bool FinishService(NeedId need)
        {
            if (!_needs.TryGetValue(need, out NeedQueue queue) || !queue.FinishService(Time)) return false;
            CheckStates();
            return true;
        }

        /// <summary>Needs that take part in this wave (the ones with a building on the island).</summary>
        public IEnumerable<NeedId> Needs
        {
            get
            {
                foreach (NeedQueue need in _needList) yield return need.Need;
            }
        }

        /// <summary>
        /// Wave Satisfaction: the delay of each unit of a need that has been served (arrival → served, minus a staffed
        /// service time, in seconds), in the order they were served. Empty for a need that isn't in this wave.
        /// </summary>
        public IReadOnlyList<double> GetDelays(NeedId need) =>
            _needs.TryGetValue(need, out NeedQueue queue) ? queue.Delays : (IReadOnlyList<double>)Array.Empty<double>();

        /// <summary>
        /// Guest mood bubbles: the delay of unit <paramref name="unit"/> (0-based, arrival order) of a need: its wait for
        /// a seat plus however much longer than a staffed service its service took. Units sit down first come, first
        /// served and every seated unit progresses at the same speed, so the n-th delay recorded is unit n's. False
        /// while the unit hasn't been served yet, or for a need that isn't in this wave.
        /// </summary>
        public bool TryGetDelay(NeedId need, int unit, out double delaySeconds)
        {
            delaySeconds = 0;
            if (unit < 0 || !_needs.TryGetValue(need, out NeedQueue queue) || unit >= queue.Delays.Count) return false;
            delaySeconds = queue.Delays[unit];
            return true;
        }

        /// <summary>Arrival time of unit <paramref name="index"/> (0-based) of a need.</summary>
        public double GetArrivalTime(NeedId need, int index) => Get(need).ArrivalTimes[index];

        /// <summary>Units of a need in this wave (0 for a need that isn't in it).</summary>
        public int GetTotal(NeedId need) => _needs.TryGetValue(need, out NeedQueue queue) ? queue.Total : 0;

        /// <summary>Live numbers of one need. All zero for a need that isn't in this wave.</summary>
        public NeedStatus GetNeedStatus(NeedId need)
        {
            return _needs.TryGetValue(need, out NeedQueue queue)
                ? new NeedStatus(need, queue.Total, queue.Arrived, queue.Waiting.Count, queue.Seated, queue.Served)
                : new NeedStatus(need, 0, 0, 0, 0, 0);
        }

        /// <summary>Arrival times of the units waiting for a seat, oldest first.</summary>
        public IReadOnlyCollection<double> GetWaitingArrivalTimes(NeedId need) =>
            _needs.TryGetValue(need, out NeedQueue queue) ? queue.Waiting : (IReadOnlyCollection<double>)Array.Empty<double>();

        /// <summary>Advances the wave to <paramref name="waveTime"/> (seconds since WAVE_ACTIVE began).</summary>
        public void AdvanceTo(double waveTime)
        {
            if (waveTime <= Time) return;

            ReadSpeeds();

            // OUR-34 + OUR-46/47: jump from event to event (the next arrival or service end over every need), so the
            // result never depends on the step size. OUR-38/39: states are checked at every event and on a fixed
            // 0.25 s grid of wave time.
            while (true)
            {
                double next = Math.Min(Math.Min(waveTime, _nextStateCheck), ScheduledRushTime);
                foreach (NeedQueue need in _needList)
                {
                    // Energy Speed Up: its end is an event too, so a step never runs past it at the boosted speed.
                    next = Math.Min(next, Math.Min(need.NextEventTime(Time), need.SpeedUpEnd));
                }

                foreach (NeedQueue need in _needList) need.Progress(next - Time);
                Time = next;

                bool any = false;
                foreach (NeedQueue need in _needList) any |= need.ProcessDueEvents(Time);
                foreach (NeedQueue need in _needList)
                {
                    if (need.EndSpeedUpIfDue(Time))
                    {
                        any = true;
                        SpeedUpEnded?.Invoke(need.Need);
                    }
                }

                // Sudden rush: after this moment's arrivals and service ends.
                if (Time >= ScheduledRushTime - TimeEpsilon)
                {
                    ScheduledRushTime = double.PositiveInfinity;
                    StartRush();
                    any = true;
                }

                bool gridCheck = Time >= _nextStateCheck - TimeEpsilon;
                if (gridCheck) _nextStateCheck += StateCheckInterval;
                if (any || gridCheck) CheckStates();

                if (!any && !gridCheck && Time >= waveTime) break;
            }

            Time = waveTime;
        }

        /// <summary>
        /// Sudden rush: adds <see cref="WaveSettings.suddenRushUnits"/> units to the need whose building has no Worker,
        /// arriving evenly over the next <see cref="WaveSettings.suddenRushDuration"/> seconds (Build doc §4.6).
        /// </summary>
        private void StartRush()
        {
            NeedId? need = _pickRushNeed?.Invoke();
            if (need == null || !_needs.TryGetValue(need.Value, out NeedQueue target)) return;

            var times = new double[_rushUnits];
            for (int i = 0; i < _rushUnits; i++) times[i] = Time + (i + 1) * _rushDuration / _rushUnits;
            target.AddUnits(times);

            BuildingId building = _buildingForNeed != null ? _buildingForNeed(target.Need) : default;
            SuddenRush = new SuddenRush(target.Need, building, Time, _rushUnits, _rushDuration);
            SuddenRushStarted?.Invoke(SuddenRush);
        }

        private void ReadSpeeds()
        {
            foreach (NeedQueue need in _needList)
            {
                need.BaseSpeed = _serviceSpeedForNeed != null ? Math.Max(0, _serviceSpeedForNeed(need.Need)) : 0;
            }
        }

        /// <summary>OUR-38 / OUR-39: the state machine of Build doc §4.4, for every need at the current wave time.</summary>
        private void CheckStates()
        {
            foreach (NeedQueue need in _needList)
            {
                need.LogQueue(Time, _bottleneckHysteresis);
                if (need.State == NeedState.Bottleneck) need.BottleneckSeconds += Time - _lastStateCheck;

                // Follow the transitions until the state is stable (e.g. BOTTLENECK -> RECOVERING -> SATISFIED at the
                // last service), raising an event for each step.
                for (int step = 0; step < 4; step++)
                {
                    NeedState next = NextState(need);
                    if (next == need.State) break;
                    NeedState from = need.State;
                    need.State = next;
                    StateChanged?.Invoke(need.Need, from, next);
                }
            }

            _lastStateCheck = Time;
        }

        private NeedState NextState(NeedQueue need)
        {
            int waiting = need.Waiting.Count;
            bool arrivalsClosed = need.Arrived >= need.Total && Time >= WaveTimer - TimeEpsilon;
            bool done = arrivalsClosed && waiting == 0 && need.Seated == 0;

            // "Rastie >= hysteresis": the queue is longer now than it was hysteresis seconds ago.
            bool growing = waiting > need.WaitingAt(Time - _bottleneckHysteresis);

            // OUR-39: catching up = the building serves faster than guests arrive right now (seats x speed versus
            // demand / waveTimer while arrivals are open, 0 after). Reacts at once to a Worker move.
            double arrivalRate = need.Arrived < need.Total ? need.Total / WaveTimer : 0;
            bool catchingUp = need.Seats * need.Speed > arrivalRate + TimeEpsilon;

            switch (need.State)
            {
                case NeedState.Ok:
                    if (done) return NeedState.Satisfied;
                    return waiting > _bottleneckThreshold && growing ? NeedState.Bottleneck : NeedState.Ok;

                case NeedState.Bottleneck:
                    // Never straight to SATISFIED: it always passes RECOVERING (Build doc §4.4).
                    return catchingUp || arrivalsClosed ? NeedState.Recovering : NeedState.Bottleneck;

                case NeedState.Recovering:
                    if (done) return NeedState.Satisfied;
                    if (waiting <= _bottleneckThreshold) return NeedState.Ok;
                    return !catchingUp && growing ? NeedState.Bottleneck : NeedState.Recovering;

                default:
                    return need.State;
            }
        }

        private NeedQueue Get(NeedId need)
        {
            if (!_needs.TryGetValue(need, out NeedQueue queue))
            {
                throw new ArgumentException($"Need {need} is not part of wave {WaveNumber}.", nameof(need));
            }

            return queue;
        }

        private sealed class NeedQueue
        {
            public NeedQueue(NeedId need, int total, double waveTimer, int seats, double normalServiceSeconds)
            {
                Need = need;
                Total = Math.Max(0, total);
                Seats = Math.Max(0, seats);
                _normalServiceSeconds = Math.Max(0, normalServiceSeconds);
                for (int k = 0; k < Total; k++)
                {
                    // Steady rate demand ÷ waveTimer: unit k arrives at (k + 1) × waveTimer ÷ demand.
                    ArrivalTimes.Add((k + 1) * waveTimer / Total);
                    VipUnits.Add(false);
                }
            }

            public NeedId Need { get; }

            /// <summary>Units of the wave, plus a Sudden rush's extra ones once it started.</summary>
            public int Total { get; private set; }

            /// <summary>
            /// Sudden rush: extra units arriving at <paramref name="times"/> (all later than now). Merged into the
            /// schedule so it stays in time order; units already here keep their place.
            /// </summary>
            public void AddUnits(IReadOnlyList<double> times, bool vip = false)
            {
                foreach (double time in times)
                {
                    int index = Arrived;
                    while (index < ArrivalTimes.Count && ArrivalTimes[index] <= time) index++;
                    ArrivalTimes.Insert(index, time);
                    VipUnits.Insert(index, vip);
                    Total++;
                }
            }
            public int Seats { get; }

            /// <summary>OUR-38 / OUR-39: the need's state (Build doc §4.4).</summary>
            public NeedState State { get; set; } = NeedState.Ok;

            public double BottleneckSeconds { get; set; }

            /// <summary>Queue length after each change: (wave time, waiting), oldest first. Answers "queue 3 s ago".</summary>
            private readonly List<(double Time, int Waiting)> _queueLog = new List<(double, int)>();

            public void LogQueue(double now, double keepSeconds)
            {
                int waiting = Waiting.Count;
                int last = _queueLog.Count - 1;
                if (last >= 0 && _queueLog[last].Waiting == waiting) return;
                if (last >= 0 && _queueLog[last].Time >= now - TimeEpsilon) _queueLog[last] = (now, waiting);
                else _queueLog.Add((now, waiting));

                // Keep one entry older than the window, so WaitingAt still knows the value at its start.
                while (_queueLog.Count > 1 && _queueLog[1].Time < now - keepSeconds - 1) _queueLog.RemoveAt(0);
            }

            /// <summary>Queue length at wave time <paramref name="time"/> (0 before the first guest waited).</summary>
            public int WaitingAt(double time)
            {
                int waiting = 0;
                foreach ((double t, int w) in _queueLog)
                {
                    if (t > time + TimeEpsilon) break;
                    waiting = w;
                }

                return waiting;
            }
            public List<double> ArrivalTimes { get; } = new List<double>();

            /// <summary>VIP guests: whether each unit (same order as <see cref="ArrivalTimes"/>) is a VIP's.</summary>
            public List<bool> VipUnits { get; } = new List<bool>();
            public int Arrived { get; private set; }
            public int Seated => _remaining.Count;
            public int Served { get; private set; }

            /// <summary>Progress per second of each seated unit with a Worker or without (OUR-46 / OUR-47), before any Speed Up.</summary>
            public double BaseSpeed { get; set; }

            /// <summary>Progress per second of each seated unit right now: <see cref="BaseSpeed"/>, times the Speed Up factor while one runs.</summary>
            public double Speed => SpeedUpActive ? BaseSpeed * _speedUpFactor : BaseSpeed;

            private double _speedUpFactor = 1;

            /// <summary>Energy Speed Up: used on this need in this wave (once per building per wave).</summary>
            public bool SpeedUpUsed { get; private set; }

            /// <summary>Energy Speed Up: running now.</summary>
            public bool SpeedUpActive { get; private set; }

            /// <summary>Energy Speed Up: wave time it ends (infinity when none runs).</summary>
            public double SpeedUpEnd { get; private set; } = double.PositiveInfinity;

            public void StartSpeedUp(double now, double factor, double duration)
            {
                SpeedUpUsed = true;
                SpeedUpActive = true;
                _speedUpFactor = factor;
                SpeedUpEnd = now + duration;
            }

            /// <returns>True when a running Speed Up ended at <paramref name="now"/>.</returns>
            public bool EndSpeedUpIfDue(double now)
            {
                if (!SpeedUpActive || now < SpeedUpEnd - TimeEpsilon) return false;
                SpeedUpActive = false;
                _speedUpFactor = 1;
                SpeedUpEnd = double.PositiveInfinity;
                return true;
            }

            /// <summary>FIFO of units waiting for a seat, as their arrival times.</summary>
            public Queue<double> Waiting { get; } = new Queue<double>();

            /// <summary>Work left (1 - progress) of each seated unit, in the order they sat down.</summary>
            private readonly List<double> _remaining = new List<double>();

            /// <summary>Arrival time of each seated unit, in the same order as <see cref="_remaining"/>.</summary>
            private readonly List<double> _seatedArrivalTimes = new List<double>();

            /// <summary>A staffed building's service time: only the time beyond it counts as a delay.</summary>
            private readonly double _normalServiceSeconds;

            /// <summary>Wave Satisfaction: delay (arrival → served, minus a staffed service time) of every unit that has been served.</summary>
            private readonly List<double> _delays = new List<double>();

            public IReadOnlyList<double> Delays => _delays;

            /// <summary>Wave time of this need's next arrival or service end (infinity when there is none).</summary>
            public double NextEventTime(double now)
            {
                double next = Arrived < Total ? ArrivalTimes[Arrived] : double.PositiveInfinity;
                if (Speed > 0 && _remaining.Count > 0)
                {
                    double least = double.PositiveInfinity;
                    foreach (double r in _remaining) least = Math.Min(least, r);
                    next = Math.Min(next, now + Math.Max(0, least) / Speed);
                }

                return next;
            }

            /// <summary>Wave Complete breakdown: wave time this building served slower than a staffed one (no Worker).</summary>
            public double SlowServiceSeconds { get; private set; }

            public void Progress(double seconds)
            {
                if (seconds <= 0 || Speed <= 0) return;
                if (Speed * _normalServiceSeconds < 1 - TimeEpsilon) SlowServiceSeconds += seconds;
                double work = seconds * Speed;
                for (int i = 0; i < _remaining.Count; i++) _remaining[i] -= work;
            }

            /// <returns>True when something happened at <paramref name="now"/>.</returns>
            public bool ProcessDueEvents(double now)
            {
                bool any = false;

                // Service ends first, so a seat freed at the same moment as an arrival goes to the oldest in line.
                for (int i = 0; i < _remaining.Count;)
                {
                    if (Speed > 0 && _remaining[i] <= TimeEpsilon * Speed)
                    {
                        Serve(i, now);
                        any = true;
                    }
                    else
                    {
                        i++;
                    }
                }

                while (Arrived < Total && ArrivalTimes[Arrived] <= now + TimeEpsilon)
                {
                    Arrive(ArrivalTimes[Arrived]);
                    any = true;
                }

                return any;
            }

            public bool FinishService(double now)
            {
                if (_remaining.Count == 0) return false;
                Serve(0, now);
                return true;
            }

            /// <summary>The unit on <paramref name="seat"/> is done: its delay is recorded and the next in line sits down.</summary>
            private void Serve(int seat, double now)
            {
                _delays.Add(Math.Max(0, now - _seatedArrivalTimes[seat] - _normalServiceSeconds));
                _remaining.RemoveAt(seat);
                _seatedArrivalTimes.RemoveAt(seat);
                Served++;
                SeatNextInLine(now);
            }

            private void Arrive(double time)
            {
                Arrived++;
                if (_remaining.Count < Seats)
                {
                    _remaining.Add(1);
                    _seatedArrivalTimes.Add(time); // a free seat: no waiting (AC1b)
                }
                else
                {
                    Waiting.Enqueue(time);
                }
            }

            private void SeatNextInLine(double now)
            {
                if (Waiting.Count > 0 && _remaining.Count < Seats)
                {
                    double arrivalTime = Waiting.Dequeue();
                    _remaining.Add(1);
                    _seatedArrivalTimes.Add(arrivalTime);
                }
            }
        }
    }

    /// <summary>Live numbers of one need during a wave (read by the needs panel and building indicators).</summary>
    public readonly struct NeedStatus
    {
        public NeedStatus(NeedId need, int total, int arrived, int waiting, int seated, int served)
        {
            Need = need;
            Total = total;
            Arrived = arrived;
            Waiting = waiting;
            Seated = seated;
            Served = served;
        }

        public NeedId Need { get; }

        /// <summary>Units of this need in the whole wave.</summary>
        public int Total { get; }

        /// <summary>Units that have arrived so far.</summary>
        public int Arrived { get; }

        /// <summary>Units in the queue in front of the building.</summary>
        public int Waiting { get; }

        /// <summary>Units sitting in the building's seats.</summary>
        public int Seated { get; }

        /// <summary>
        /// Units fully served (OUR-46 / OUR-47). Each need's units are served in arrival order
        /// (first come, first served): the walking guests (GuestCrowdView) move on to their next building once
        /// <c>Served</c> has passed their unit.
        /// </summary>
        public int Served { get; }
    }
}
