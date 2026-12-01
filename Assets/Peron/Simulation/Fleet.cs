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
        readonly Dictionary<(int depot, string model, int line), int> _onLine = new Dictionary<(int, string, int), int>();
        /// <summary>Depo × model başına devralınan (bedava) araç sayısı; boşta ya da hatta olabilirler.</summary>
        readonly Dictionary<(int depot, string model), int> _inherited = new Dictionary<(int, string), int>();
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

        /// <summary>Bugünkü ağ: bedava, devralınmış depo kurar (Inherited; kaldırınca iade 0).</summary>
        public FleetResult GrantDepot(StationId station, TransitMode mode, out DepotId id)
        {
            id = default;
            if (!_net.HasStation(station)) return FleetResult.NotFound;
            if (TryGetDepotAt(station, mode, out _)) return FleetResult.AlreadyExists;
            id = new DepotId(_nextDepot++);
            _depots.Add(id.Value, new Depot(id, station, mode) { Inherited = true });
            _changed();
            return FleetResult.Ok;
        }

        /// <summary>Bugünkü ağ: depoyu bedava bir seviye büyütür.</summary>
        public FleetResult GrantUpgrade(DepotId id)
        {
            if (!_depots.TryGetValue(id.Value, out var d)) return FleetResult.NotFound;
            if (d.Level >= DepotSpec.MaxLevel) return FleetResult.MaxLevel;
            d.Level++;
            _changed();
            return FleetResult.Ok;
        }

        /// <summary>Bugünkü ağ: depoya bedava, devralınmış araç koyar (boşta). Satışta iade 0.</summary>
        public FleetResult GrantVehicles(DepotId id, string modelId, int count)
        {
            if (!_depots.TryGetValue(id.Value, out var d)) return FleetResult.NotFound;
            if (!VehicleCatalog.TryGet(modelId, out var spec)) return FleetResult.NotFound;
            if (spec.Mode != d.Mode) return FleetResult.WrongMode;
            if (count < 1) return FleetResult.InvalidCount;
            if (Count(id) + count > d.Capacity) return FleetResult.DepotFull;
            AddIdle(id, modelId, count);
            _inherited[(id.Value, modelId)] = Inherited(id, modelId) + count;
            _changed();
            return FleetResult.Ok;
        }

        /// <summary>Depodaki bu modelin devralınmış (bedava) araç sayısı.</summary>
        public int Inherited(DepotId id, string modelId) =>
            _inherited.TryGetValue((id.Value, modelId), out var n) ? n : 0;

        /// <summary>count aracı satınca dönecek para: önce oyuncunun aldıkları (fiyatın yarısı), sonra devralınanlar (0).</summary>
        public long SellRefund(DepotId id, string modelId, int count)
        {
            if (!VehicleCatalog.TryGet(modelId, out var spec) || count < 1) return 0;
            return spec.Price / 2 * Math.Min(count, Bought(id, modelId));
        }

        /// <summary>Depodaki bu modelin oyuncunun parayla aldığı araç sayısı.</summary>
        int Bought(DepotId id, string modelId) => Math.Max(0, CountOf(id, modelId) - Inherited(id, modelId));

        /// <summary>Yalnız boş depo kaldırılır; kurulum ücretinin yarısı iade (devralınan depoda 0).</summary>
        public FleetResult RemoveDepot(DepotId id, Treasury t)
        {
            if (!_depots.TryGetValue(id.Value, out var d)) return FleetResult.NotFound;
            if (Count(id) > 0) return FleetResult.NotEmpty;
            _depots.Remove(id.Value);
            if (!d.Inherited) t.Earn(DepotCatalog.Get(d.Mode).BuildCost / 2);
            _net.RemoveUnusedStations();   // hatsız ve depolu olmayan durak görünmez kalmasın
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

        /// <summary>Boşta aracı satar; oyuncunun aldığı araçta fiyatın yarısı, devralınanda 0 iade (önce alınanlar satılır).</summary>
        public FleetResult Sell(DepotId id, string modelId, int count, Treasury t)
        {
            if (!_depots.ContainsKey(id.Value)) return FleetResult.NotFound;
            if (!VehicleCatalog.TryGet(modelId, out var spec)) return FleetResult.NotFound;
            if (count < 1) return FleetResult.InvalidCount;
            if (Idle(id, modelId) < count) return FleetResult.NotIdle;
            int paidSold = Math.Min(count, Bought(id, modelId));
            int freeSold = count - paidSold;
            long refund = spec.Price / 2 * paidSold;
            AddIdle(id, modelId, -count);
            if (freeSold > 0)
            {
                int left = Inherited(id, modelId) - freeSold;
                if (left > 0) _inherited[(id.Value, modelId)] = left;
                else _inherited.Remove((id.Value, modelId));
            }
            if (refund > 0) t.Earn(refund);
            _changed();
            return FleetResult.Ok;
        }

        public int Idle(DepotId id, string modelId) => _idle.TryGetValue((id.Value, modelId), out var n) ? n : 0;

        public int OnLine(DepotId id, LineId line, string modelId) =>
            _onLine.TryGetValue((id.Value, modelId, line.Value), out var n) ? n : 0;

        /// <summary>Depodaki bu modelin tüm araçları (boşta + hatlarda).</summary>
        int CountOf(DepotId id, string modelId) =>
            Idle(id, modelId) + _onLine.Where(kv => kv.Key.depot == id.Value && kv.Key.model == modelId).Sum(kv => kv.Value);

        /// <summary>Tüm depolardan hatlara atanmış araç sayısı.</summary>
        public int AssignedTotal => _onLine.Values.Sum();

        /// <summary>Depoya kayıtlı tüm araçlar (boşta + hatlarda).</summary>
        public int Count(DepotId id) =>
            _idle.Where(kv => kv.Key.depot == id.Value).Sum(kv => kv.Value)
            + _onLine.Where(kv => kv.Key.depot == id.Value).Sum(kv => kv.Value);

        /// <summary>Hattın duraklarındaki, hatla aynı türde depolar.</summary>
        public IEnumerable<DepotId> DepotsServing(LineId line)
        {
            var l = _net.GetLine(line);
            return _depots.Values.Where(d => d.Mode == l.Mode && l.Stops.Contains(d.Station)).Select(d => d.Id).ToList();
        }

        /// <summary>delta &gt; 0: boşta araçları hatta verir; delta &lt; 0: hattan depoya (boşta) geri alır.</summary>
        public FleetResult Assign(DepotId id, LineId line, string modelId, int delta)
        {
            var r = CheckServes(id, line, modelId);
            if (r != FleetResult.Ok) return r;
            if (delta == 0) return FleetResult.InvalidCount;
            if (delta > 0 ? Idle(id, modelId) < delta : OnLine(id, line, modelId) < -delta) return FleetResult.NotIdle;
            AddIdle(id, modelId, -delta);
            AddOnLine(id, line, modelId, delta);
            _changed();
            return FleetResult.Ok;
        }

        /// <summary>Aynı deponun iki hattı arasında araç kaydırır.</summary>
        public FleetResult Move(DepotId id, LineId from, LineId to, string modelId, int count)
        {
            var r = CheckServes(id, from, modelId);
            if (r == FleetResult.Ok) r = CheckServes(id, to, modelId);
            if (r != FleetResult.Ok) return r;
            if (count < 1 || from == to) return FleetResult.InvalidCount;
            if (OnLine(id, from, modelId) < count) return FleetResult.NotIdle;
            AddOnLine(id, from, modelId, -count);
            AddOnLine(id, to, modelId, count);
            _changed();
            return FleetResult.Ok;
        }

        /// <summary>Hattın filodan türetilen çalışma değerleri (tüm depolardan gelen araçlar).</summary>
        public LineService Service(LineId line)
        {
            var l = _net.GetLine(line);
            if (l.Status != LineStatus.Open) return LineService.Idle();   // inşaattaki hatta araç çalışmaz
            Dictionary<string, int> models = null;
            foreach (var kv in _onLine)
            {
                if (kv.Key.line != line.Value) continue;
                models ??= new Dictionary<string, int>();
                models.TryGetValue(kv.Key.model, out var n);
                models[kv.Key.model] = n + kv.Value;
            }
            if (models == null) return LineService.Idle();
            int vehicles = 0;
            double speed = double.MaxValue, seats = 0;
            foreach (var kv in models)
            {
                var spec = VehicleCatalog.Get(kv.Key);
                vehicles += kv.Value;
                seats += (double)spec.Capacity * kv.Value;
                if (spec.SpeedKmh < speed) speed = spec.SpeedKmh;
            }
            double min = TransitNetwork.MinHeadwayMinutes(speed, l.LengthMeters, l.Stops.Count, vehicles);
            return new LineService(vehicles, speed, seats / vehicles, min, Math.Max(l.TargetHeadwayMinutes, min), models);
        }

        /// <summary>Hat silinince araçları kendi depolarına boşta döndürür.</summary>
        internal void OnLineRemoved(LineId line)
        {
            foreach (var kv in _onLine.Where(kv => kv.Key.line == line.Value).ToList())
            {
                _onLine.Remove(kv.Key);
                AddIdle(new DepotId(kv.Key.depot), kv.Key.model, kv.Value);
            }
        }

        FleetResult CheckServes(DepotId id, LineId line, string modelId)
        {
            if (!_depots.TryGetValue(id.Value, out var depot)) return FleetResult.NotFound;
            if (!_net.HasLine(line)) return FleetResult.NotFound;
            if (!VehicleCatalog.TryGet(modelId, out var spec)) return FleetResult.NotFound;
            var l = _net.GetLine(line);
            if (spec.Mode != depot.Mode || l.Mode != depot.Mode) return FleetResult.WrongMode;
            if (!l.Stops.Contains(depot.Station)) return FleetResult.NotServed;
            return FleetResult.Ok;
        }

        void AddOnLine(DepotId id, LineId line, string modelId, int delta)
        {
            var key = (id.Value, modelId, line.Value);
            int n = OnLine(id, line, modelId) + delta;
            if (n == 0) _onLine.Remove(key);
            else _onLine[key] = n;
        }

        // --- Kayıt (yalnız SaveState) ---
        internal int NextDepot => _nextDepot;
        internal IEnumerable<KeyValuePair<(int depot, string model), int>> IdleCounts => _idle;
        internal IEnumerable<KeyValuePair<(int depot, string model, int line), int>> OnLineCounts => _onLine;
        internal IEnumerable<KeyValuePair<(int depot, string model), int>> InheritedCounts => _inherited;

        internal void RestoreDepot(DepotId id, StationId station, TransitMode mode, int level, bool inherited)
        {
            if (_depots.ContainsKey(id.Value)) throw new ArgumentException("Yinelenen depo: " + id);
            if (!_net.HasStation(station)) throw new ArgumentException("Depo istasyonu yok: " + station);
            if (TryGetDepotAt(station, mode, out _)) throw new ArgumentException("Aynı yerde iki depo: " + station);
            if (level < 1 || level > DepotSpec.MaxLevel) throw new ArgumentException("Depo seviyesi: " + level);
            _depots.Add(id.Value, new Depot(id, station, mode) { Level = level, Inherited = inherited });
        }

        internal void RestoreNextDepot(int next)
        {
            if (_depots.Keys.Any(k => k >= next)) throw new ArgumentException("Depo sayacı geride.");
            _nextDepot = next;
        }

        internal void RestoreIdle(int depot, string modelId, int count)
        {
            CheckRestoreCount(depot, modelId, count);
            if (!_idle.TryAdd((depot, modelId), count)) throw new ArgumentException("Yinelenen boşta kaydı.");
        }

        internal void RestoreOnLine(int depot, string modelId, int line, int count)
        {
            CheckRestoreCount(depot, modelId, count);
            var r = CheckServes(new DepotId(depot), new LineId(line), modelId);
            if (r != FleetResult.Ok) throw new ArgumentException("Hatta araç kaydı geçersiz: " + r);
            if (!_onLine.TryAdd((depot, modelId, line), count)) throw new ArgumentException("Yinelenen hatta kaydı.");
        }

        /// <summary>Boşta ve hatta kayıtlarından sonra çağrılır: devralınan sayısı o modelin araçlarını aşamaz.</summary>
        internal void RestoreInherited(int depot, string modelId, int count)
        {
            CheckRestoreCount(depot, modelId, count);
            if (count > CountOf(new DepotId(depot), modelId)) throw new ArgumentException("Devralınan araç fazla.");
            if (!_inherited.TryAdd((depot, modelId), count)) throw new ArgumentException("Yinelenen devralınan kaydı.");
        }

        /// <summary>Geri kurma sonu: hiçbir depo kapasitesini aşmaz.</summary>
        internal void CheckRestored()
        {
            foreach (var d in _depots.Values)
                if (Count(d.Id) > d.Capacity) throw new ArgumentException("Depo kapasitesi aşılmış: " + d.Id);
        }

        void CheckRestoreCount(int depot, string modelId, int count)
        {
            if (!_depots.TryGetValue(depot, out var d)) throw new ArgumentException("Depo yok: " + depot);
            if (!VehicleCatalog.TryGet(modelId, out var spec)) throw new ArgumentException("Model yok: " + modelId);
            if (spec.Mode != d.Mode) throw new ArgumentException("Model türü depoya uymuyor: " + modelId);
            if (count < 1) throw new ArgumentException("Araç sayısı: " + count);
        }

        /// <summary>Tüm araçların (boşta dahil) günlük gideri + depo bakımı (seviye × bakım).</summary>
        public long DailyCost()
        {
            long total = 0;
            foreach (var kv in _idle) total += VehicleCatalog.Get(kv.Key.model).OperatingCostPerDay * kv.Value;
            foreach (var kv in _onLine) total += VehicleCatalog.Get(kv.Key.model).OperatingCostPerDay * kv.Value;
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
