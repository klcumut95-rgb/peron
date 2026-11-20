using System;
using System.Collections.Generic;
using System.Linq;

namespace Peron.Simulation
{
    public enum VehicleTier { Economy, Standard, Large, Fast }

    /// <summary>Bir araç modeli. Para tam ₺. Görünen ad strings.csv'de NameKey ile.</summary>
    public sealed record VehicleModelSpec(string Id, TransitMode Mode, VehicleTier Tier, int Capacity, double SpeedKmh,
        long Price, long OperatingCostPerDay)
    {
        public string NameKey => "vehicle." + Id;
    }

    /// <summary>
    /// Tür başına 3 model (Ekonomik, Standart, Yüksek kapasiteli; banliyöde üçüncüsü Hızlı). Adlar özgün
    /// (Türkçe rüzgâr/kuş adları); gerçek üretici adı kullanılmaz. İlk denge değerleri, oyun testinde ayarlanır.
    /// </summary>
    public static class VehicleCatalog
    {
        static readonly VehicleModelSpec[] Specs =
        {
            new("metro.lodos", TransitMode.Metro, VehicleTier.Economy, 1000, 35, 80_000_000, 40_000),
            new("metro.poyraz", TransitMode.Metro, VehicleTier.Standard, 1500, 40, 120_000_000, 60_000),
            new("metro.karayel", TransitMode.Metro, VehicleTier.Large, 2200, 38, 175_000_000, 90_000),
            new("tram.serce", TransitMode.Tram, VehicleTier.Economy, 200, 18, 28_000_000, 10_000),
            new("tram.kumru", TransitMode.Tram, VehicleTier.Standard, 300, 20, 40_000_000, 15_000),
            new("tram.leylek", TransitMode.Tram, VehicleTier.Large, 420, 19, 58_000_000, 22_000),
            new("metrobus.imbat", TransitMode.Metrobus, VehicleTier.Economy, 100, 32, 5_500_000, 4_000),
            new("metrobus.meltem", TransitMode.Metrobus, VehicleTier.Standard, 150, 35, 8_000_000, 6_000),
            new("metrobus.kible", TransitMode.Metrobus, VehicleTier.Large, 200, 33, 11_500_000, 8_500),
            new("rail.turna", TransitMode.CommuterRail, VehicleTier.Economy, 1400, 45, 110_000_000, 50_000),
            new("rail.kartal", TransitMode.CommuterRail, VehicleTier.Standard, 2000, 50, 150_000_000, 70_000),
            new("rail.dogan", TransitMode.CommuterRail, VehicleTier.Fast, 2000, 62, 220_000_000, 95_000),
            new("funicular.keklik", TransitMode.Funicular, VehicleTier.Economy, 140, 13, 21_000_000, 7_000),
            new("funicular.guvercin", TransitMode.Funicular, VehicleTier.Standard, 200, 15, 30_000_000, 10_000),
            new("funicular.akbaba", TransitMode.Funicular, VehicleTier.Large, 280, 14, 42_000_000, 14_000),
            new("ferry.marti", TransitMode.Ferry, VehicleTier.Economy, 700, 23, 42_000_000, 17_000),
            new("ferry.karabatak", TransitMode.Ferry, VehicleTier.Standard, 1000, 25, 60_000_000, 25_000),
            new("ferry.albatros", TransitMode.Ferry, VehicleTier.Large, 1500, 24, 90_000_000, 37_000),
        };

        static readonly Dictionary<string, VehicleModelSpec> ById = Specs.ToDictionary(s => s.Id);
        static readonly Dictionary<TransitMode, VehicleModelSpec[]> ByMode =
            Specs.GroupBy(s => s.Mode).ToDictionary(g => g.Key, g => g.OrderBy(s => s.Tier).ToArray());

        public static IReadOnlyList<VehicleModelSpec> All => Specs;

        public static VehicleModelSpec Get(string id) =>
            id != null && ById.TryGetValue(id, out var s) ? s : throw new ArgumentOutOfRangeException(nameof(id), id);

        public static bool TryGet(string id, out VehicleModelSpec spec)
        {
            spec = null;
            return id != null && ById.TryGetValue(id, out spec);
        }

        /// <summary>Türün 3 modeli, Tier sırasıyla.</summary>
        public static IReadOnlyList<VehicleModelSpec> ForMode(TransitMode m) =>
            ByMode.TryGetValue(m, out var l) ? l : throw new ArgumentOutOfRangeException(nameof(m));

        public static VehicleModelSpec Standard(TransitMode m) => ForMode(m).First(s => s.Tier == VehicleTier.Standard);
    }
}
