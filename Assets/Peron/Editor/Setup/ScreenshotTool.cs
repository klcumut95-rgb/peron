using System;
using System.IO;
using Peron.Game;
using Peron.Presentation;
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
        const float OverviewPitch = 55f, DistrictPitch = 50f, DistrictHeight = 3000f;

        public static void Capture()
        {
            try
            {
                string city = Arg("-city") ?? "istanbul";
                string view = Arg("-view") ?? "overview";
                string output = Arg("-out") ?? Path.Combine("Logs", "shots", $"{city}-{view}.png");
                Render(city, view, output);
                Debug.Log("PERON_SHOT ok " + output);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("PERON_SHOT fail " + e);
                EditorApplication.Exit(1);
            }
        }

        public static void Render(string city, string view, string output)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var grid = CityPackage.LoadGrid(city);
            var world = CityPackage.LoadWorld(city);

            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            var style = WorldStyle.Apply(cam);
            WorldBuilder.Build(world, grid, null);

            float w = (float)(grid.Width * grid.CellSize), h = (float)(grid.Height * grid.CellSize);
            Vector3 target;
            float pitch, distance;
            if (view == "district")
            {
                var p = DistrictPoint(city);
                target = new Vector3(p.x, 0, p.y);
                pitch = DistrictPitch;
                distance = DistrictHeight / Mathf.Sin(pitch * Mathf.Deg2Rad);
            }
            else if (view == "overview")
            {
                target = new Vector3(w / 2, 0, h / 2);
                pitch = OverviewPitch;
                float half = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                distance = Mathf.Max(h / (2 * half), w / (2 * half * cam.aspect)) * 1.05f;
            }
            else throw new ArgumentException("Bilinmeyen görünüm: " + view);

            camGo.transform.rotation = Quaternion.Euler(pitch, 0, 0);
            camGo.transform.position = target - camGo.transform.forward * distance;
            style.SetFocus(distance);

            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.aspect = (float)Width / Height;
            cam.Render();
            cam.Render(); // ilk kare hacim/gölge önbelleklerini ısıtır
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;

            var dir = Path.GetDirectoryName(Path.GetFullPath(output));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(output, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
        }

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
