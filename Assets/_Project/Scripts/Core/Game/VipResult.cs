using System;

namespace ResortEmpire.Core
{
    /// <summary>
    /// VIP guests: how the wave's VIP group went (<see cref="VipSettings"/>): their own satisfaction and rating, judged
    /// with the VIPs' shorter patience, and the extra reward they paid on top of the wave's.
    /// </summary>
    public sealed class VipResult
    {
        public VipResult(int guests, double satisfaction, WaveRating rating, int resortValueGain, int energyGain)
        {
            Guests = guests;
            Satisfaction = satisfaction;
            Rating = rating;
            ResortValueGain = Math.Max(0, resortValueGain);
            EnergyGain = Math.Max(0, energyGain);
        }

        /// <summary>VIP guests in the wave.</summary>
        public int Guests { get; }

        /// <summary>The VIPs' satisfaction in %, judged with the VIP patience.</summary>
        public double Satisfaction { get; }

        /// <summary>The VIPs' rating (same thresholds as a wave), one star at the least.</summary>
        public WaveRating Rating { get; }

        /// <summary>Extra Resort Value the VIPs added (<see cref="VipSettings.resortValueGainPerRating"/>). 0 or more.</summary>
        public int ResortValueGain { get; }

        /// <summary>Extra Energy the VIPs added (<see cref="VipSettings.energyGainPerRating"/>). 0 or more.</summary>
        public int EnergyGain { get; }
    }
}
