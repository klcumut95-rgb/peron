using System;
using System.Collections.Generic;
using System.Linq;

namespace Peron.Simulation
{
    /// <summary>
    /// Depolar ve araçlar: depo × model başına boşta sayaçları. Her işlem ya tamamen uygulanır ya da hiçbir şeyi
    /// değiştirmez (bütçe dahil). Başarılı her değişiklik ağın sürümünü artırır.
    /// </summary>
    public sealed class Fleet
    {
        readonly TransitNetwork _net;
        readonly Action _changed;
        readonly SortedDictionary<int, Depot> _depots = new SortedDictionary<int, Depot>();
        readonly Dictionary<(int depot, string model), int> _idle = new Dictionary<(int, string), int>();
        int _nextDepot;

        internal Fleet(TransitNetwork net, Action changed)
        {
            _net = net;
            _changed = changed;
        }

        public IReadOnlyCollection<Depot> Depots => _depots.Values;

        public Depot GetDepot(DepotId id) =>
            _depots.TryGetValue(id.Value, out var d) ? d : throw new KeyNotFoundException("Depo yok: " + id);

        public bool TryGetDepotAt(StationId station, TransitMode mode, out Depot depot)
        {
            depot = _depots.Values.FirstOrDefault(d => d.Station == station && d.Mode == mode);
            return depot != null;
        }

        public bool HasDepotAt(StationId station) => _depots.Values.Any(d => d.Station == station);

        public FleetResult BuildDepot(StationId station, TransitMode mode, Treasury t, out DepotId id)
        {
            id = default;
            if (!_net.HasStation(station)) return FleetResult.NotFound;
            if (TryGetDepotAt(station, mode, out _)) return FleetResult.AlreadyExists;
            if (!t.TrySpend(DepotCatalog.Get(mode).BuildCost)) return FleetResult.NotEnoughMoney;
            id = new DepotId(_nextDepot++);
            _depots.Add(id.Value, new Depot(id, station, mode));
            _changed();
            return FleetResult.Ok;
        }

        public FleetResult UpgradeDepot(DepotId id, Treasury t)
        {
            if (!_depots.TryGetValue(id.Value, out var d)) return FleetResult.NotFound;
            if (d.Level >= DepotSpec.MaxLevel) return FleetResult.MaxLevel;
            if (!t.TrySpend(DepotCatalog.Get(d.Mode).UpgradeCost)) return FleetResult.NotEnoughMoney;
            d.Level++;
            _changed();
            return FleetResult.Ok;
        }

        /// <summary>Yalnız boş depo kaldırılır; kurulum ücretinin yarısı iade.</summary>
        public FleetResult RemoveDepot(DepotId id, Treasury t)
        {
            if (!_depots.TryGetValue(id.Value, out var d)) return FleetResult.NotFound;
            if (Count(id) > 0) return FleetResult.NotEmpty;
            _depots.Remove(id.Value);
            t.Earn(DepotCatalog.Get(d.Mode).BuildCost / 2);
            _changed();
            return FleetResult.Ok;
        }

        public FleetResult Buy(DepotId id, string modelId, int count, Treasury t)
        {
            if (!_depots.TryGetValue(id.Value, out var d)) return FleetResult.NotFound;
            if (!VehicleCatalog.TryGet(modelId, out var spec)) return FleetResult.NotFound;
            if (spec.Mode != d.Mode) return FleetResult.WrongMode;
            if (count < 1) return FleetResult.InvalidCount;
            if (Count(id) + count > d.Capacity) return FleetResult.DepotFull;
            if (!t.TrySpend(spec.Price * count)) return FleetResult.NotEnoughMoney;
            AddIdle(id, modelId, count);
            _changed();
            return FleetResult.Ok;
        }

        /// <summary>Boşta aracı satar; fiyatın yarısı iade.</summary>
        public FleetResult Sell(DepotId id, string modelId, int count, Treasury t)
        {
            if (!_depots.ContainsKey(id.Value)) return FleetResult.NotFound;
            if (!VehicleCatalog.TryGet(modelId, out var spec)) return FleetResult.NotFound;
            if (count < 1) return FleetResult.InvalidCount;
            if (Idle(id, modelId) < count) return FleetResult.NotIdle;
            AddIdle(id, modelId, -count);
            t.Earn(spec.Price / 2 * count);
            _changed();
            return FleetResult.Ok;
        }

        public int Idle(DepotId id, string modelId) => _idle.TryGetValue((id.Value, modelId), out var n) ? n : 0;

        /// <summary>Depoya kayıtlı tüm araçlar (boşta + hatlarda).</summary>
        public int Count(DepotId id) => _idle.Where(kv => kv.Key.depot == id.Value).Sum(kv => kv.Value);

        /// <summary>Tüm araçların (boşta dahil) günlük gideri + depo bakımı (seviye × bakım).</summary>
        public long DailyCost()
        {
            long total = 0;
            foreach (var kv in _idle) total += VehicleCatalog.Get(kv.Key.model).OperatingCostPerDay * kv.Value;
            foreach (var d in _depots.Values) total += DepotCatalog.Get(d.Mode).UpkeepPerLevelPerDay * d.Level;
            return total;
        }

        void AddIdle(DepotId id, string modelId, int delta)
        {
            var key = (id.Value, modelId);
            int n = Idle(id, modelId) + delta;
            if (n == 0) _idle.Remove(key);
            else _idle[key] = n;
        }
    }
}
