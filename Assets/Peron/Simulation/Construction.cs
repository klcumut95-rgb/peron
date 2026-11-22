using System;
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
            n.GetLine(id).TotalCost = cost;
            return true;
        }

        /// <summary>İnşaat süresi (gün): vapur 30; diğerleri max(30, ceil(km × gün/km)), yer altı 8, viyadük 5, yüzey 3.</summary>
        public static int BuildDays(TransitMode mode, Elevation e, double lengthMeters)
        {
            if (mode == TransitMode.Ferry) return MinBuildDays;
            double perKm = e == Elevation.Underground ? 8 : e == Elevation.Viaduct ? 5 : 3;
            return Math.Max(MinBuildDays, (int)Math.Ceiling(lengthMeters / 1000.0 * perKm - 1e-9));
        }

        public const int MinBuildDays = 30;

        /// <summary>Meclisten geçen projeyi para çekmeden inşaattaki hat olarak ekler (doğrular; geçersizse
        /// ArgumentException). Toplam maliyeti döndürür; taksitler SimulationState.AdvanceDay'de ödenir.</summary>
        public static long StartProject(TransitNetwork n, TransitMode mode, Elevation e, IReadOnlyList<StationId> stops,
            double targetHeadway, string projectName, out LineId id)
        {
            double length = n.ValidateLine(mode, e, stops, targetHeadway);
            long cost = CostCalculator.LineCost(mode, e, length, stops.Count);
            id = n.AddLine(mode, e, stops, targetHeadway);
            var l = n.GetLine(id);
            l.Status = LineStatus.Construction;
            l.TotalCost = cost;
            l.PaidCost = 0;
            l.BuildDaysTotal = BuildDays(mode, e, length);
            l.BuildDaysDone = 0;
            l.ProjectName = projectName;
            return cost;
        }

        /// <summary>Bugünkü taksit: toplam / gün; son gün kalanın tamamı (toplam tam tutar).</summary>
        public static long DailyInstalment(Line l)
        {
            if (l.Status != LineStatus.Construction || l.BuildDaysTotal <= 0) return 0;
            if (l.BuildDaysDone >= l.BuildDaysTotal - 1) return l.TotalCost - l.PaidCost;
            return l.TotalCost / l.BuildDaysTotal;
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
