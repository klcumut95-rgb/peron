using System.Collections.Generic;
using System.Linq;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>Depo panelinde bir hat satırı: bu depodan o hatta verilmiş modeller.</summary>
    public sealed class DepotLineRow
    {
        public LineId Line { get; }
        public IReadOnlyList<(string modelId, int count)> Models { get; }
        public DepotLineRow(LineId line, IReadOnlyList<(string modelId, int count)> models) { Line = line; Models = models; }
    }

    /// <summary>Depo panelinde bir model satırı: katalog değerleri ve depodaki boşta sayı.</summary>
    public sealed class DepotModelRow
    {
        public VehicleModelSpec Spec { get; }
        public int Idle { get; }
        /// <summary>Kariyer kilidinde: satın alınamaz (satış serbest).</summary>
        public bool Locked { get; }
        /// <summary>Kilidi açan bölüm (Locked değilse ya da bilinmiyorsa -1).</summary>
        public int UnlockChapter { get; }
        public DepotModelRow(VehicleModelSpec spec, int idle, bool locked = false, int unlockChapter = -1)
        {
            Spec = spec; Idle = idle; Locked = locked; UnlockChapter = locked ? unlockChapter : -1;
        }
    }

    /// <summary>Depo panelinin gösterdiği değerler.</summary>
    public sealed class DepotPanelModel
    {
        public DepotId Id { get; private set; }
        public TransitMode Mode { get; private set; }
        public StationId Station { get; private set; }
        /// <summary>Oyuncuya gösterilen depo numarası (1'den başlar).</summary>
        public int Number { get; private set; }
        public int Level { get; private set; }
        public int Count { get; private set; }
        public int Capacity { get; private set; }
        public bool CanUpgrade { get; private set; }
        public long UpgradeCost { get; private set; }
        public bool CanRemove { get; private set; }
        /// <summary>Bu istasyondan geçen, depoyla aynı türdeki hatlar (id sırasıyla).</summary>
        public IReadOnlyList<DepotLineRow> Lines { get; private set; }
        /// <summary>Türün 3 modeli, katalog sırasıyla.</summary>
        public IReadOnlyList<DepotModelRow> Models { get; private set; }

        /// <summary>state: kariyer kilitleri için (null = kilit yok).</summary>
        public static DepotPanelModel From(Fleet f, TransitNetwork n, DepotId id, SimulationState state = null)
        {
            var d = f.GetDepot(id);
            var spec = DepotCatalog.Get(d.Mode);
            var models = VehicleCatalog.ForMode(d.Mode);
            int count = f.Count(id);
            return new DepotPanelModel
            {
                Id = id,
                Mode = d.Mode,
                Station = d.Station,
                Number = id.Value + 1,
                Level = d.Level,
                Count = count,
                Capacity = d.Capacity,
                CanUpgrade = d.Level < DepotSpec.MaxLevel,
                UpgradeCost = spec.UpgradeCost,
                CanRemove = count == 0,
                Lines = n.Lines
                    .Where(l => l.Mode == d.Mode && l.Stops.Contains(d.Station))
                    .OrderBy(l => l.Id.Value)
                    .Select(l => new DepotLineRow(l.Id, models
                        .Where(m => f.OnLine(id, l.Id, m.Id) > 0)
                        .Select(m => (m.Id, f.OnLine(id, l.Id, m.Id)))
                        .ToList()))
                    .ToList(),
                Models = models.Select(m => new DepotModelRow(m, f.Idle(id, m.Id), !CareerRules.CanBuy(state, m.Id),
                    CareerRules.UnlockChapter(state, m.Id))).ToList(),
            };
        }
    }
}
