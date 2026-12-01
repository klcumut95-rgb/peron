using System;
using System.Collections.Generic;
using System.Linq;
using Peron.Simulation;

namespace Peron.Game
{
    public enum CommitResult { Built, TooFewStops, Geography, NotEnoughMoney, Invalid, Locked }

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
        public const double DefaultHeadwayMinutes = 2;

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
                return CostCalculator.LineCost(Mode, Elevation, length, _draft.Count);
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

            var stops = CreateStops();
            try
            {
                if (!Construction.TryBuildLine(_network, _treasury, Mode, Elevation, stops,
                        DefaultHeadwayMinutes, out id))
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

        /// <summary>Kariyer: taslağı meclise sunulacak projeye çevirir; Commit'in denetimleri (bütçe hariç).
        /// Ağa ve bütçeye dokunmaz. Beklenen yolcu ProjectForecast ile (baselineRiders verilirse yeniden hesaplanmaz).</summary>
        public CommitResult Propose(DistrictMap districts, CityGrid grid, out ProjectProposal p, long? baselineRiders = null)
        {
            p = null;
            if (_draft.Count < 2) return CommitResult.TooFewStops;
            if (!ModeCatalog.Get(Mode).AllowedElevations.Contains(Elevation)) return CommitResult.Invalid;
            if (PreviewIssue != GeographyIssue.None) return CommitResult.Geography;
            double length = Length();
            long cost = PreviewCost;
            var positions = Positions();
            long riders = grid == null ? 0
                : ProjectForecast.ExtraRiders(grid, _network, Mode, Elevation, positions,
                    _draft.Select(d => d.Existing).ToList(), baselineRiders);
            var map = districts ?? DistrictMap.Empty;
            var along = map.Along(positions);
            string first = map.At(positions[0]), last = map.At(positions[positions.Count - 1]);
            string key; object[] args;
            if (first != null && last != null && first != last) { key = "project.name_two"; args = new object[] { first, last, Mode }; }
            else if ((first ?? last ?? along.FirstOrDefault()) != null)
            {
                key = "project.name_one"; args = new object[] { first ?? last ?? along[0], Mode };
            }
            else
            {
                key = "project.name_none";
                args = new object[] { Mode, _network.Lines.Count(l => l.Mode == Mode) + 1 };
            }
            p = new ProjectProposal(Mode, Elevation, _draft.ToList(), length, cost,
                Construction.BuildDays(Mode, Elevation, length), riders, along, key, args, ProposalKey());
            return CommitResult.Built;
        }

        /// <summary>Onaylanan projeyi kurar: yeni durakları ekler ve hattı inşaattaki hat olarak açar (para çekmez).
        /// Taslak, önerildiği taslak olmalıdır.</summary>
        public CommitResult CommitProject(ProjectProposal p, string displayName, out LineId id)
        {
            id = default;
            if (p == null) throw new ArgumentNullException(nameof(p));
            if (p.Key != ProposalKey() || p.Mode != Mode || p.Elevation != Elevation) return CommitResult.Invalid;
            var stops = CreateStops();
            try
            {
                Construction.StartProject(_network, Mode, Elevation, stops, DefaultHeadwayMinutes, displayName, out id);
            }
            catch (ArgumentException)
            {
                return CommitResult.Invalid;
            }
            _draft.Clear();
            IsDrawing = false;
            return CommitResult.Built;
        }

        /// <summary>Bekleme anahtarı: tür|kot|duraklar (var olan "s&lt;id&gt;", yeni durak metreye yuvarlı "x,y").</summary>
        public string ProposalKey() =>
            Mode + "|" + Elevation + "|" + string.Join(";", _draft.Select(d => d.Existing.HasValue
                ? "s" + d.Existing.Value.Value
                : Math.Round(d.Position.X).ToString(System.Globalization.CultureInfo.InvariantCulture) + ","
                  + Math.Round(d.Position.Y).ToString(System.Globalization.CultureInfo.InvariantCulture)));

        List<StationId> CreateStops()
        {
            var stops = new List<StationId>(_draft.Count);
            for (int i = 0; i < _draft.Count; i++)
            {
                var d = _draft[i];
                if (d.Existing.HasValue) { stops.Add(d.Existing.Value); continue; }
                if (i == _draft.Count - 1 && IsClosed) { stops.Add(stops[0]); continue; }
                stops.Add(_network.AddStation(d.Position));
            }
            return stops;
        }

        /// <summary>Duraktan geçen en yüksek id'li hattı kaldırır; ödenen paranın %70'i bütçeye döner.</summary>
        public bool RemoveLatestLineAt(StationId station, out long refund)
        {
            refund = 0;
            if (!_network.HasStation(station)) return false;
            var lines = _network.LinesAt(station).ToList();
            if (lines.Count == 0) return false;
            refund = Construction.RemoveLine(_network, _treasury, lines.OrderBy(l => l.Value).Last()) ?? 0;
            // Taslak silinen bir durağa başvuruyorsa o durak artık yeni durak olarak kurulur.
            for (int i = 0; i < _draft.Count; i++)
                if (_draft[i].Existing.HasValue && !_network.HasStation(_draft[i].Existing.Value))
                    _draft[i] = new DraftStop(null, _draft[i].Position);
            return true;
        }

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
