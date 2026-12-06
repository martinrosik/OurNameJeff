using System;

namespace ResortEmpire.Core
{
    /// <summary>
    /// OUR-35: what happened in a finished wave, computed in WAVE_RESOLVING. OUR-40 shows it on Wave Complete
    /// ("Guests served 12/12").
    /// Wave evaluation: the Wave Satisfaction % and its star rating, shown on Wave Complete, and what the wave earned:
    /// Coins, Resort Value and Energy.
    /// </summary>
    public sealed class WaveResult
    {
        public WaveResult(
            int waveIndex, int guests, int unitsServed, int totalUnits, double duration, double satisfaction, WaveRating rating,
            int resortValueGain = 0, WaveBreakdown breakdown = null, VipResult vip = null, int energyGain = 0, int coinsGain = 0)
        {
            Vip = vip;
            CoinsGain = Math.Max(0, coinsGain);
            EnergyGain = Math.Max(0, energyGain);
            ResortValueGain = Math.Max(0, resortValueGain);
            Breakdown = breakdown ?? WaveBreakdown.Empty;
            WaveIndex = waveIndex;
            Guests = guests;
            UnitsServed = unitsServed;
            TotalUnits = totalUnits;
            Duration = duration;
            Satisfaction = satisfaction;
            Rating = rating;
        }

        public int WaveIndex { get; }
        public int WaveNumber => WaveIndex + 1;

        /// <summary>Guests of the wave (visual count). Everyone is always served (WR4).</summary>
        public int Guests { get; }

        /// <summary>Need units served; always equals <see cref="TotalUnits"/>, since nobody leaves (WR4).</summary>
        public int UnitsServed { get; }

        public int TotalUnits { get; }

        /// <summary>Wave time from WAVE_ACTIVE until the last unit was served, in seconds.</summary>
        public double Duration { get; }

        /// <summary>Wave Satisfaction in % (wave floor–100), from how long every unit waited (Build doc §4.4).</summary>
        public double Satisfaction { get; }

        /// <summary>Rating tier reached by <see cref="Satisfaction"/>: one star at the least, never zero.</summary>
        public WaveRating Rating { get; }

        /// <summary>
        /// Coins this wave paid (Build doc §4.8): units served × <see cref="CoinsSettings.coinsPerUnit"/> × the rating's
        /// multiplier. Every unit counts, the Sudden rush's and the VIP group's too. Never 0 for a wave with guests.
        /// </summary>
        public int CoinsGain { get; }

        /// <summary>Resort Value this wave added, from its rating. 0 or more: Resort Value never drops.</summary>
        public int ResortValueGain { get; }

        /// <summary>
        /// Energy this wave added, from its rating (<see cref="EnergySettings.gainPerRating"/>). The VIPs' Energy is in
        /// <see cref="Vip"/>. 0 or more.
        /// </summary>
        public int EnergyGain { get; }

        /// <summary>Wave Complete breakdown: which needs went great and what the others need (UI doc S4, AC6).</summary>
        public WaveBreakdown Breakdown { get; }

        /// <summary>VIP guests: how the wave's VIP group went, and its extra reward; null when the wave had none.</summary>
        public VipResult Vip { get; }

        /// <summary>Resort Value the wave added in all: its own gain plus the VIPs'.</summary>
        public int TotalResortValueGain => ResortValueGain + (Vip?.ResortValueGain ?? 0);

        /// <summary>Energy the wave added in all: its own gain plus the VIPs'.</summary>
        public int TotalEnergyGain => EnergyGain + (Vip?.EnergyGain ?? 0);
    }
}
