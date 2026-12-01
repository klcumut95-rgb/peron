using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Game
{
    /// <summary>
    /// Kayıtlardan bağımsız kariyer profili (career-profile.json): tamamlanan şehirler. İstanbul her zaman açık; bir şehir
    /// tamamlanınca kataloğun NextCity'si açılır. Dosya yok ya da bozuksa boş profil (bozuksa LogError); sonraki Save onu yeniden yazar.
    /// </summary>
    public sealed class CareerProfile
    {
        public const int Version = 1;

        [Serializable] sealed class Dto { public int version = Version; public string[] completed = new string[0]; }

        readonly string _path;
        readonly List<string> _completed = new List<string>();

        CareerProfile(string path) { _path = path; }

        public IReadOnlyList<string> Completed => _completed;

        public static CareerProfile Load(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("profil yolu boş", nameof(path));
            var p = new CareerProfile(path);
            if (!File.Exists(path)) return p;
            try
            {
                var d = JsonUtility.FromJson<Dto>(File.ReadAllText(path, Encoding.UTF8));
                if (d == null || d.version < 1 || d.version > Version) throw new FormatException("version " + d?.version);
                foreach (var c in d.completed ?? new string[0])
                    if (CareerCatalog.For(c) != null && !p._completed.Contains(c)) p._completed.Add(c);
            }
            catch (Exception e) when (e is ArgumentException || e is FormatException || e is IOException
                                      || e is UnauthorizedAccessException)
            {
                Debug.LogError("Unreadable career profile, starting fresh: " + e.Message);
                p._completed.Clear();
            }
            return p;
        }

        public bool IsCompleted(string cityId) => cityId != null && _completed.Contains(cityId);

        public bool IsUnlocked(string cityId)
        {
            if (cityId == CareerCatalog.CityOrder[0]) return true;
            foreach (var c in _completed)
                if (CareerCatalog.For(c)?.NextCity == cityId) return true;
            return false;
        }

        public void MarkCompleted(string cityId)
        {
            if (CareerCatalog.For(cityId) == null) throw new ArgumentException("kataloğu olmayan şehir: " + cityId, nameof(cityId));
            if (!_completed.Contains(cityId)) _completed.Add(cityId);
        }

        /// <summary>Geçici dosyaya yazıp yerine taşır; başarısızsa false (LogError).</summary>
        public bool Save()
        {
            string tmp = _path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path)));
                var json = JsonUtility.ToJson(new Dto { completed = _completed.ToArray() }, true);
                File.WriteAllText(tmp, json, new UTF8Encoding(false));
                if (File.Exists(_path)) File.Delete(_path);
                File.Move(tmp, _path);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError("Career profile write failed: " + e.Message);
                return false;
            }
        }
    }

    /// <summary>Kariyer kilitleri (serbest oyunda Unlocks null → her şey serbest). Kilit yalnız yeni çizimi ve satın almayı durdurur.</summary>
    public static class CareerRules
    {
        public static bool CanDraw(SimulationState s, TransitMode m) => s?.Unlocks == null || s.Unlocks.IsModeOpen(m);

        public static bool CanBuy(SimulationState s, string modelId) => s?.Unlocks == null || s.Unlocks.IsModelOpen(modelId);

        /// <summary>Kilidi açan bölüm (bildirim için); hikâye yoksa -1.</summary>
        public static int UnlockChapter(SimulationState s, TransitMode m) =>
            s?.Story == null ? -1 : CareerCatalog.ChapterUnlocking(s.Story.City.CityId, m);

        public static int UnlockChapter(SimulationState s, string modelId) =>
            s?.Story == null || !VehicleCatalog.TryGet(modelId, out var spec) ? -1
                : CareerCatalog.ChapterUnlocking(s.Story.City.CityId, spec.Tier);
    }
}
