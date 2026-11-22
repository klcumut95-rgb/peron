using System.Collections.Generic;
using System.Linq;
using Peron.Game;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Presentation
{
    public enum HeatmapMode { Off, Population, Attraction }

    /// <summary>
    /// Oynanabilir harita oturumu: şehir paketini yükler, dünyayı kurar, simülasyonu gerçek zamanla ilerletir ve
    /// ağdaki değişiklikleri görsellere yansıtır (yeni hat → büyüyen tüp + pop eden duraklar, kaldırılan → yok).
    /// </summary>
    public sealed class GameSession : MonoBehaviour
    {
        public const float HeatmapY = 1.6f, HeatmapFadeSeconds = 0.2f;

        readonly Dictionary<int, LineVisual> _lineVisuals = new Dictionary<int, LineVisual>();
        readonly Dictionary<int, StationVisual> _stationVisuals = new Dictionary<int, StationVisual>();
        readonly Dictionary<int, DepotVisual> _depotVisuals = new Dictionary<int, DepotVisual>();
        int _syncedVersion = -1;

        CityGrid _grid;
        VehicleRenderer _vehicles;
        Transform _visualRoot;
        MeshRenderer _heatmapRenderer;
        Material _heatmapMaterial;
        Texture2D _populationTex, _attractionTex;
        float _heatmapAlpha;

        public string CityId { get; private set; }
        public StartMode Mode { get; private set; }
        public CityGrid Grid => _grid;
        public TransitNetwork Network { get; private set; }
        public Treasury Treasury { get; private set; }
        public SimulationState State { get; private set; }
        public SimulationClock Clock { get; private set; }
        public LineEditor Editor { get; private set; }
        public WorldData World { get; private set; }
        public MapCameraRig CameraRig { get; private set; }
        public WorldStyle Style { get; private set; }
        public HeatmapMode Heatmap { get; private set; }
        public Rect CityBounds { get; private set; }
        /// <summary>Bildirimler: strings.csv anahtarı + argüman; metin gösterimde Loc ile çözülür.</summary>
        public ToastQueue Toasts { get; } = new ToastQueue();
        /// <summary>Yıl sonu raporları: açıkken oyun duraklar.</summary>
        public ReportQueue Reports { get; private set; }

        /// <summary>Today: bugünkü ağ bedava kurulur (NetworkSeeder), bütçe 70 milyar; kurulamayan hatlar
        /// Debug.LogError ile yazılır, oyun sürer. Empty: boş ağ, 50 milyar.</summary>
        public static GameSession Create(string cityId, StartMode mode = StartMode.Empty)
        {
            var go = new GameObject("GameSession");
            var s = go.AddComponent<GameSession>();
            s.CityId = cityId;
            s.Mode = mode;
            s._grid = CityPackage.LoadGrid(cityId);
            s.World = CityPackage.LoadWorld(cityId);
            s.CityBounds = new Rect(0, 0, (float)(s._grid.Width * s._grid.CellSize), (float)(s._grid.Height * s._grid.CellSize));

            s.Network = new TransitNetwork();
            if (mode == StartMode.Today) SeedToday(s.Network, cityId, s.World.Land);
            s.Treasury = new Treasury(mode == StartMode.Today ? Treasury.TodayStartingBalance : Treasury.DefaultStartingBalance);
            s.State = new SimulationState(s._grid, s.Network, s.Treasury);
            s.Clock = new SimulationClock();
            s.Reports = new ReportQueue(s.Clock);
            s.State.YearEnded += s.Reports.Enqueue;
            s.Editor = new LineEditor(s.Network, s.Treasury, s.World.Land);

            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                camGo.transform.SetParent(go.transform, false);
                cam = camGo.AddComponent<Camera>();
            }
            s.Style = WorldStyle.Apply(cam);
            s.Style.transform.SetParent(go.transform, false);
            WorldBuilder.Build(s.World, s._grid, go.transform);
            s.CameraRig = MapCameraRig.Create(cam, s.Style, s.CityBounds);
            s.CameraRig.transform.SetParent(go.transform, false);

            s._visualRoot = new GameObject("Network").transform;
            s._visualRoot.SetParent(go.transform, false);
            s._vehicles = s._visualRoot.gameObject.AddComponent<VehicleRenderer>();
            var draft = new GameObject("Draft");
            draft.transform.SetParent(go.transform, false);
            draft.AddComponent<DraftVisual>().Init(s.Editor, s.Treasury);
            s.BuildHeatmapPlane();
            return s;
        }

        static void SeedToday(TransitNetwork network, string cityId, TerrainMask land)
        {
            NetworkData data;
            try { data = CityPackage.LoadNetwork(cityId); }
            catch (System.IO.FileNotFoundException e)
            {
                Debug.LogError("Today mode: " + e.Message + " (starting with an empty network)");
                return;
            }
            var report = NetworkSeeder.Seed(network, data, land);
            foreach (var f in report.Failures) Debug.LogError("Today mode: line not seeded: " + f);
        }

        void Update()
        {
            Tick(Time.deltaTime);
            UpdateHeatmapFade(Time.unscaledDeltaTime);
        }

        /// <summary>Saati ilerletir, tamamlanan her gün için simülasyonu bir gün yürütür, görselleri senkronlar.</summary>
        public void Tick(float dt)
        {
            if (dt > 0 && !float.IsInfinity(dt))
            {
                int days = Clock.Tick(dt);
                for (int i = 0; i < days; i++) State.AdvanceDay();
            }
            SyncVisuals();
        }

        public void Notify(string key, params object[] args)
        {
            Toasts.Push(key, args, Time.unscaledTimeAsDouble);
        }

        public void SyncVisuals()
        {
            if (_syncedVersion == Network.Version) return;
            _syncedVersion = Network.Version;

            var live = new HashSet<int>(Network.Lines.Select(l => l.Id.Value));
            foreach (var id in _lineVisuals.Keys.Where(k => !live.Contains(k)).ToList())
            {
                _vehicles.Unregister(_lineVisuals[id]);
                Kill(_lineVisuals[id].gameObject);
                _lineVisuals.Remove(id);
            }
            foreach (var line in Network.Lines.OrderBy(l => l.Id.Value))
            {
                if (_lineVisuals.TryGetValue(line.Id.Value, out var existing))
                {
                    _vehicles.Register(existing, line, Network.Fleet.Service(line.Id));
                    continue;
                }
                var go = new GameObject("line_" + line.Id.Value);
                go.transform.SetParent(_visualRoot, false);
                var v = go.AddComponent<LineVisual>();
                v.Init(line, line.Stops.Select(id => Network.GetStation(id).Position).ToList(), Palette.ColorOf(line));
                _lineVisuals[line.Id.Value] = v;
                _vehicles.Register(v, line, Network.Fleet.Service(line.Id));
            }

            // Depolar: istasyonun yanında türün renginde bina.
            var liveDepots = new HashSet<int>(Network.Fleet.Depots.Select(d => d.Id.Value));
            foreach (var id in _depotVisuals.Keys.Where(k => !liveDepots.Contains(k)).ToList())
            {
                Kill(_depotVisuals[id].gameObject);
                _depotVisuals.Remove(id);
            }
            foreach (var d in Network.Fleet.Depots)
            {
                if (_depotVisuals.ContainsKey(d.Id.Value)) continue;
                var go = new GameObject("depot_" + d.Id.Value);
                go.transform.SetParent(_visualRoot, false);
                var dv = go.AddComponent<DepotVisual>();
                dv.Init(d, Network.GetStation(d.Station).Position, Palette.ModeColor(d.Mode));
                _depotVisuals[d.Id.Value] = dv;
            }

            // Duraklar: en az bir hatta olanlar görünür; yükseklik o duraktaki en yüksek tüp merkezi.
            var used = new Dictionary<int, (float y, Color color, int lines)>();
            foreach (var line in Network.Lines.OrderBy(l => l.Id.Value))
            {
                float y = _lineVisuals[line.Id.Value].CenterHeight;
                foreach (var sid in line.Stops.Distinct())
                {
                    used.TryGetValue(sid.Value, out var u);
                    used[sid.Value] = (Mathf.Max(u.y, y), u.lines == 0 ? Palette.ColorOf(line) : u.color, u.lines + 1);
                }
            }
            // Yalnız deposu olan durak da görünür (hat çizerken üzerine yapışılabilsin).
            foreach (var d in Network.Fleet.Depots)
                if (!used.ContainsKey(d.Station.Value))
                    used[d.Station.Value] = (StationVisual.Height / 2f, Palette.ModeColor(d.Mode), 0);
            foreach (var id in _stationVisuals.Keys.Where(k => !used.ContainsKey(k)).ToList())
            {
                Kill(_stationVisuals[id].gameObject);
                _stationVisuals.Remove(id);
            }
            foreach (var kv in used)
            {
                var pos = Network.GetStation(new StationId(kv.Key)).Position;
                var center = new Vector3((float)pos.X, kv.Value.y, (float)pos.Y);
                if (_stationVisuals.TryGetValue(kv.Key, out var sv))
                {
                    sv.transform.position = center;
                    sv.SetInterchange(kv.Value.lines >= 2);
                    continue;
                }
                var go = new GameObject("station_" + kv.Key);
                go.transform.SetParent(_visualRoot, false);
                sv = go.AddComponent<StationVisual>();
                sv.Init(center, kv.Value.color, kv.Value.lines >= 2);
                _stationVisuals[kv.Key] = sv;
            }
        }

        /// <summary>İmlecin altındaki (yapışma yarıçapı içindeki) en yakın durak.</summary>
        public bool TryFindStation(Float2 p, double radius, out StationId station)
        {
            station = default;
            double best = radius;
            bool found = false;
            foreach (var s in Network.Stations)
            {
                double d = Float2.Distance(p, s.Position);
                if (d <= best) { best = d; station = s.Id; found = true; }
            }
            return found;
        }

        public int DepotVisualCount => _depotVisuals.Count;

        /// <summary>Görünen duraklar ve her birinden geçen hat sayısı: hattı ya da deposu olan her durak.</summary>
        public static Dictionary<int, int> VisibleStations(TransitNetwork n)
        {
            var r = new Dictionary<int, int>();
            foreach (var line in n.Lines)
                foreach (var sid in line.Stops.Distinct())
                {
                    r.TryGetValue(sid.Value, out var c);
                    r[sid.Value] = c + 1;
                }
            foreach (var d in n.Fleet.Depots)
                if (!r.ContainsKey(d.Station.Value)) r[d.Station.Value] = 0;
            return r;
        }

        /// <summary>İmlecin altındaki depo binası (kutu alanı radius kadar genişletilmiş; en yakın merkez kazanır).</summary>
        public bool TryFindDepot(Float2 p, double radius, out DepotId depot)
        {
            depot = default;
            double best = double.MaxValue;
            bool found = false;
            foreach (var d in Network.Fleet.Depots)
            {
                var c = DepotVisual.Center(Network.GetStation(d.Station).Position, d.Mode);
                if (!DepotVisual.Hits(c, p, radius)) continue;
                double dist = Float2.Distance(c, p);
                if (dist < best) { best = dist; depot = d.Id; found = true; }
            }
            return found;
        }

        public void CycleHeatmap()
        {
            Heatmap = (HeatmapMode)(((int)Heatmap + 1) % 3);
            if (Heatmap == HeatmapMode.Off) return;
            if (Heatmap == HeatmapMode.Population && _populationTex == null)
                _populationTex = HeatTex(_grid.Population, Palette.HeatPopulation);
            if (Heatmap == HeatmapMode.Attraction && _attractionTex == null)
                _attractionTex = HeatTex(_grid.Attraction, Palette.HeatAttraction);
            _heatmapMaterial.mainTexture = Heatmap == HeatmapMode.Population ? _populationTex : _attractionTex;
        }

        Texture2D HeatTex(double[] values, Color hot) =>
            HeatmapTexture.ToTexture(HeatmapTexture.Build(values, _grid.Width, _grid.Height, hot), _grid.Width, _grid.Height);

        void BuildHeatmapPlane()
        {
            float w = CityBounds.width, h = CityBounds.height;
            var mesh = new Mesh { name = "heatmap" };
            mesh.SetVertices(new[]
            {
                new Vector3(0, HeatmapY, 0), new Vector3(0, HeatmapY, h), new Vector3(w, HeatmapY, h), new Vector3(w, HeatmapY, 0),
            });
            mesh.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0, true);
            mesh.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            var go = new GameObject("heatmap");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            _heatmapRenderer = go.AddComponent<MeshRenderer>();
            _heatmapMaterial = new Material(Materials.Transparent(Color.white)) { color = new Color(1, 1, 1, 0) };
            _heatmapRenderer.sharedMaterial = _heatmapMaterial;
            _heatmapRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _heatmapRenderer.enabled = false;
        }

        void UpdateHeatmapFade(float dt)
        {
            float target = Heatmap == HeatmapMode.Off ? 0f : 1f;
            _heatmapAlpha = Mathf.MoveTowards(_heatmapAlpha, target, dt / HeatmapFadeSeconds);
            _heatmapMaterial.color = new Color(1, 1, 1, _heatmapAlpha);
            _heatmapRenderer.enabled = _heatmapAlpha > 0.001f;
        }

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        void OnDestroy()
        {
            Kill(_heatmapMaterial);
            Kill(_populationTex);
            Kill(_attractionTex);
        }
    }
}
