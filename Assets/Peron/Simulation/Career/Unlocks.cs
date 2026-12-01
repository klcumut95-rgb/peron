using System;
using System.Collections.Generic;

namespace Peron.Simulation
{
    /// <summary>Kariyer kilitleri (kayıt başına): açık türler yeni hat çizmeye, açık kademeler araç satın almaya izin verir.
    /// Kilit mevcut hatları ve elde olan araçları etkilemez. Serbest oyunda SimulationState.Unlocks null'dır.</summary>
    public sealed class Unlocks
    {
        public static readonly TransitMode[] StartModes =
            { TransitMode.Metro, TransitMode.Metrobus, TransitMode.CommuterRail, TransitMode.Ferry };
        public static readonly VehicleTier[] StartTiers = { VehicleTier.Economy, VehicleTier.Standard };

        readonly HashSet<TransitMode> _modes;
        readonly HashSet<VehicleTier> _tiers;

        public IReadOnlyCollection<TransitMode> Modes => _modes;
        public IReadOnlyCollection<VehicleTier> Tiers => _tiers;

        public Unlocks(IEnumerable<TransitMode> modes, IEnumerable<VehicleTier> tiers)
        {
            _modes = new HashSet<TransitMode>(modes ?? throw new ArgumentNullException(nameof(modes)));
            _tiers = new HashSet<VehicleTier>(tiers ?? throw new ArgumentNullException(nameof(tiers)));
        }

        public static Unlocks All() => new Unlocks((TransitMode[])Enum.GetValues(typeof(TransitMode)),
            (VehicleTier[])Enum.GetValues(typeof(VehicleTier)));

        public static Unlocks CareerStart() => new Unlocks(StartModes, StartTiers);

        public bool IsModeOpen(TransitMode m) => _modes.Contains(m);

        public bool IsModelOpen(string modelId) =>
            VehicleCatalog.TryGet(modelId, out var spec) && _tiers.Contains(spec.Tier);

        public void Grant(IEnumerable<TransitMode> modes, IEnumerable<VehicleTier> tiers)
        {
            if (modes != null) _modes.UnionWith(modes);
            if (tiers != null) _tiers.UnionWith(tiers);
        }
    }
}
