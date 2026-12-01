using System;
using System.Collections.Generic;
using System.Linq;

namespace Peron.Simulation
{
    public enum CouncilFactor { Value, Debt, Support, Load }

    /// <summary>Oylama sonucu. Objections: en büyük iki eksik (ratio ≥ StrongRatio ise boş, StrongSupport true).</summary>
    public sealed record CouncilVerdict(int Yes, int No, bool Passed, double Ratio, IReadOnlyList<CouncilFactor> Objections,
        bool StrongSupport);

    /// <summary>
    /// Belediye meclisi: 31 üye, 16 oyla kabul. Onay oranı deterministik bir formüldür; sunum kartındaki eğilim
    /// gerçek sonuçtur (sürpriz ret yok). Sayılar ilk dengedir (tasarım §5.4).
    /// </summary>
    public static class Council
    {
        public const int Members = 31, Majority = 16;
        public const double Base = 0.20, SupportWeight = 0.40, ValueWeight = 0.45, DebtPenalty = 0.30,
            LoadPerProject = 0.04, StrongRatio = 0.7, ObjectionThreshold = 0.05;
        public const long DebtFloor = -10_000_000_000;

        /// <summary>V*: milyar ₺ başına ek günlük yolcu; İstanbul bugünkü ağındaki açık hatların medyanı
        /// (Council_ValueAnchor_MatchesIstanbulMedian ile ayarlanır).</summary>
        public const double ValueAnchor = 4435;

        /// <param name="constructionsIncludingThis">Oylanan proje dahil inşaattaki proje sayısı.</param>
        public static CouncilVerdict Evaluate(double support, long expectedExtraRiders, long cost, long balance,
            long remainingCommitments, int constructionsIncludingThis)
        {
            double supportTerm = SupportWeight * Clamp01(support / 100.0);
            double valueTerm = cost <= 0
                ? ValueWeight
                : ValueWeight * Clamp01(Math.Max(0, expectedExtraRiders) / (cost / 1e9) / ValueAnchor);
            double after = (double)balance - remainingCommitments - cost;
            double debtTerm = after >= 0 ? 0
                : after <= DebtFloor ? -DebtPenalty
                : -DebtPenalty * (after / DebtFloor);
            double loadTerm = -LoadPerProject * Math.Max(0, constructionsIncludingThis - 2);

            double ratio = Clamp01(Base + supportTerm + valueTerm + debtTerm + loadTerm);
            int yes = (int)Math.Round(Members * ratio, MidpointRounding.AwayFromZero);
            bool strong = ratio >= StrongRatio;
            var deficits = new (CouncilFactor f, double d)[]
            {
                (CouncilFactor.Value, ValueWeight - valueTerm),
                (CouncilFactor.Debt, -debtTerm),
                (CouncilFactor.Support, SupportWeight - supportTerm),
                (CouncilFactor.Load, -loadTerm),
            };
            var objections = strong
                ? Array.Empty<CouncilFactor>()
                : deficits.Where(x => x.d > ObjectionThreshold)
                    .OrderByDescending(x => x.d).ThenBy(x => (int)x.f)
                    .Take(2).Select(x => x.f).ToArray();
            return new CouncilVerdict(yes, Members - yes, yes >= Majority, ratio, objections, strong);
        }

        static double Clamp01(double v) => double.IsNaN(v) ? 0 : v < 0 ? 0 : v > 1 ? 1 : v;
    }
}
