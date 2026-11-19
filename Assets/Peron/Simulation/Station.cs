namespace Peron.Simulation
{
    public sealed class Station
    {
        public StationId Id { get; }
        public Float2 Position { get; }

        internal Station(StationId id, Float2 position) { Id = id; Position = position; }
    }
}
