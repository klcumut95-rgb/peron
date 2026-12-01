using System.Collections;
using System.Collections.Generic;
using Peron.Game;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Peron.Presentation
{
    /// <summary>
    /// Oyunun tek ses yöneticisi (sahneler arası yaşar): üç müzik katmanı, iki ortam döngüsü ve efektler. Bütün clip'ler
    /// Synth'ten bir kez üretilir. Düzeyler her karede hedefe yumuşakça yaklaşır (Step); kurallar AudioMix'te.
    /// Ses aygıtı yoksa (sunucu, -batchmode) sessizce çalışmaya devam eder.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        public const float FadeSeconds = 0.8f, SceneFadeSeconds = 1f, SceneFadeOutSeconds = 0.35f;

        static AudioDirector _current;
        static readonly Dictionary<Sfx, AudioClip> SfxClips = new Dictionary<Sfx, AudioClip>();

        readonly AudioSource[] _music = new AudioSource[3];
        readonly AudioLowPassFilter[] _musicFilter = new AudioLowPassFilter[3];
        readonly float[] _layerGain = new float[3];
        AudioSource _hum, _waves, _sfx;
        float _musicGain = 1f, _cutoff = AudioMix.OpenCutoffHz, _sceneGain, _sceneTarget = 1f;
        bool _loading;
        float _humTarget = 0.6f, _wavesTarget = 0.3f, _humGain, _wavesGain, _night;
        /// <summary>Gece şehir uğultusu bu oranda kısılır (şehir sakinleşir).</summary>
        public const float NightHumCut = 0.3f;
        int _layers = 1;
        MusicTarget _target = AudioMix.MusicTarget(false, false);

        VolumeSettings _fixedVolume;

        /// <summary>Ses ayarları: testlerde verilen nesne, oyunda her zaman SettingsService.Volume (yeniden Init edilse de güncel).</summary>
        public VolumeSettings Volume => _fixedVolume ?? SettingsService.Volume;
        public int PlayedCount { get; private set; }
        public Sfx? LastPlayed { get; private set; }
        public bool Playing { get; private set; }

        public static AudioDirector Current => _current;

        /// <summary>Yoksa kurar (ayarlar SettingsService.Volume'dan).</summary>
        public static AudioDirector Ensure() => Ensure(null);

        /// <summary>Yoksa kurar; volume verilirse (testler) o nesneyi okur, null ise SettingsService.Volume'u.</summary>
        public static AudioDirector Ensure(VolumeSettings volume)
        {
            if (_current != null) return _current;
            var go = new GameObject("AudioDirector");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            _current = go.AddComponent<AudioDirector>();
            _current.Init(volume);
            return _current;
        }

        void Init(VolumeSettings volume)
        {
            _fixedVolume = volume;
            for (int i = 0; i < 3; i++)
            {
                var child = new GameObject("Music" + (MusicLayer)i);
                child.transform.SetParent(transform, false);
                _music[i] = Source(child, Clip("music-" + (MusicLayer)i, Synth.Music((MusicLayer)i)), true);
                _musicFilter[i] = child.AddComponent<AudioLowPassFilter>();
                _musicFilter[i].cutoffFrequency = AudioMix.OpenCutoffHz;
            }
            _hum = Source(gameObject, Clip("ambient-hum", Synth.CityHum(8f)), true);
            _waves = Source(gameObject, Clip("ambient-waves", Synth.Waves(9f)), true);
            _sfx = Source(gameObject, null, false);
            if (Application.isPlaying)
            {
                double at = AudioSettings.dspTime + 0.1;
                foreach (var m in _music) m.PlayScheduled(at);   // katmanlar örnek doğruluğunda birlikte
                _hum.Play();
                _waves.Play();
                SceneManager.sceneLoaded += OnSceneLoaded;
            }
            Playing = true;
            EnsureListener();
            Step(0f);
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_current == this) _current = null;
            // Çalışma anında üretilen döngü clip'leri (efektler paylaşımlı önbellekte kalır).
            foreach (var m in _music) Free(m != null ? m.clip : null);
            Free(_hum != null ? _hum.clip : null);
            Free(_waves != null ? _waves.clip : null);
        }

        static void Free(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            _sceneGain = 0f;   // sahne geçişinde müzik ve ortam 1 sn'de yeniden gelir
            _sceneTarget = 1f;
            _loading = false;
            EnsureListener();
        }

        /// <summary>Müzik ve ortam SceneFadeOutSeconds içinde söner (sonra sahne yüklenir; yükleyince yeniden gelir).</summary>
        public void BeginSceneFadeOut() => _sceneTarget = 0f;

        public float SceneGain => _sceneGain;

        /// <summary>
        /// Sahne değiştirir: önce sesi kısa sürede söndürür ki eşzamanlı yüklemenin takılmasında döngüler tam düzeyde
        /// çalıp sonra kesilmesin. Yönetici yoksa (veya oyun dışında) hemen yükler. Söndürme sürerken gelen ikinci istek yok sayılır.
        /// </summary>
        public static void LoadScene(string name)
        {
            var d = _current;
            if (d == null || !Application.isPlaying || !d.isActiveAndEnabled)
            {
                SceneManager.LoadScene(name);
                return;
            }
            if (d._loading) return;
            d._loading = true;
            d.StartCoroutine(d.FadeThenLoad(name));
        }

        IEnumerator FadeThenLoad(string name)
        {
            BeginSceneFadeOut();
            float until = Time.realtimeSinceStartup + SceneFadeOutSeconds + 0.2f;
            while (_sceneGain > 0.001f && Time.realtimeSinceStartup < until) yield return null;
            SceneManager.LoadScene(name);
        }

        /// <summary>Sahnede dinleyici yoksa yöneticiye ekler (bütün sesler 2B).</summary>
        void EnsureListener()
        {
            if (!Application.isPlaying) return;
            var own = GetComponent<AudioListener>();
            bool other = false;
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (l != own && l.enabled) other = true;
            if (!other && own == null) gameObject.AddComponent<AudioListener>();
            else if (other && own != null) Destroy(own);
        }

        static AudioSource Source(GameObject go, AudioClip clip, bool loop)
        {
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = loop;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.volume = 0f;
            return s;
        }

        static AudioClip Clip(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, Synth.Rate, false);
            c.SetData(data, 0);
            return c;
        }

        /// <summary>Müzik bağlamı: açık hat sayısı (katmanlar), duraklatma (süzgeç), rapor/kart (kısma).</summary>
        public void SetMusicContext(int openLines, bool paused, bool ducked)
        {
            _layers = AudioMix.MusicLayers(openLines);
            _target = AudioMix.MusicTarget(paused, ducked);
        }

        /// <summary>Ortam: şehir uğultusu ve dalga düzeyi (0–1; kamera yüksekliği ve kıyıya göre).</summary>
        public void SetAmbient(float hum, float waves)
        {
            _humTarget = Mathf.Clamp01(hum);
            _wavesTarget = Mathf.Clamp01(waves);
        }

        /// <summary>Gece miktarı (0–1; DayNight yazar).</summary>
        public void SetNight(float night) => _night = float.IsNaN(night) ? 0f : Mathf.Clamp01(night);

        float _lastAt = -1f;

        public void Play(Sfx s)
        {
            // Aynı ses aynı anda iki yoldan gelirse (ör. hat kuruldu + hat açıldı) bir kez çalar.
            float now = Time.realtimeSinceStartup;
            if (LastPlayed == s && now - _lastAt < 0.08f && _lastAt >= 0f) return;
            _lastAt = now;
            PlayedCount++;
            LastPlayed = s;
            if (!SfxClips.TryGetValue(s, out var clip) || clip == null)
                SfxClips[s] = clip = Clip("sfx-" + s, Synth.Make(s));
            float v = AudioMix.Volume(Volume.Master, Volume.Effects);
            if (v > 0f && Application.isPlaying) _sfx.PlayOneShot(clip, v);
        }

        void Update() => Step(Time.unscaledDeltaTime);

        /// <summary>Düzeyleri hedefe yaklaştırıp kaynaklara yazar (testler elle çağırır).</summary>
        public void Step(float dt)
        {
            float k = dt <= 0f ? 0f : Mathf.Clamp01(dt / FadeSeconds);
            _sceneGain = Mathf.MoveTowards(_sceneGain, _sceneTarget, dt / (_sceneTarget < _sceneGain ? SceneFadeOutSeconds : SceneFadeSeconds));
            _musicGain = Mathf.Lerp(_musicGain, _target.Gain, k);
            _cutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(_cutoff), Mathf.Log(_target.CutoffHz), k));
            float music = AudioMix.Volume(Volume.Master, Volume.Music) * _musicGain * _sceneGain;
            for (int i = 0; i < 3; i++)
            {
                _layerGain[i] = Mathf.MoveTowards(_layerGain[i], i < _layers ? 1f : 0f, dt / FadeSeconds);
                _music[i].volume = music * _layerGain[i];
                _musicFilter[i].cutoffFrequency = _cutoff;
            }
            _humGain = Mathf.Lerp(_humGain, _humTarget, k);
            _wavesGain = Mathf.Lerp(_wavesGain, _wavesTarget, k);
            float amb = AudioMix.Volume(Volume.Master, Volume.Ambient) * _sceneGain;
            _hum.volume = amb * _humGain * (1f - NightHumCut * _night);
            _waves.volume = amb * _wavesGain;
        }

        /// <summary>Testler için: katmanın şu anki ses düzeyi ve süzgeç kesimi.</summary>
        public float MusicVolume(MusicLayer l) => _music[(int)l].volume;
        public float MusicCutoff => _cutoff;
        public float HumVolume => _hum.volume;
        public float WavesVolume => _waves.volume;
        public AudioClip MusicClip(MusicLayer l) => _music[(int)l].clip;
    }
}
