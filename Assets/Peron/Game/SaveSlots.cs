using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>Kayıt listesinde bir satır: dosyanın üst bilgisi (tam geri kurma yapılmaz).</summary>
    public sealed class SaveSlotInfo
    {
        public string Slot;
        public bool IsAuto, Exists, CityAvailable;
        public string CityId, Mode, SavedAtUtc;
        public int Year, Day;
        /// <summary>Kariyer hikâyesinin bölümü (0 = hikâye yok).</summary>
        public int StoryChapter;
        public long Balance;
        public SaveError Error;
    }

    /// <summary>5 elle kayıt yeri (slot-1…slot-5) ve 1 otomatik yer (auto); her biri klasörde "&lt;ad&gt;.json".</summary>
    public sealed class SaveSlots
    {
        public const int ManualCount = 5;
        public const string AutoSlot = "auto";

        readonly string _dir;
        readonly Func<string, bool> _cityExists;

        public SaveSlots(string directory, Func<string, bool> cityExists)
        {
            _dir = directory ?? throw new ArgumentNullException(nameof(directory));
            _cityExists = cityExists ?? throw new ArgumentNullException(nameof(cityExists));
        }

        /// <summary>Önce auto, sonra slot-1…slot-5.</summary>
        public static IReadOnlyList<string> All { get; } =
            new[] { AutoSlot }.Concat(Enumerable.Range(1, ManualCount).Select(i => "slot-" + i)).ToArray();

        public string PathOf(string slot)
        {
            if (!All.Contains(slot)) throw new ArgumentException("Bilinmeyen kayıt yeri: " + slot, nameof(slot));
            return Path.Combine(_dir, slot + ".json");
        }

        public IReadOnlyList<SaveSlotInfo> List() => All.Select(Info).ToList();

        /// <summary>Yüklenebilir kayıtların en yenisi; yoksa null.</summary>
        public SaveSlotInfo Latest() =>
            List().Where(i => i.Exists && i.Error == SaveError.None && i.CityAvailable)
                  .Select(i => (info: i, at: ParseTime(i.SavedAtUtc)))
                  .Where(x => x.at.HasValue)
                  .OrderByDescending(x => x.at.Value)
                  .Select(x => x.info)
                  .FirstOrDefault();

        public SaveError Save(string slot, SaveData d) => SaveFile.Write(PathOf(slot), d);

        public SaveError Load(string slot, out SaveData d)
        {
            var e = SaveFile.Read(PathOf(slot), out d);
            if (e != SaveError.None) { d = null; return e; }
            if (!_cityExists(d.cityId)) { d = null; return SaveError.CityMissing; }
            return SaveError.None;
        }

        SaveSlotInfo Info(string slot)
        {
            string path = PathOf(slot);
            var info = new SaveSlotInfo { Slot = slot, IsAuto = slot == AutoSlot };
            info.Exists = File.Exists(path) || File.Exists(path + ".bak");
            if (!info.Exists) return info;
            info.Error = SaveFile.Read(path, out var d);
            if (d == null) return info;
            info.CityId = d.cityId; info.Mode = d.mode; info.SavedAtUtc = d.savedAtUtc;
            info.Year = d.year; info.Day = d.day; info.Balance = d.balance; info.StoryChapter = d.storyChapter;
            info.CityAvailable = d.cityId != null && _cityExists(d.cityId);
            return info;
        }

        static DateTime? ParseTime(string s) =>
            DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t) ? t.ToUniversalTime() : (DateTime?)null;
    }
}
