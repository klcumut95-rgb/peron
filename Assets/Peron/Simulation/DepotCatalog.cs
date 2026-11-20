using System;

namespace Peron.Simulation
{
    /// <summary>
    /// Bir türün deposu. Kurulum ≈ 1,5 Standart araç; seviye 1–3, her seviye +%50 kapasite; büyütme = kurulum/2;
    /// günlük bakım seviye başına = Standart aracın günlük giderinin yarısı. Kot çarpanı yok.
    /// </summary>
    public sealed record DepotSpec(TransitMode Mode, long BuildCost, int BaseCapacity, long UpkeepPerLevelPerDay)
    {
        public const int MaxLevel = 3;

        public long UpgradeCost => BuildCost / 2;

        public int CapacityAt(int level)
        {
            if (level < 1 || level > MaxLevel) throw new ArgumentOutOfRangeException(nameof(level));
            return (int)Math.Round(BaseCapacity * Math.Pow(1.5, level - 1), MidpointRounding.AwayFromZero);
        }
    }

    public static class DepotCatalog
    {
        public static DepotSpec Get(TransitMode m)
        {
            var std = VehicleCatalog.Standard(m);
            int baseCapacity = m == TransitMode.Ferry || m == TransitMode.Funicular ? 8 : 20;
            return new DepotSpec(m, std.Price * 3 / 2, baseCapacity, std.OperatingCostPerDay / 2);
        }
    }
}
