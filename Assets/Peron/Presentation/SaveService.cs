using System;
using System.IO;
using System.Linq;
using Peron.Game;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Peron.Presentation
{
    /// <summary>
    /// Oturumun kayıt işleri: elle kayıt (toast "save.saved" / "save.failed"), yıl sonu otomatik kaydı ve
    /// ana menüye dönüşte yalnız kirliyse otomatik kayıt. Yükleme yeni durumu önce kurup doğrular, sonra sahneyi açar.
    /// </summary>
    public sealed class SaveService
    {
        public const string SavedKey = "save.saved", FailedKey = "save.failed", FailedLeaveKey = "save.failed_leave";

        readonly SaveSlots _slots;
        readonly GameSession _session;
        bool _leaveWarned;

        /// <summary>Oyun sahnesindeki oturumun servisi (GameBootstrap kurar); menüde null.</summary>
        public static SaveService Current { get; set; }

        public SaveService(SaveSlots slots, GameSession session)
        {
            _slots = slots ?? throw new ArgumentNullException(nameof(slots));
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _session.YearEndedAfterTick += Autosave;
        }

        public SaveSlots Slots => _slots;

        /// <summary>persistentDataPath/saves; şehir varlığı paket listesinden.</summary>
        public static SaveSlots DefaultSlots()
        {
            var cities = CityPackage.ListCities().Select(c => c.Id).ToList();
            return new SaveSlots(Path.Combine(Application.persistentDataPath, "saves"), cities.Contains);
        }

        public SaveError SaveTo(string slot)
        {
            var e = Write(slot);
            if (e == SaveError.None) _session.Notify(SavedKey);
            return e;
        }

        public void Autosave() => Write(SaveSlots.AutoSlot);

        public void AutosaveIfDirty()
        {
            if (_session.IsDirty) Autosave();
        }

        /// <summary>Ana menüye dönmeden önce: kirliyse otomatik kaydeder. Kayıt başarısızsa bir kez uyarır
        /// ("save.failed_leave") ve false döner; ikinci denemede kayıtsız çıkmaya izin verir.</summary>
        public bool TryLeaveToMenu()
        {
            if (!_session.IsDirty) return true;
            var e = _slots.Save(SaveSlots.AutoSlot, _session.Capture());
            if (e == SaveError.None) { _session.MarkSaved(); return true; }
            if (_leaveWarned) return true;
            _leaveWarned = true;
            _session.Notify(FailedLeaveKey);
            return false;
        }

        SaveError Write(string slot)
        {
            var e = _slots.Save(slot, _session.Capture());
            if (e == SaveError.None) _session.MarkSaved();
            else _session.Notify(FailedKey);
            return e;
        }

        /// <summary>Kaydı okur ve kayıttan oturum kurulabildiğini doğrular; başarıda LaunchRequest.Save'i doldurup
        /// loadScene'i çağırır (varsayılan: Game sahnesi). Hatada onError; mevcut oyun ve LaunchRequest değişmez.</summary>
        public static void LoadAndSwitch(SaveSlots slots, string slot, Action<SaveError> onError, Action loadScene = null)
        {
            var e = slots.Load(slot, out var d);
            if (e == SaveError.None) e = GameSession.TryBuild(d, out _);
            if (e != SaveError.None)
            {
                onError?.Invoke(e);
                return;
            }
            LaunchRequest.Save = d;
            (loadScene ?? (() => AudioDirector.LoadScene(Boot.GameSceneName)))();
        }
    }
}
