using System;
using System.Collections.Generic;

namespace ResortEmpire.Core
{
    /// <summary>
    /// Wave Complete breakdown "What went well / Needs improvement" (UI doc S4, Build doc AC6), computed once at the end
    /// of the wave. Each need is scored like Wave Satisfaction, but only from its own guests. A need that reaches
    /// <see cref="WaveBreakdownSettings.wentGreatSatisfaction"/> went great. The rest need a Worker when their building
    /// served without one for most of the wave, otherwise more capacity.
    /// OUR-30: the motivation for the next upgrade is the need that was in BOTTLENECK longest (AC6), see <see cref="UpgradeNeed"/>.
    /// </summary>
    public sealed class WaveBreakdown
    {
        public static readonly WaveBreakdown Empty = new WaveBreakdown(Array.Empty<NeedId>(), Array.Empty<NeedId>(), Array.Empty<NeedId>());

        public WaveBreakdown(
            IReadOnlyList<NeedId> wentGreat, IReadOnlyList<NeedId> needsWorker, IReadOnlyList<NeedId> needsCapacity,
            NeedId? upgradeNeed = null, double upgradeBottleneckSeconds = 0)
        {
            UpgradeNeed = upgradeNeed;
            UpgradeBottleneckSeconds = upgradeNeed.HasValue ? Math.Max(0, upgradeBottleneckSeconds) : 0;
            WentGreat = wentGreat ?? Array.Empty<NeedId>();
            NeedsWorker = needsWorker ?? Array.Empty<NeedId>();
            NeedsCapacity = needsCapacity ?? Array.Empty<NeedId>();
        }

        /// <summary>Needs whose guests were happy enough, in the wave's need order.</summary>
        public IReadOnlyList<NeedId> WentGreat { get; }

        /// <summary>Needs below the bar whose building served without a Worker for most of the wave.</summary>
        public IReadOnlyList<NeedId> NeedsWorker { get; }

        /// <summary>Needs below the bar that had a Worker most of the time: their building needs more capacity.</summary>
        public IReadOnlyList<NeedId> NeedsCapacity { get; }

        /// <summary>
        /// OUR-30: the need whose building should get more seats next, the one that was in BOTTLENECK longest (AC6).
        /// Ties go to the first need in the wave's order. Null when no need was in BOTTLENECK.
        /// </summary>
        public NeedId? UpgradeNeed { get; }

        /// <summary>OUR-51: seconds of wave time <see cref="UpgradeNeed"/> spent in BOTTLENECK; 0 when there is none.</summary>
        public double UpgradeBottleneckSeconds { get; }

        /// <summary>The breakdown of a finished <paramref name="wave"/> that lasted <paramref name="duration"/> seconds.</summary>
        public static WaveBreakdown Create(WaveSimulation wave, double duration, SatisfactionSettings satisfaction, WaveBreakdownSettings settings)
        {
            if (wave == null || satisfaction == null || settings == null) return Empty;

            var wentGreat = new List<NeedId>();
            var needsWorker = new List<NeedId>();
            var needsCapacity = new List<NeedId>();
            NeedId? upgradeNeed = null;
            double longestBottleneck = 0;
            foreach (NeedId need in wave.Needs)
            {
                double bottleneckSeconds = wave.GetBottleneckSeconds(need);
                if (bottleneckSeconds > longestBottleneck + 1e-6)
                {
                    upgradeNeed = need;
                    longestBottleneck = bottleneckSeconds;
                }

                if (GetNeedSatisfaction(wave, need, satisfaction) + 1e-6 >= settings.wentGreatSatisfaction) wentGreat.Add(need);
                else if (duration > 0 && wave.GetSlowServiceSeconds(need) / duration > settings.noWorkerShare) needsWorker.Add(need);
                else needsCapacity.Add(need);
            }

            return new WaveBreakdown(wentGreat, needsWorker, needsCapacity, upgradeNeed, longestBottleneck);
        }

        /// <summary>One need's satisfaction in %: the Wave Satisfaction formula over only that need's guests.</summary>
        public static double GetNeedSatisfaction(WaveSimulation wave, NeedId need, SatisfactionSettings satisfaction)
        {
            var delays = new List<(NeedId, double)>();
            foreach (double delay in wave.GetDelays(need)) delays.Add((need, delay));
            return WaveSatisfaction.Calculate(delays, satisfaction);
        }
    }
}
