using System;
using System.Collections.Generic;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>Steam başarım kimlikleri (Steamworks panosundaki API adlarıyla birebir; docs/steam/basarimlar.md).</summary>
    public static class AchievementIds
    {
        public const string FirstLine = "FIRST_LINE", TenLines = "TEN_LINES", Riders100K = "RIDERS_100K",
            Riders1M = "RIDERS_1M", TutorialDone = "TUTORIAL_DONE", FirstPromise = "FIRST_PROMISE",
            PerfectChapter = "ALL_PROMISES_CHAPTER", TermDone = "TERM_DONE", FirstYear = "FIRST_YEAR";

        /// <summary>Kariyer şehri tamamlandı: ISTANBUL_DONE, ANKARA_DONE, IZMIR_DONE.</summary>
        public static string CityDone(string cityId) =>
            string.IsNullOrEmpty(cityId) ? null : cityId.ToUpperInvariant() + "_DONE";

        public static readonly string[] Cities = { "istanbul", "ankara", "izmir" };

        public static IEnumerable<string> All
        {
            get
            {
                yield return FirstLine; yield return TenLines; yield return Riders100K; yield return Riders1M;
                yield return TutorialDone; yield return FirstPromise; yield return PerfectChapter; yield return TermDone;
                yield return FirstYear;
                foreach (var c in Cities) yield return CityDone(c);
            }
        }
    }

    /// <summary>
    /// Oyun olaylarından başarım çıkarır (saf; Steam'e Unlocked olayıyla gider). Her başarım bir kez açılır;
    /// daha önce açılmış olanlar (Steam'den okunan) yeniden bildirilmez.
    /// </summary>
    public sealed class AchievementTracker
    {
        public const int TenLinesCount = 10;
        public const long Riders100KCount = 100_000, Riders1MCount = 1_000_000;
        /// <summary>Kariyer bölümündeki vaat sayısı (StoryState: 3).</summary>
        public const int PromisesPerChapter = 3;

        readonly HashSet<string> _unlocked;
        readonly bool _fromScratch;

        public event Action<string> Unlocked;

        /// <param name="fromScratch">Boş şehirle başlayan oyun: hat/yolcu eşikleri yalnız burada sayılır (bugünkü ağ
        /// zaten 30+ hat ve yüz binlerce yolcuyla gelir).</param>
        public AchievementTracker(bool fromScratch, IEnumerable<string> already = null)
        {
            _fromScratch = fromScratch;
            _unlocked = already == null ? new HashSet<string>() : new HashSet<string>(already);
        }

        public bool IsUnlocked(string id) => _unlocked.Contains(id);

        /// <summary>OnNetwork'ün hâlâ açabileceği başarım var mı (yoksa çağıran hat saymaz).</summary>
        public bool WantsNetwork => _fromScratch && !(IsUnlocked(AchievementIds.TenLines)
            && IsUnlocked(AchievementIds.Riders100K) && IsUnlocked(AchievementIds.Riders1M));

        /// <summary>Açık hat sayısı ve günlük yolcu (her karede çağrılabilir; ayırma yapmaz). Yalnız boş şehirde.</summary>
        public void OnNetwork(int openLines, long dailyRiders)
        {
            if (!_fromScratch) return;
            if (openLines >= TenLinesCount) Unlock(AchievementIds.TenLines);
            if (dailyRiders >= Riders100KCount) Unlock(AchievementIds.Riders100K);
            if (dailyRiders >= Riders1MCount) Unlock(AchievementIds.Riders1M);
        }

        /// <summary>İnşaatı biten hat hizmete girdi (hazır gelen hatlar bu olayı tetiklemez): her modda sayılır.</summary>
        public void OnLineOpenedByPlayer() => Unlock(AchievementIds.FirstLine);

        public void OnTutorialFinished(bool skipped)
        {
            if (!skipped) Unlock(AchievementIds.TutorialDone);
        }

        public void OnYearEnded() => Unlock(AchievementIds.FirstYear);

        public void OnStory(StoryEvent e, string cityId)
        {
            if (e == null) return;
            switch (e.Kind)
            {
                case StoryEventKind.PromiseKept:
                    Unlock(AchievementIds.FirstPromise);
                    break;
                case StoryEventKind.ChapterClosed:
                    if (e.KeptCount >= PromisesPerChapter) Unlock(AchievementIds.PerfectChapter);
                    break;
                case StoryEventKind.CityCompleted:
                    Unlock(AchievementIds.TermDone);
                    var city = AchievementIds.CityDone(cityId);
                    if (city != null && Array.IndexOf(AchievementIds.Cities, cityId) >= 0) Unlock(city);
                    break;
            }
        }

        void Unlock(string id)
        {
            if (!_unlocked.Add(id)) return;
            Unlocked?.Invoke(id);
        }
    }

    /// <summary>Steam overlay açılınca oyunu duraklatır, kapanınca oyuncunun hızına döndürür (oyuncu arada değiştirdiyse dokunmaz).</summary>
    public sealed class OverlayPause
    {
        readonly SimulationClock _clock;
        int? _resume;

        public OverlayPause(SimulationClock clock) => _clock = clock ?? throw new ArgumentNullException(nameof(clock));

        public void OnOverlay(bool active)
        {
            if (active)
            {
                if (_resume != null || _clock.Speed == 0) return;
                _resume = _clock.Speed;
                _clock.Speed = 0;
            }
            else if (_resume is int speed)
            {
                if (_clock.Speed == 0) _clock.Speed = speed;
                _resume = null;
            }
        }
    }

    /// <summary>Steam ayarı (Resources/steam.json): App ID. 480 = Valve'ın Spacewar test uygulaması (geliştirme).</summary>
    public sealed class SteamConfig
    {
        public const uint TestAppId = 480;
        public uint appId = TestAppId;

        public bool IsTestApp => appId == TestAppId;

        /// <summary>JSON'dan okur; bozuk/boş/0 ise test uygulaması.</summary>
        public static SteamConfig Parse(string json)
        {
            SteamConfig c = null;
            try { c = string.IsNullOrWhiteSpace(json) ? null : UnityEngine.JsonUtility.FromJson<SteamConfig>(json); }
            catch (ArgumentException) { }
            if (c == null || c.appId == 0) c = new SteamConfig();
            return c;
        }
    }
}
