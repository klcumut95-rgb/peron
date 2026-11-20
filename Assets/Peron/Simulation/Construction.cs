using System.Collections.Generic;

namespace Peron.Simulation
{
    public static class Construction
    {
        /// <summary>Hattı doğrular (geçersizse ArgumentException), altyapı maliyetini öder ve hattı araçsız ekler.
        /// Bütçe yetmezse false döner; ağ ve bütçe değişmez.</summary>
        public static bool TryBuildLine(TransitNetwork n, Treasury t, TransitMode mode, Elevation e,
            IReadOnlyList<StationId> stops, double targetHeadway, out LineId id)
        {
            double length = n.ValidateLine(mode, e, stops, targetHeadway);
            long cost = CostCalculator.LineCost(mode, e, length, stops.Count);
            if (!t.TrySpend(cost))
            {
                id = default;
                return false;
            }
            id = n.AddLine(mode, e, stops, targetHeadway);
            n.GetLine(id).PaidCost = cost;
            return true;
        }

        /// <summary>Hat kaldırılınca bütçeye dönen pay (yüzde).</summary>
        public const int RefundPercent = 70;

        /// <summary>Hattın kaldırılınca geri ödenecek tutarı: ödenen paranın %70'i, aşağı yuvarlanır.</summary>
        public static long Refund(Line line) => line.PaidCost * RefundPercent / 100;

        /// <summary>Hattı kaldırır (araçlar depoya boşta döner), kullanılmayan durakları siler ve iadeyi öder.
        /// Hat yoksa null döner ve hiçbir şey değişmez.</summary>
        public static long? RemoveLine(TransitNetwork n, Treasury t, LineId id)
        {
            if (!n.HasLine(id)) return null;
            long refund = Refund(n.GetLine(id));
            n.RemoveLine(id);
            n.RemoveUnusedStations();
            if (refund > 0) t.Earn(refund);
            return refund;
        }
    }
}
