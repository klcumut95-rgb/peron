using System;
using System.IO;
using System.Linq;
using System.Text;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Game
{
    public enum SaveError { None, Corrupt, NewerVersion, CityMissing, WriteFailed }

    /// <summary>
    /// Kayıt dosyası: JSON (JsonUtility). Yazma atomiktir: önce "&lt;ad&gt;.tmp", sonra eskisi "&lt;ad&gt;.bak" olarak
    /// yerini bırakır; ana dosya okunamazsa .bak denenir. Eski formatlar sıralı geçiş adımlarıyla güncel formata çevrilir.
    /// </summary>
    public static class SaveFile
    {
        /// <summary>Geçiş adımları: index = kaynak format (Steps[1] format 1 → 2).</summary>
        static readonly Func<string, string>[] Steps = { null, Format1To2, Format2To3 };

        /// <summary>Format 1 → 2: bütün hatlar açık (totalCost = paidCost), kariyer kapalı, destek başlangıç değeri.</summary>
        internal static string Format1To2(string json)
        {
            var d = JsonUtility.FromJson<SaveData>(json);
            if (d == null) return null;
            if (d.lines != null)
                foreach (var l in d.lines)
                {
                    if (l == null) continue;
                    l.status = LineStatus.Open.ToString();
                    l.buildDaysTotal = l.buildDaysDone = 0;
                    l.totalCost = l.paidCost;
                    l.projectName = null;
                }
            if (d.reports != null)
                foreach (var r in d.reports)
                    if (r != null) { r.investment = 0; r.hasCareer = false; }
            d.yearInvestment = 0;
            d.career = false;
            d.support = d.supportAtYearStart = CareerState.StartSupport;
            d.careerOpened = d.careerApproved = d.careerRejected = 0;
            d.supportHistory = Array.Empty<double>();
            d.cooldowns = Array.Empty<CooldownDto>();
            d.format = 2;
            return JsonUtility.ToJson(d);
        }

        /// <summary>Format 2 → 3: Plan 9 kariyer kaydı 1. bölümden, bugünden başlar ve her şey açıktır (oyuncunun kurduğu
        /// ağ kilitlenmez); serbest oyunda hikâye yok.</summary>
        internal static string Format2To3(string json)
        {
            var d = JsonUtility.FromJson<SaveData>(json);
            if (d == null) return null;
            var all = Unlocks.All();
            d.storyChapter = d.career ? 1 : 0;
            d.storyChapterStart = d.career ? CareerState.AbsoluteDay(d.year, d.day) : 0;
            d.storyKept = d.career ? new bool[3] : Array.Empty<bool>();
            d.storyApproved = 0;
            d.storyApprovedModes = Array.Empty<string>();
            d.storyBestProfit = 0;
            d.storyHasProfit = d.storyComplete = false;
            d.unlockedModes = d.career ? all.Modes.OrderBy(m => m).Select(m => m.ToString()).ToArray() : Array.Empty<string>();
            d.unlockedTiers = d.career ? all.Tiers.OrderBy(t => t).Select(t => t.ToString()).ToArray() : Array.Empty<string>();
            d.format = 3;
            return JsonUtility.ToJson(d);
        }

        /// <summary>Testler geçici bir zincir verir (null = üretim zinciri).</summary>
        internal static Func<string, string>[] StepsForTest;

        [Serializable] sealed class FormatProbe { public int format = -1; }

        public static SaveError Write(string path, SaveData d)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            string tmp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                var bytes = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(d, true));
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                if (File.Exists(path)) File.Replace(tmp, path, path + ".bak");
                else File.Move(tmp, path);
                return SaveError.None;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return SaveError.WriteFailed;
            }
        }

        /// <summary>Ana dosyayı, okunamazsa .bak yedeğini okur. Yeni sürümün kaydı yedeğe düşmez (NewerVersion).</summary>
        public static SaveError Read(string path, out SaveData d)
        {
            var e = ReadOne(path, out d);
            if (e != SaveError.Corrupt) return e;
            var b = ReadOne(path + ".bak", out var backup);
            if (b == SaveError.None) { d = backup; return b; }
            d = null;
            return SaveError.Corrupt;
        }

        static SaveError ReadOne(string path, out SaveData d)
        {
            d = null;
            string json;
            try
            {
                if (!File.Exists(path)) return SaveError.Corrupt;
                json = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return SaveError.Corrupt;
            }
            try
            {
                int format = JsonUtility.FromJson<FormatProbe>(json)?.format ?? -1;
                if (format > SaveData.CurrentFormat) return SaveError.NewerVersion;
                json = Migrate(json, format);
                if (json == null) return SaveError.Corrupt;
                d = JsonUtility.FromJson<SaveData>(json);
                if (d == null) return SaveError.Corrupt;
                d.format = SaveData.CurrentFormat;
                return SaveError.None;
            }
            catch (ArgumentException)   // JsonUtility bozuk JSON'da ArgumentException atar
            {
                d = null;
                return SaveError.Corrupt;
            }
        }

        /// <summary>JSON'u kaynak formattan güncel formata çevirir; zincirde adım yoksa null.</summary>
        internal static string Migrate(string json, int format)
        {
            var steps = StepsForTest ?? Steps;
            if (format < 0) return null;
            for (int f = format; f < SaveData.CurrentFormat; f++)
            {
                if (f >= steps.Length || steps[f] == null) return null;
                json = steps[f](json);
            }
            return json;
        }
    }
}
