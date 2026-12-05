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
        int _savedVersion, _savedDay, _savedYear;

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
        /// <summary>Kariyerde proje masası (meclis); serbest oyunda null.</summary>
        public ProjectDesk Desk { get; private set; }
        public WorldData World { get; private set; }
        public MapCameraRig CameraRig { get; private set; }
        public WorldStyle Style { get; private set; }
        public DayNight DayNight { get; private set; }
        public HeatmapMode Heatmap { get; private set; }
        public Rect CityBounds { get; private set; }
        /// <summary>Bildirimler: strings.csv anahtarı + argüman; metin gösterimde Loc ile çözülür.</summary>
        public ToastQueue Toasts { get; } = new ToastQueue();
        /// <summary>Yıl sonu raporları: açıkken oyun duraklar.</summary>
        public ReportQueue Reports { get; private set; }

        /// <summary>Today: bugünkü ağ bedava kurulur (NetworkSeeder), bütçe 70 milyar; kurulamayan hatlar
        /// Debug.LogError ile yazılır, oyun sürer. Empty: boş ağ, 50 milyar.</summary>
        /// <summary>Kariyer profili dosyası; null = persistentDataPath/career-profile.json (testler değiştirir).</summary>
        public static string ProfilePath { get; set; }
        /// <summary>İlçe haritası (kariyerde bir kez yüklenir; masa ve hikâye paylaşır); serbest oyunda null.</summary>
        public DistrictMap Districts { get; private set; }
        public static string ProfileFile => ProfilePath ?? System.IO.Path.Combine(Application.persistentDataPath, "career-profile.json");

        public static GameSession Create(string cityId, StartMode mode = StartMode.Empty)
        {
            var grid = CityPackage.LoadGrid(cityId);
            var world = CityPackage.LoadWorld(cityId);
            var network = new TransitNetwork();
            bool today = mode == StartMode.Today || mode == StartMode.Career;
            if (today) SeedToday(network, cityId, world.Land);
            var treasury = new Treasury(today ? Treasury.TodayStartingBalance : Treasury.DefaultStartingBalance);
            var state = new SimulationState(grid, network, treasury);
            DistrictMap districts = null;
            if (mode == StartMode.Career)
            {
                state.Career = new CareerState();
                districts = DistrictMap.Load(cityId);
                var career = CareerCatalog.For(cityId);
                if (career != null)
                {
                    state.Unlocks = Unlocks.CareerStart();
                    state.Story = new StoryState(career, districts.BuildIndex(grid), 0);
                }
            }
            return Assemble(cityId, mode, grid, world, network, treasury, state, null, districts);
        }

        /// <summary>Kaydı oturuma çevirmeye hazırlar (şehir paketi + SaveState.Restore); sahneye dokunmaz.
        /// Başarısızsa p null ve mevcut oyun değişmez.</summary>
        public static SaveError TryBuild(SaveData d, out PreparedSave p)
        {
            p = null;
            if (d == null || string.IsNullOrEmpty(d.cityId) || string.IsNullOrEmpty(d.mode)) return SaveError.Corrupt;
            if (!CityPackage.ListCities().Any(c => c.Id == d.cityId)) return SaveError.CityMissing;
            if (char.IsDigit(d.mode[0]) || !System.Enum.TryParse<StartMode>(d.mode, false, out var mode)
                || !System.Enum.IsDefined(typeof(StartMode), mode))
                return SaveError.Corrupt;
            CityGrid grid;
            WorldData world;
            try
            {
                grid = CityPackage.LoadGrid(d.cityId);
                world = CityPackage.LoadWorld(d.cityId);
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is System.ArgumentException)
            {
                Debug.LogError("Save: city package unreadable: " + e.Message);
                return SaveError.CityMissing;
            }
            var map = d.career ? DistrictMap.Load(d.cityId) : null;
            var districts = d.storyChapter != 0 ? map.BuildIndex(grid) : null;
            if (SaveState.Restore(d, grid, out var net, out var t, out var s, out var reports, districts) != SaveResult.Ok)
                return SaveError.Corrupt;
            p = new PreparedSave(d.cityId, mode, grid, world, net, t, s, reports) { Districts = map, DayFraction = d.dayFraction };
            return SaveError.None;
        }

        /// <summary>Hazırlanmış kayıttan oturum: Create ile aynı görsel kurulum; duraklatılmış ve temiz açılır.</summary>
        public static GameSession Load(PreparedSave p)
        {
            if (p == null) throw new System.ArgumentNullException(nameof(p));
            p.State.RefreshRiders();
            var s = Assemble(p.CityId, p.Mode, p.Grid, p.World, p.Network, p.Treasury, p.State, p.Reports, p.Districts);
            s.Clock.Speed = 0;
            s.Clock.SetDayFraction(p.DayFraction);
            s.DayNight.Step();
            return s;
        }

        /// <summary>Anlık durum: ağ, filo, bütçe, takvim, rapor geçmişi + üst bilgi.</summary>
        public SaveData Capture()
        {
            var d = SaveState.Capture(Network, Treasury, State, Reports.History);
            d.cityId = CityId;
            d.mode = Mode.ToString();
            d.gameVersion = Application.version;
            d.dayFraction = Clock.DayFraction;
            d.savedAtUtc = System.DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture);
            return d;
        }

        /// <summary>Son kayıt/yüklemeden beri gün ilerledi ya da ağ değişti.</summary>
        public bool IsDirty => Network.Version != _savedVersion || State.Day != _savedDay || State.Year != _savedYear;

        public void MarkSaved()
        {
            _savedVersion = Network.Version;
            _savedDay = State.Day;
            _savedYear = State.Year;
        }

        /// <summary>Bir tick içinde en az bir yıl bittiyse, gün döngüsünden sonra bir kez (otomatik kayıt için).</summary>
        public event System.Action YearEndedAfterTick;

        static GameSession Assemble(string cityId, StartMode mode, CityGrid grid, WorldData world, TransitNetwork network,
            Treasury treasury, SimulationState state, IEnumerable<YearReport> history, DistrictMap districts = null)
        {
            var go = new GameObject("GameSession");
            var s = go.AddComponent<GameSession>();
            s.CityId = cityId;
            s.Mode = mode;
            s._grid = grid;
            s.World = world;
            s.CityBounds = new Rect(0, 0, (float)(s._grid.Width * s._grid.CellSize), (float)(s._grid.Height * s._grid.CellSize));

            s.Network = network;
            s.Treasury = treasury;
            s.State = state;
            s.Clock = new SimulationClock();
            s.Reports = new ReportQueue(s.Clock);
            if (history != null) s.Reports.RestoreHistory(history);
            s.State.YearEnded += s.Reports.Enqueue;
            s.State.LineOpened += s.OnLineOpened;
            s.State.StoryChanged += s.OnStoryChanged;
            s.Editor = new LineEditor(s.Network, s.Treasury, s.World.Land);
            if (s.State.Career != null)
            {
                s.Districts = districts ?? DistrictMap.Load(cityId);
                s.Desk = new ProjectDesk(s.State, s.Network, s.Treasury, s.Editor, grid, s.Districts);
            }

            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                camGo.transform.SetParent(go.transform, false);
                cam = camGo.AddComponent<Camera>();
            }
            s.Style = WorldStyle.Apply(cam);
            s.Style.transform.SetParent(go.transform, false);
            s.DayNight = go.AddComponent<DayNight>();
            s.DayNight.Init(s.Clock, s.Style, Application.isPlaying ? SettingsService.Current : null);
            WorldBuilder.Build(s.World, s._grid, go.transform);
            LandmarkBuilder.Build(cityId, go.transform);
            s.CameraRig = MapCameraRig.Create(cam, s.Style, s.CityBounds);
            s.CameraRig.transform.SetParent(go.transform, false);

            s._visualRoot = new GameObject("Network").transform;
            s._visualRoot.SetParent(go.transform, false);
            s._vehicles = s._visualRoot.gameObject.AddComponent<VehicleRenderer>();
            var draft = new GameObject("Draft");
            draft.transform.SetParent(go.transform, false);
            draft.AddComponent<DraftVisual>().Init(s.Editor, s.Treasury);
            s.BuildHeatmapPlane();
            s.MarkSaved();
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
                int year = State.Year;
                for (int i = 0; i < days; i++) State.AdvanceDay();
                if (State.Year != year) YearEndedAfterTick?.Invoke();
            }
            SyncVisuals();
        }

        /// <summary>İnşaatı biten proje: "{ad} hizmete açıldı" bildirimi (görsel geçişi SyncVisuals'ta).</summary>
        /// <summary>Şehir tamamlanınca profil güncellenir (sonraki şehrin kilidi açılır).</summary>
        void OnStoryChanged(StoryEvent e)
        {
            if (e.Kind != StoryEventKind.CityCompleted || CareerCatalog.For(CityId) == null) return;
            var profile = CareerProfile.Load(ProfileFile);
            profile.MarkCompleted(CityId);
            profile.Save();
        }

        public const string OpenedKey = "project.opened", OpenedNeedsVehiclesKey = "project.opened_needs_vehicles";

        /// <summary>İnşaatı biten hat araçsız açıldı (araçsız hat yolcu taşımaz): arayüz hat panelini açar.</summary>
        public event System.Action<LineId> LineNeedsVehicles;

        void OnLineOpened(LineId id)
        {
            if (!Network.HasLine(id)) return;
            bool empty = Network.Fleet.Service(id).Vehicles == 0;
            Notify(empty ? OpenedNeedsVehiclesKey : OpenedKey, LineLabel.For(Network.GetLine(id), Network));
            if (empty) LineNeedsVehicles?.Invoke(id);
        }

        /// <summary>Hattın sahnedeki tüpü; henüz senkronlanmadıysa null.</summary>
        public LineVisual VisualOf(LineId id) => _lineVisuals.TryGetValue(id.Value, out var v) ? v : null;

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
                    if (existing.UnderConstruction && line.Status == LineStatus.Open) existing.Open();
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

    /// <summary>Kayıttan kurulmuş ama henüz sahneye konmamış oturum durumu (GameSession.TryBuild → Load).</summary>
    public sealed class PreparedSave
    {
        public string CityId { get; }
        public StartMode Mode { get; }
        public CityGrid Grid { get; }
        public WorldData World { get; }
        public TransitNetwork Network { get; }
        public Treasury Treasury { get; }
        public SimulationState State { get; }
        public IReadOnlyList<YearReport> Reports { get; }
        /// <summary>Kariyer kaydında yüklenmiş ilçe haritası (oturum yeniden yüklemesin); serbestte null.</summary>
        public DistrictMap Districts { get; internal set; }
        /// <summary>Kaydedilen gün kesri (gece/gündüz).</summary>
        public double DayFraction { get; internal set; }

        public PreparedSave(string cityId, StartMode mode, CityGrid grid, WorldData world, TransitNetwork network,
            Treasury treasury, SimulationState state, IReadOnlyList<YearReport> reports)
        {
            CityId = cityId; Mode = mode; Grid = grid; World = world; Network = network;
            Treasury = treasury; State = state; Reports = reports;
        }
    }
}
