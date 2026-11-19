using System;
using System.Collections.Generic;
using System.Linq;
using Peron.Simulation;

namespace Peron.Game
{
    public enum CommitResult { Built, TooFewStops, Geography, NotEnoughMoney, Invalid }

    public readonly struct DraftStop
    {
        public readonly StationId? Existing;
        public readonly Float2 Position;

        public DraftStop(StationId? existing, Float2 position)
        {
            Existing = existing;
            Position = position;
        }
    }

    /// <summary>
    /// Oyuncunun hat çizimi: tıklamalar mevcut duraklara ya da taslaktaki duraklara yapışır, ilk durağa
    /// dönmek (≥ 3 durak) halkayı kapatır. Commit atomiktir: para ya da coğrafya uymazsa ağ değişmez ve
    /// taslak korunur. Varsayılan sefer aralığı 5 dk; araç sayısı bunu sağlayan en küçük filo.
    /// </summary>
    public sealed class LineEditor
    {
        public const double DefaultHeadwayMinutes = 5;

        readonly TransitNetwork _network;
        readonly Treasury _treasury;
        readonly TerrainMask _mask;
        readonly List<DraftStop> _draft = new List<DraftStop>();

        public bool IsDrawing { get; private set; }
        public TransitMode Mode { get; private set; } = TransitMode.Metro;
        public Elevation Elevation { get; private set; } = Elevation.Underground;
        public IReadOnlyList<DraftStop> Draft => _draft;
        public bool IsClosed => _draft.Count >= 4 && SameStop(_draft[0], _draft[_draft.Count - 1]);

        public LineEditor(TransitNetwork network, Treasury treasury, TerrainMask mask)
        {
            _network = network ?? throw new ArgumentNullException(nameof(network));
            _treasury = treasury ?? throw new ArgumentNullException(nameof(treasury));
            _mask = mask ?? throw new ArgumentNullException(nameof(mask));
        }

        public void Begin(TransitMode mode, Elevation elevation)
        {
            Mode = mode;
            Elevation = elevation;
            _draft.Clear();
            IsDrawing = true;
        }

        /// <summary>Tür/kot değiştirir, taslağı korur (önizleme yeniden denetlenir).</summary>
        public void SetMode(TransitMode mode, Elevation elevation)
        {
            Mode = mode;
            Elevation = elevation;
        }

        public void Cancel()
        {
            _draft.Clear();
            IsDrawing = false;
        }

        public void UndoLast()
        {
            if (_draft.Count > 0) _draft.RemoveAt(_draft.Count - 1);
        }

        public void Click(Float2 p, double snapRadiusMeters)
        {
            if (!IsDrawing) Begin(Mode, Elevation);
            if (IsClosed) return;

            // Önce taslaktaki yeni duraklar, sonra ağdaki duraklar arasında en yakını.
            int draftIndex = -1;
            StationId? station = null;
            double best = snapRadiusMeters;
            for (int i = 0; i < _draft.Count; i++)
            {
                double d = Float2.Distance(p, _draft[i].Position);
                if (d <= best) { best = d; draftIndex = i; station = _draft[i].Existing; }
            }
            foreach (var s in _network.Stations.OrderBy(s => s.Id.Value))
            {
                double d = Float2.Distance(p, s.Position);
                if (d < best || (d <= best && draftIndex < 0 && station == null))
                {
                    best = d;
                    station = s.Id;
                    draftIndex = _draft.FindIndex(x => x.Existing == s.Id);
                }
            }

            if (draftIndex >= 0)
            {
                // Taslakta zaten var: yalnızca ilk durağa dönüş (≥ 3 durak) halkayı kapatır.
                if (draftIndex == 0 && _draft.Count >= 3) _draft.Add(_draft[0]);
                return;
            }
            if (station.HasValue)
            {
                _draft.Add(new DraftStop(station, _network.GetStation(station.Value).Position));
                return;
            }
            _draft.Add(new DraftStop(null, p));
        }

        public GeographyIssue PreviewIssue =>
            _draft.Count < 2 ? GeographyIssue.None : GeographyRules.Check(Mode, Elevation, Positions(), _mask);

        public long PreviewCost
        {
            get
            {
                if (_draft.Count < 2) return 0;
                double length = Length();
                return CostCalculator.LineCost(Mode, Elevation, length, _draft.Count, VehiclesFor(length));
            }
        }

        public CommitResult Commit(out LineId id)
        {
            id = default;
            if (_draft.Count < 2) return CommitResult.TooFewStops;
            if (!ModeCatalog.Get(Mode).AllowedElevations.Contains(Elevation)) return CommitResult.Invalid;
            if (PreviewIssue != GeographyIssue.None) return CommitResult.Geography;
            long cost = PreviewCost;
            if (_treasury.Balance < cost) return CommitResult.NotEnoughMoney;

            var stops = new List<StationId>(_draft.Count);
            for (int i = 0; i < _draft.Count; i++)
            {
                var d = _draft[i];
                if (d.Existing.HasValue) { stops.Add(d.Existing.Value); continue; }
                if (i == _draft.Count - 1 && IsClosed) { stops.Add(stops[0]); continue; }
                var sid = _network.AddStation(d.Position);
                stops.Add(sid);
            }
            try
            {
                double length = Length();
                if (!Construction.TryBuildLine(_network, _treasury, Mode, Elevation, stops,
                        DefaultHeadwayMinutes, VehiclesFor(length), out id))
                    return CommitResult.NotEnoughMoney;
            }
            catch (ArgumentException)
            {
                return CommitResult.Invalid;
            }
            _draft.Clear();
            IsDrawing = false;
            return CommitResult.Built;
        }

        /// <summary>Duraktan geçen en yüksek id'li hattı kaldırır (iade yok).</summary>
        public bool RemoveLatestLineAt(StationId station)
        {
            if (!_network.HasStation(station)) return false;
            var lines = _network.LinesAt(station).ToList();
            if (lines.Count == 0) return false;
            _network.RemoveLine(lines.OrderBy(l => l.Value).Last());
            _network.RemoveUnusedStations();
            // Taslak silinen bir durağa başvuruyorsa o durak artık yeni durak olarak kurulur.
            for (int i = 0; i < _draft.Count; i++)
                if (_draft[i].Existing.HasValue && !_network.HasStation(_draft[i].Existing.Value))
                    _draft[i] = new DraftStop(null, _draft[i].Position);
            return true;
        }

        int VehiclesFor(double length) =>
            Math.Max(1, (int)Math.Ceiling(
                TransitNetwork.MinHeadwayMinutes(Mode, length, _draft.Count, 1) / DefaultHeadwayMinutes - 1e-9));

        double Length()
        {
            double len = 0;
            for (int i = 1; i < _draft.Count; i++) len += Float2.Distance(_draft[i - 1].Position, _draft[i].Position);
            return len;
        }

        List<Float2> Positions() => _draft.Select(d => d.Position).ToList();

        static bool SameStop(DraftStop a, DraftStop b) =>
            a.Existing.HasValue ? a.Existing == b.Existing
                                : !b.Existing.HasValue && a.Position.X == b.Position.X && a.Position.Y == b.Position.Y;
    }
}
