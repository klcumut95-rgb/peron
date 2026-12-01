using System.Collections.Generic;

namespace Peron.Simulation
{
    /// <summary>Open: yolcu taşır. Construction: meclisten geçmiş proje, taksitleri ödenirken ağda durur ama
    /// talep, kapsama ve rota hesabına girmez; son taksitle Open olur.</summary>
    public enum LineStatus { Open, Construction }

    public sealed class Line
    {
        public LineId Id { get; }
        public TransitMode Mode { get; }
        public Elevation Elevation { get; }
        public IReadOnlyList<StationId> Stops { get; }
        /// <summary>Oyuncunun hedef sefer aralığı; gerçekleşen aralık filoya bağlıdır (Fleet.Service).</summary>
        public double TargetHeadwayMinutes { get; internal set; }
        /// <summary>Hat açılırken ödenen inşaat parası; ödemesiz eklenen hatlarda 0. İade bunun üzerinden hesaplanır.</summary>
        public long PaidCost { get; internal set; }
        /// <summary>Devralınan (gerçek) hat adı; null = oyuncu hattı (etiket tür + sıra).</summary>
        public string Name { get; internal set; }
        /// <summary>Devralınan hat rengi "#RRGGBB"; null = paletten.</summary>
        public string ColorHex { get; internal set; }
        public double LengthMeters { get; }
        public LineStatus Status { get; internal set; } = LineStatus.Open;
        /// <summary>İnşaat süresi (gün) ve geçen gün; açık hatta ikisi de 0.</summary>
        public int BuildDaysTotal { get; internal set; }
        public int BuildDaysDone { get; internal set; }
        /// <summary>Hattın toplam inşaat bedeli; anında kurulan hatta PaidCost ile aynı, inşaattaki hatta taksitlerin toplamı.</summary>
        public long TotalCost { get; internal set; }
        /// <summary>Kariyer projesinin görünen adı; null = proje değil.</summary>
        public string ProjectName { get; internal set; }

        internal Line(LineId id, TransitMode mode, Elevation elevation, IReadOnlyList<StationId> stops,
            double targetHeadwayMinutes, double lengthMeters)
        {
            Id = id; Mode = mode; Elevation = elevation; Stops = stops;
            TargetHeadwayMinutes = targetHeadwayMinutes; LengthMeters = lengthMeters;
        }
    }
}
