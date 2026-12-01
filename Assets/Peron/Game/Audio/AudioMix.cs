using System;

namespace Peron.Game
{
    /// <summary>Müziğin hedef düzeyi: kazanç (doğrusal) ve alçak geçiren kesim frekansı.</summary>
    public sealed record MusicTarget(float Gain, float CutoffHz);

    /// <summary>Ses düzeyi kuralları (saf; AudioDirector uygular).</summary>
    public static class AudioMix
    {
        public const float SilentDb = -80f;
        public const float OpenCutoffHz = 22000f, PausedCutoffHz = 800f;

        static float Clamp01(float pct) => float.IsNaN(pct) ? 0f : Math.Max(0f, Math.Min(100f, pct)) / 100f;

        /// <summary>Yüzde → dB: 20·log10(v); 0 (ya da NaN) sessiz.</summary>
        public static float ToDb(float pct)
        {
            float v = Clamp01(pct);
            return v <= 0 ? SilentDb : Math.Max(SilentDb, 20f * (float)Math.Log10(v));
        }

        /// <summary>Ana sürgü × kanal sürgüsü (doğrusal 0–1).</summary>
        public static float Volume(float masterPct, float channelPct) => Clamp01(masterPct) * Clamp01(channelPct);

        /// <summary>Adaptif müzik: boş şehirde yalnız pad; ilk hatla arpej; dört hatla ritim.</summary>
        public static int MusicLayers(int openLines) => openLines >= 4 ? 3 : openLines >= 1 ? 2 : 1;

        /// <summary>Duraklatmada müzik "uzaklaşır" (süzgeç + biraz kısılır); rapor/kart açıkken −6 dB.</summary>
        public static MusicTarget MusicTarget(bool paused, bool ducked) =>
            new MusicTarget((ducked ? 0.5f : 1f) * (paused ? 0.6f : 1f), paused ? PausedCutoffHz : OpenCutoffHz);
    }

    /// <summary>Ses sürgüleri (0–100 %), ayar deposunda saklanır.</summary>
    public sealed class VolumeSettings
    {
        public const string MasterKey = "peron.settings.vol.master", MusicKey = "peron.settings.vol.music",
            AmbientKey = "peron.settings.vol.ambient", EffectsKey = "peron.settings.vol.effects";
        public const float DefaultMaster = 80, DefaultMusic = 60, DefaultAmbient = 70, DefaultEffects = 80;

        float _master = DefaultMaster, _music = DefaultMusic, _ambient = DefaultAmbient, _effects = DefaultEffects;

        public float Master { get => _master; set => _master = Clamp(value); }
        public float Music { get => _music; set => _music = Clamp(value); }
        public float Ambient { get => _ambient; set => _ambient = Clamp(value); }
        public float Effects { get => _effects; set => _effects = Clamp(value); }

        public event Action Changed;

        static float Clamp(float v) => float.IsNaN(v) ? 0f : Math.Max(0f, Math.Min(100f, v));

        public static VolumeSettings Load(ISettingsStore store) => new VolumeSettings
        {
            Master = store.GetFloat(MasterKey, DefaultMaster),
            Music = store.GetFloat(MusicKey, DefaultMusic),
            Ambient = store.GetFloat(AmbientKey, DefaultAmbient),
            Effects = store.GetFloat(EffectsKey, DefaultEffects),
        };

        public void Save(ISettingsStore store)
        {
            store.SetFloat(MasterKey, _master);
            store.SetFloat(MusicKey, _music);
            store.SetFloat(AmbientKey, _ambient);
            store.SetFloat(EffectsKey, _effects);
            store.Flush();
        }

        /// <summary>Sürgü değişti: dinleyenlere (AudioDirector) haber verir.</summary>
        public void NotifyChanged() => Changed?.Invoke();
    }
}
