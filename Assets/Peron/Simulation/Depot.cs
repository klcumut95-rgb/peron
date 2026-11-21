namespace Peron.Simulation
{
    /// <summary>Bir istasyona kurulu, tek türe ait depo. Kapasite seviyeyle büyür (DepotCatalog).</summary>
    public sealed class Depot
    {
        public DepotId Id { get; }
        public StationId Station { get; }
        public TransitMode Mode { get; }
        public int Level { get; internal set; }
        public int Capacity => DepotCatalog.Get(Mode).CapacityAt(Level);
        /// <summary>Bugünkü ağdan devralındı (bedava); kaldırınca iade 0.</summary>
        public bool Inherited { get; internal set; }

        internal Depot(DepotId id, StationId station, TransitMode mode)
        {
            Id = id; Station = station; Mode = mode; Level = 1;
        }
    }

    public enum FleetResult
    {
        Ok, NotEnoughMoney, DepotFull, AlreadyExists, NotFound, NotEmpty, MaxLevel, NotIdle, WrongMode, NotServed,
        InvalidCount
    }
}
