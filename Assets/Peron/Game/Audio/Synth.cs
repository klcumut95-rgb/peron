using System;

namespace Peron.Game
{
    public enum Sfx { Click, Pop, Swoosh, Reward, Error }

    /// <summary>Müzik katmanları: Pad hep çalar, Arp ilk hatla, Beat dört hatla gelir (AudioMix.MusicLayers).</summary>
    public enum MusicLayer { Pad, Arp, Beat }

    /// <summary>
    /// Oyunun bütün sesleri burada, kodla üretilir (özgün; dosya ve lisans yok — docs/specs/2026-12-02-ses-tasarim.md).
    /// Çıktı 44,1 kHz mono float örnekleri; deterministik (sabit tohumlu gürültü). Tepe −3 dBFS'nin altında.
    /// </summary>
    public static class Synth
    {
        public const int Rate = 44100;
        public const double Bpm = 72;
        /// <summary>Müzik döngüsü: 4 ölçü × 4 vuruş.</summary>
        public static readonly int LoopSamples = (int)Math.Round(16 * 60.0 / Bpm * Rate);

        const float SfxPeak = 0.5f, AmbientPeak = 0.4f;
        /// <summary>Katman başına tepe: üç katman birlikte ~0,7'yi geçmesin (ortam ve efektlere pay kalsın).</summary>
        public const float MusicPeak = 0.33f;
        /// <summary>Üç müzik katmanının toplamı için üst sınır (AudioTests doğrular).</summary>
        public const float MusicSumPeak = 0.71f;
        const double TwoPi = Math.PI * 2;

        // ---- Efektler ----

        public static float[] Make(Sfx s)
        {
            switch (s)
            {
                case Sfx.Click: return Click();
                case Sfx.Pop: return Pop();
                case Sfx.Swoosh: return Swoosh();
                case Sfx.Reward: return Reward();
                case Sfx.Error: return Error();
                default: throw new ArgumentOutOfRangeException(nameof(s));
            }
        }

        /// <summary>Yumuşak "tık": iki kısa sinüs, hızlı sönüm.</summary>
        static float[] Click()
        {
            var x = new float[Samples(0.05)];
            for (int i = 0; i < x.Length; i++)
            {
                double t = (double)i / Rate, e = Math.Exp(-t * 90);
                x[i] = (float)(e * (Math.Sin(TwoPi * 1750 * t) * 0.6 + Math.Sin(TwoPi * 880 * t) * 0.4));
            }
            return Finish(x, SfxPeak * 0.7f);
        }

        /// <summary>Durak "pop"u: aşağı kayan perde.</summary>
        static float[] Pop()
        {
            var x = new float[Samples(0.12)];
            double phase = 0;
            for (int i = 0; i < x.Length; i++)
            {
                double t = (double)i / Rate;
                double f = 520 + 480 * Math.Exp(-t * 40);
                phase += TwoPi * f / Rate;
                x[i] = (float)(Math.Exp(-t * 28) * Math.Sin(phase));
            }
            return Finish(x, SfxPeak);
        }

        /// <summary>Panel "swoosh"u: kesimi kayan süzgeçli gürültü, sinüs zarf.</summary>
        static float[] Swoosh()
        {
            int n = Samples(0.3);
            var x = new float[n];
            var rng = new Rng(7);
            double y = 0;
            for (int i = 0; i < n; i++)
            {
                double u = (double)i / n;
                double cutoff = 300 + 3200 * Math.Sin(Math.PI * u);
                double a = 1 - Math.Exp(-TwoPi * cutoff / Rate);
                y += a * (rng.Next() - y);
                x[i] = (float)(y * Math.Pow(Math.Sin(Math.PI * u), 2));
            }
            return Finish(x, SfxPeak * 0.6f);
        }

        /// <summary>Ödül: üç notalık yükselen çan arpeji (Re majör üçlüsü).</summary>
        static float[] Reward()
        {
            var x = new float[Samples(0.62)];
            double[] notes = { 587.33, 739.99, 880.0 };
            for (int k = 0; k < notes.Length; k++)
                Bell(x, Samples(0.11 * k), notes[k], 0.45, 1.0 - 0.1 * k);
            return Finish(x, SfxPeak);
        }

        /// <summary>Hata: iki alçak, yumuşak ton (inen).</summary>
        static float[] Error()
        {
            var x = new float[Samples(0.24)];
            // İki ton üst üste eklenir; her biri kendi zarfıyla sıfıra iner (ton geçişinde basamak/çıt olmaz).
            ErrorTone(x, 0.0, 233.08);
            ErrorTone(x, 0.11, 196.0);
            return Finish(x, SfxPeak * 0.8f);
        }

        static void ErrorTone(float[] x, double start, double f)
        {
            const double len = 0.13, tail = 0.03;
            int from = Samples(start), to = Math.Min(x.Length, from + Samples(len));
            for (int i = from; i < to; i++)
            {
                double local = (double)(i - from) / Rate;
                double e = Math.Min(1, local * 200) * Math.Exp(-local * 14) * Math.Min(1, (len - local) / tail);
                x[i] += (float)(e * (Math.Sin(TwoPi * f * local) + 0.25 * Math.Sin(TwoPi * 3 * f * local)));
            }
        }

        // ---- Ortam ----

        /// <summary>Şehir uğultusu: alçak geçiren kahverengi gürültü, yavaş nefes alan genlik; dikişsiz döngü.</summary>
        public static float[] CityHum(float seconds)
        {
            int n = Samples(seconds), fade = Samples(0.5);
            var raw = new float[n + fade];
            var rng = new Rng(11);
            double lp1 = 0, lp2 = 0;
            double a = 1 - Math.Exp(-TwoPi * 160 / Rate);
            for (int i = 0; i < raw.Length; i++)
            {
                lp1 += a * (rng.Next() - lp1);
                lp2 += a * (lp1 - lp2);
                double swell = 0.8 + 0.2 * Math.Sin(TwoPi * 2 * i / n);
                raw[i] = (float)(lp2 * swell);
            }
            return Normalize(Loop(raw, n, fade), AmbientPeak);
        }

        /// <summary>Kıyı dalgaları: döngü başına üç dalga kabarması, her biri süzgeçli gürültü.</summary>
        public static float[] Waves(float seconds)
        {
            int n = Samples(seconds);
            var x = new float[n];
            var rng = new Rng(23);
            double y = 0;
            for (int i = 0; i < n; i++)
            {
                double u = (double)i / n;
                double swell = Math.Pow(0.5 - 0.5 * Math.Cos(TwoPi * 3 * u), 2);
                double cutoff = 400 + 1400 * swell;
                double a = 1 - Math.Exp(-TwoPi * cutoff / Rate);
                y += a * (rng.Next() - y);
                x[i] = (float)(y * swell);
            }
            return Normalize(x, AmbientPeak);
        }

        // ---- Müzik (Re dorian, 72 BPM) ----

        // Dm9 – B♭maj7 – C6 – Am7 (Hz)
        static readonly double[][] Chords =
        {
            new[] { 146.83, 174.61, 220.00, 261.63, 329.63 },
            new[] { 116.54, 146.83, 174.61, 220.00 },
            new[] { 130.81, 164.81, 196.00, 220.00 },
            new[] { 110.00, 130.81, 164.81, 196.00 },
        };

        public static float[] Music(MusicLayer layer)
        {
            var x = new float[LoopSamples];
            int bar = LoopSamples / 4;
            int eighth = LoopSamples / 32;
            switch (layer)
            {
                case MusicLayer.Pad:
                    for (int b = 0; b < 4; b++)
                        foreach (var f in Chords[b]) Pad(x, b * bar, bar, f);
                    break;
                case MusicLayer.Arp:
                    // Akor tonlarında yukarı-aşağı sekizlikler; Dm ölçüsünde 6. sekizlik "E♭" renk notası (makam esintisi).
                    int[] order = { 0, 1, 2, 3, 2, 1, 2, 3 };
                    for (int b = 0; b < 4; b++)
                        for (int k = 0; k < 8; k++)
                        {
                            var ch = Chords[b];
                            double f = ch[order[k] % ch.Length] * 2;
                            if (b == 0 && k == 5) f = 311.13 * 2;
                            Pluck(x, b * bar + k * eighth, f, 0.35 * (k % 2 == 0 ? 1.0 : 0.7));
                        }
                    break;
                case MusicLayer.Beat:
                    var rng = new Rng(31);
                    for (int q = 0; q < 16; q++)
                        if (q % 2 == 0) Kick(x, q * 2 * eighth, q % 4 == 0 ? 1.0 : 0.7);
                    for (int e = 0; e < 32; e++)
                        if (e % 2 == 1) Shaker(x, e * eighth, rng, 0.25);
                    break;
            }
            return Normalize(x, MusicPeak);
        }

        static void Pad(float[] x, int start, int length, double f)
        {
            int att = Samples(0.6);
            for (int i = 0; i < length; i++)
            {
                double t = (double)i / Rate;
                double e = Math.Min(1.0, Math.Min((double)i / att, (double)(length - i) / att));
                e = e * e * (3 - 2 * e);
                double s = Math.Sin(TwoPi * f * t) + 0.6 * Math.Sin(TwoPi * f * 1.004 * t) + 0.2 * Math.Sin(TwoPi * 2 * f * t);
                x[start + i] += (float)(0.18 * e * s);
            }
        }

        /// <summary>Kısa, yumuşak tel sesi; kuyruğu döngü başına sarılır (dikişsiz).</summary>
        static void Pluck(float[] x, int start, double f, double amp)
        {
            int len = Samples(0.9), att = Samples(0.004);
            for (int i = 0; i < len; i++)
            {
                double t = (double)i / Rate;
                double e = Math.Min(1.0, (double)i / att) * Math.Exp(-t * 5.5);
                double s = Math.Sin(TwoPi * f * t) + 0.3 * Math.Exp(-t * 12) * Math.Sin(TwoPi * 2 * f * t);
                x[(start + i) % x.Length] += (float)(amp * e * s);
            }
        }

        static void Bell(float[] x, int start, double f, double len, double amp)
        {
            int n = Math.Min(Samples(len), x.Length - start), att = Samples(0.003);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / Rate;
                double e = Math.Min(1.0, (double)i / att) * Math.Exp(-t * 7);
                double s = Math.Sin(TwoPi * f * t) + 0.35 * Math.Sin(TwoPi * 2.76 * f * t) * Math.Exp(-t * 10);
                x[start + i] += (float)(amp * e * s);
            }
        }

        static void Kick(float[] x, int start, double amp)
        {
            int len = Samples(0.35), att = Samples(0.003);
            double phase = 0;
            for (int i = 0; i < len; i++)
            {
                double t = (double)i / Rate;
                phase += TwoPi * (48 + 60 * Math.Exp(-t * 30)) / Rate;
                double e = Math.Min(1.0, (double)i / att) * Math.Exp(-t * 9);
                x[(start + i) % x.Length] += (float)(amp * e * Math.Sin(phase));
            }
        }

        static void Shaker(float[] x, int start, Rng rng, double amp)
        {
            int len = Samples(0.06), att = Samples(0.004);
            double prev = 0;
            for (int i = 0; i < len; i++)
            {
                double t = (double)i / Rate;
                double n = rng.Next(), hp = n - prev;   // kaba yüksek geçiren
                prev = n;
                double e = Math.Min(1.0, (double)i / att) * Math.Exp(-t * 60);
                x[(start + i) % x.Length] += (float)(amp * e * hp);
            }
        }

        // ---- Yardımcılar ----

        static int Samples(double seconds) => (int)Math.Round(seconds * Rate);

        /// <summary>Uçlara 5 ms yumuşatma (tık yok) ve tepe düzeyi.</summary>
        static float[] Finish(float[] x, float peak)
        {
            int f = Math.Min(Samples(0.005), x.Length / 2);
            for (int i = 0; i < f; i++)
            {
                float g = (float)i / f;
                x[i] *= g;
                x[x.Length - 1 - i] *= g;
            }
            return Normalize(x, peak);
        }

        static float[] Normalize(float[] x, float peak)
        {
            float m = 0;
            foreach (var v in x) m = Math.Max(m, Math.Abs(v));
            if (m <= 0) return x;
            float k = peak / m;
            for (int i = 0; i < x.Length; i++) x[i] *= k;
            return x;
        }

        /// <summary>Uzun ham sinyalden n örneklik dikişsiz döngü: kuyruk başa çapraz geçişle karıştırılır.</summary>
        static float[] Loop(float[] raw, int n, int fade)
        {
            var x = new float[n];
            Array.Copy(raw, x, n);
            for (int i = 0; i < fade; i++)
            {
                float g = (float)i / fade;
                x[i] = raw[i] * g + raw[n + i] * (1 - g);
            }
            return x;
        }

        /// <summary>Sabit tohumlu xorshift; [-1, 1).</summary>
        sealed class Rng
        {
            uint _s;
            public Rng(uint seed) { _s = seed * 2654435761u | 1; }
            public double Next()
            {
                _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5;
                return _s / 2147483648.0 - 1.0;
            }
        }
    }
}
