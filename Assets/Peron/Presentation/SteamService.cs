using System;
using System.Collections.Generic;
using Peron.Game;
using UnityEngine;
#if STEAMWORKS_NET
using Steamworks;
#endif

namespace Peron.Presentation
{
    /// <summary>
    /// Steam bağlantısı (Steamworks.NET; docs/specs/2026-12-02-steam-tasarim.md): başlatma, geri çağrılar, başarımlar,
    /// overlay olayı. Steam yoksa (istemci kapalı, -batchmode, editör testleri, DLL yok) Ready=false ve her çağrı etkisiz;
    /// oyunun hiçbir akışı Steam'e bağlı değil. Sahneler arası tek nesne.
    /// </summary>
    public sealed class SteamService : MonoBehaviour
    {
        public const string ConfigResource = "steam";

        static SteamService _current;
        public static SteamService Current => _current;

        public bool Ready { get; private set; }
        public SteamConfig Config { get; private set; }

        /// <summary>Overlay açıldı (true) / kapandı (false).</summary>
        public event Action<bool> OverlayChanged;

#if STEAMWORKS_NET
        Callback<GameOverlayActivated_t> _overlay;
#endif

        public static SteamService Ensure()
        {
            if (_current != null) return _current;
            var go = new GameObject("SteamService");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            _current = go.AddComponent<SteamService>();
            _current.Init();
            return _current;
        }

        public static SteamConfig LoadConfig()
        {
            var asset = Resources.Load<TextAsset>(ConfigResource);
            return SteamConfig.Parse(asset != null ? asset.text : null);
        }

        void Init()
        {
            Config = LoadConfig();
            if (!Application.isPlaying || Application.isBatchMode) return;   // testler ve duman testleri Steam'siz
#if STEAMWORKS_NET
            try
            {
                if (!Packsize.Test() || !DllCheck.Test())
                {
                    Debug.LogWarning("Steam: steam_api64.dll uyumsuz; Steam'siz devam.");
                    return;
                }
                // Gerçek App ID ile Steam dışından açılırsa Steam üzerinden yeniden başlat (test uygulamasında yapılmaz).
                if (!Config.IsTestApp && !Application.isEditor && SteamAPI.RestartAppIfNecessary(new AppId_t(Config.appId)))
                {
                    Application.Quit();
                    return;
                }
                Ready = SteamAPI.Init();
                if (!Ready)
                {
                    Debug.Log("Steam: başlatılamadı (istemci kapalı ya da steam_appid.txt yok); Steam'siz devam.");
                    return;
                }
                _overlay = Callback<GameOverlayActivated_t>.Create(OnOverlay);
            }
            catch (Exception e)   // DLL yok/uyumsuz (DllNotFound, EntryPointNotFound, BadImageFormat): Steam'siz devam
            {
                Debug.LogWarning("Steam: " + e.GetType().Name + ": " + e.Message);
                Ready = false;
            }
#endif
        }

#if STEAMWORKS_NET
        void OnOverlay(GameOverlayActivated_t e) => OverlayChanged?.Invoke(e.m_bActive != 0);
#endif

        void Update()
        {
#if STEAMWORKS_NET
            if (Ready) SteamAPI.RunCallbacks();
#endif
        }

        /// <summary>Steam'de açık olan başarımlar (tracker yeniden bildirmesin diye); Steam yoksa boş.</summary>
        public IEnumerable<string> UnlockedAchievements()
        {
            var list = new List<string>();
#if STEAMWORKS_NET
            if (!Ready) return list;
            foreach (var id in AchievementIds.All)
                if (SteamUserStats.GetAchievement(id, out bool done) && done) list.Add(id);
#endif
            return list;
        }

        public void Unlock(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            Debug.Log("Achievement: " + id);
#if STEAMWORKS_NET
            if (!Ready) return;
            SteamUserStats.SetAchievement(id);
            SteamUserStats.StoreStats();
#endif
        }

        void OnDestroy()
        {
            if (_current == this) _current = null;
#if STEAMWORKS_NET
            if (Ready)
            {
                _overlay?.Dispose();
                SteamAPI.Shutdown();
                Ready = false;
            }
#endif
        }
    }
}
