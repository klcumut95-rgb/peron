using System;
using System.IO;
using Peron.Game;
using Peron.Presentation;
using Peron.Simulation;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Peron.EditorTools
{
    /// <summary>
    /// Görsel doğrulama için batchmode ekran görüntüsü (grafik aygıtıyla, -nographics olmadan).
    /// Komut satırı: -executeMethod Peron.EditorTools.ScreenshotTool.Capture -city istanbul -view overview -out x.png
    /// </summary>
    public static class ScreenshotTool
    {
        public const int Width = 1920, Height = 1080;
        const float OverviewPitch = 55f, DistrictPitch = 50f, DistrictHeight = 3000f, DemoHeight = 7000f;

        public static void Capture()
        {
            try
            {
                string city = Arg("-city") ?? "istanbul";
                string view = Arg("-view") ?? "overview";
                string output = Arg("-out") ?? Path.Combine("Logs", "shots", $"{city}-{view}.png");
                bool demo = Array.IndexOf(Environment.GetCommandLineArgs(), "-demoLines") >= 0;
                Render(city, view, output, demo);
                Debug.Log("PERON_SHOT ok " + output);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("PERON_SHOT fail " + e);
                EditorApplication.Exit(1);
            }
        }

        public static void Render(string city, string view, string output, bool demoLines = false)
        {
            int width = int.TryParse(Arg("-w"), out var pw) ? pw : Width;
            int height = int.TryParse(Arg("-h"), out var ph) ? ph : Height;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var grid = CityPackage.LoadGrid(city);
            var world = CityPackage.LoadWorld(city);

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            var style = WorldStyle.Apply(cam);
            WorldBuilder.Build(world, grid, null);
            LandmarkBuilder.Build(city, null);
            if (demoLines) BuildDemoLines(city);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-today") >= 0) BuildToday(city, world.Land);
            // -look noon|sunset|night|dawn (mağaza görselleri için)
            switch (Arg("-look"))
            {
                case "sunset": style.ApplyLook(DayCycle.Sunset); Materials.SetNight(0.35f); break;
                case "dawn": style.ApplyLook(DayCycle.Dawn); Materials.SetNight(0.2f); break;
                case "night": style.ApplyLook(DayCycle.Night); Materials.SetNight(1f); break;
            }

            float w = (float)(grid.Width * grid.CellSize), h = (float)(grid.Height * grid.CellSize);
            Vector3 target;
            float pitch, distance;
            if (view == "landmark")
            {
                // -landmark <id> (yoksa şehrin ilki): yakından, 1,2 km yükseklikten
                string id = Arg("-landmark");
                var l = LandmarkCatalog.For(city).FirstOrDefault(x => id == null || x.Id == id)
                        ?? throw new ArgumentException("Simge yapı yok: " + city + "/" + id);
                var b = l.B ?? l.A;
                target = new Vector3((float)(l.A.X + b.X) / 2, 0, (float)(l.A.Y + b.Y) / 2);
                pitch = 38f;
                distance = 1200f / Mathf.Sin(pitch * Mathf.Deg2Rad);
            }
            else if (view == "district" || view == "demo")
            {
                var p = view == "demo" ? DemoFocus(city) : DistrictPoint(city);
                target = new Vector3(p.x, 0, p.y);
                pitch = DistrictPitch;
                distance = (view == "demo" ? DemoHeight : DistrictHeight) / Mathf.Sin(pitch * Mathf.Deg2Rad);
            }
            else if (view == "overview")
            {
                target = new Vector3(w / 2, 0, h / 2);
                pitch = OverviewPitch;
                float half = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                distance = Mathf.Max(h / (2 * half), w / (2 * half * cam.aspect)) * 1.05f;
            }
            else if (view == "free")
            {
                // -x -y (yerel metre, bakılan nokta) -alt (kamera yüksekliği) -pitch -yaw
                target = new Vector3(F("-x", w / 2), 0, F("-y", h / 2));
                pitch = F("-pitch", 40f);
                distance = F("-alt", 3000f) / Mathf.Sin(pitch * Mathf.Deg2Rad);
            }
            else throw new ArgumentException("Bilinmeyen görünüm: " + view);

            camGo.transform.rotation = Quaternion.Euler(pitch, view == "free" ? F("-yaw", 0f) : 0f, 0);
            camGo.transform.position = target - camGo.transform.forward * distance;
            style.SetFocus(distance);

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.aspect = (float)width / height;
            cam.Render();
            cam.Render(); // ilk kare hacim/gölge önbelleklerini ısıtır
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;

            var dir = Path.GetDirectoryName(Path.GetFullPath(output));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(output, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
        }

        /// <summary>
        /// İstanbul örnek ağı: yüzey tramvay (Eminönü–Zeytinburnu), viyadük metrobüs (Zincirlikuyu–Cevizlibağ),
        /// Boğaz altından metro (Yenikapı–Bostancı yönü). Görsel doğrulama içindir, coğrafya kuralı uygulanmaz.
        /// </summary>
        static void BuildDemoLines(string city)
        {
            if (city != "istanbul") throw new ArgumentException("Örnek hatlar yalnızca İstanbul için tanımlı.");
            var lines = new (TransitMode mode, Elevation e, Float2[] stops)[]
            {
                (TransitMode.Tram, Elevation.Surface, new[] { new Float2(39899, 20767), new Float2(40235, 19545), new Float2(38048, 19545), new Float2(35609, 20657), new Float2(34176, 17771) }),
                (TransitMode.Metrobus, Elevation.Viaduct, new[] { new Float2(43093, 26431), new Float2(41832, 26320), new Float2(39478, 25764), new Float2(36871, 22211), new Float2(35609, 20657), new Float2(34767, 19769) }),
                (TransitMode.Metro, Elevation.Underground, new[] { new Float2(38048, 19323), new Float2(40235, 20545), new Float2(43515, 21767), new Float2(44694, 18880), new Float2(47220, 17217) }),
            };
            var net = new TransitNetwork();
            var byPos = new Dictionary<(double, double), StationId>();
            var root = new GameObject("DemoNetwork");
            var stationHeights = new Dictionary<StationId, (float y, Color color, int count)>();
            foreach (var (mode, e, stops) in lines)
            {
                var ids = stops.Select(p => byPos.TryGetValue((p.X, p.Y), out var id) ? id : byPos[(p.X, p.Y)] = net.AddStation(p)).ToList();
                var line = net.GetLine(net.AddLine(mode, e, ids, 10));
                SmokeTest.Equip(net, new Treasury(long.MaxValue / 4), line.Id, 12);
                var color = Palette.ColorOf(line);
                var go = new GameObject("line_" + line.Id.Value);
                go.transform.SetParent(root.transform, false);
                var visual = go.AddComponent<LineVisual>();
                visual.Init(line, stops, color);
                visual.Tick(1f);
                foreach (var id in ids)
                {
                    stationHeights.TryGetValue(id, out var h);
                    stationHeights[id] = (Mathf.Max(h.y, visual.CenterHeight), h.count == 0 ? color : h.color, h.count + 1);
                }
            }
            foreach (var kv in stationHeights)
            {
                var pos = net.GetStation(kv.Key).Position;
                var go = new GameObject("station_" + kv.Key.Value);
                go.transform.SetParent(root.transform, false);
                var sv = go.AddComponent<StationVisual>();
                sv.Init(new Vector3((float)pos.X, kv.Value.y, (float)pos.Y), kv.Value.color, kv.Value.count >= 2);
                sv.Tick(1f);
            }
        }

        /// <summary>Bugünkü gerçek ağ (mağaza görselleri): hatlar ve duraklar, araçsız.</summary>
        static void BuildToday(string city, TerrainMask land)
        {
            var net = new TransitNetwork();
            NetworkSeeder.Seed(net, CityPackage.LoadNetwork(city), land);
            var root = new GameObject("TodayNetwork");
            var stationHeights = new Dictionary<StationId, (float y, Color color, int count)>();
            foreach (var line in net.Lines)
            {
                var color = Palette.ColorOf(line);
                var go = new GameObject("line_" + line.Id.Value);
                go.transform.SetParent(root.transform, false);
                var visual = go.AddComponent<LineVisual>();
                visual.Init(line, line.Stops.Select(id => net.GetStation(id).Position).ToList(), color);
                visual.Tick(1f);
                foreach (var id in line.Stops)
                {
                    stationHeights.TryGetValue(id, out var hh);
                    stationHeights[id] = (Mathf.Max(hh.y, visual.CenterHeight), hh.count == 0 ? color : hh.color, hh.count + 1);
                }
            }
            foreach (var kv in stationHeights)
            {
                var pos = net.GetStation(kv.Key).Position;
                var go = new GameObject("station_" + kv.Key.Value);
                go.transform.SetParent(root.transform, false);
                var sv = go.AddComponent<StationVisual>();
                sv.Init(new Vector3((float)pos.X, kv.Value.y, (float)pos.Y), kv.Value.color, kv.Value.count >= 2);
                sv.Tick(1f);
            }
        }

        static float F(string name, float fallback) =>
            float.TryParse(Arg(name), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : fallback;

        static Vector2 DemoFocus(string city) => city == "istanbul" ? new Vector2(40908, 21322) : DistrictPoint(city);

        /// <summary>İlçe görünümü odak noktaları (yerel metre): Kadıköy, Kızılay, Konak.</summary>
        static Vector2 DistrictPoint(string city)
        {
            switch (city)
            {
                case "istanbul": return new Vector2(43852, 19990);
                case "ankara": return new Vector2(26033, 15546);
                case "izmir": return new Vector2(24484, 14432);
                default: throw new ArgumentException("İlçe noktası tanımsız: " + city);
            }
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
