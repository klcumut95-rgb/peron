using System;
using System.Collections.Generic;
using System.Linq;

namespace Peron.Simulation
{
    /// <summary>Vaat türleri (tasarım §5.2).</summary>
    public enum PromiseKind { District, Riders, Profit, Support, Mode, Projects }

    /// <summary>Bir seçim vaadi. Target: District 0–1 oran, Support 0–100, Riders/Projects adet, Profit ₺, Mode 1.
    /// Metin anahtarı "career.promise." + tür (küçük harf).</summary>
    public sealed record PromiseSpec(string Id, PromiseKind Kind, double Target, string District = null,
        TransitMode Mode = default)
    {
        public string TextKey => "career.promise." + Kind.ToString().ToLowerInvariant();
    }

    /// <summary>Bir bölüm: sahne anahtarı ("career.&lt;şehir&gt;.&lt;n&gt;" → .headline / .advisor), 3 vaat, kapanış ödülü.</summary>
    public sealed record ChapterSpec(int Number, string SceneKey, IReadOnlyList<PromiseSpec> Promises,
        IReadOnlyList<TransitMode> UnlockModes, IReadOnlyList<VehicleTier> UnlockTiers);

    /// <summary>Bir şehrin başkanlık dönemi: 4 bölüm ve bitince açılan şehir (son şehirde null).</summary>
    public sealed record CityCareer(string CityId, IReadOnlyList<ChapterSpec> Chapters, string NextCity);

    /// <summary>Kariyer içeriği (tasarım §5.4). Sayılar denge için ilk tahmindir; StoryFreeTick testi bekleyerek
    /// tutulmadıklarını doğrular.</summary>
    public static class CareerCatalog
    {
        public const int ChapterDays = 730;
        public static readonly string[] CityOrder = { "istanbul", "ankara", "izmir" };

        static readonly TransitMode[] NoModes = new TransitMode[0];
        static readonly VehicleTier[] NoTiers = new VehicleTier[0];

        static PromiseSpec District(string city, int ch, string district, double share) =>
            new PromiseSpec($"{city}.{ch}.district.{district}", PromiseKind.District, share, district);
        static PromiseSpec Riders(string city, int ch, long n) => new PromiseSpec($"{city}.{ch}.riders", PromiseKind.Riders, n);
        static PromiseSpec Profit(string city, int ch, long lira) => new PromiseSpec($"{city}.{ch}.profit", PromiseKind.Profit, lira);
        static PromiseSpec Support(string city, int ch, double s) => new PromiseSpec($"{city}.{ch}.support", PromiseKind.Support, s);
        static PromiseSpec Mode(string city, int ch, TransitMode m) =>
            new PromiseSpec($"{city}.{ch}.mode.{m}", PromiseKind.Mode, 1, null, m);
        static PromiseSpec Projects(string city, int ch, int n) => new PromiseSpec($"{city}.{ch}.projects", PromiseKind.Projects, n);

        static ChapterSpec Chapter(string city, int n, PromiseSpec[] promises, TransitMode[] modes, VehicleTier[] tiers) =>
            new ChapterSpec(n, $"career.{city}.{n}", promises, modes, tiers);

        /// <summary>Üç şehirde aynı ödül sırası: 1 tramvay, 2 büyük modeller, 3 füniküler + hızlı model.</summary>
        static CityCareer Build(string city, string next, string d1, double s1, string d2, double s2, string d3, double s3,
            string d4, double s4, long r1, long r3, long r4, long profit) =>
            new CityCareer(city, new[]
            {
                Chapter(city, 1, new[] { District(city, 1, d1, s1), Riders(city, 1, r1), Profit(city, 1, profit) },
                    new[] { TransitMode.Tram }, NoTiers),
                Chapter(city, 2, new[] { Mode(city, 2, TransitMode.Tram), District(city, 2, d2, s2), Support(city, 2, 65) },
                    NoModes, new[] { VehicleTier.Large }),
                Chapter(city, 3, new[] { District(city, 3, d3, s3), Riders(city, 3, r3), Support(city, 3, 70) },
                    new[] { TransitMode.Funicular }, new[] { VehicleTier.Fast }),
                Chapter(city, 4, new[] { District(city, 4, d4, s4), Projects(city, 4, 3), Riders(city, 4, r4) },
                    NoModes, NoTiers),
            }, next);

        static readonly Dictionary<string, CityCareer> Cities = new Dictionary<string, CityCareer>(StringComparer.Ordinal)
        {
            ["istanbul"] = Build("istanbul", "ankara", "Beykoz", 0.25, "Gebze", 0.20, "Şile", 0.20, "Çatalca", 0.20,
                1_000_000, 1_300_000, 1_600_000, 3_000_000_000),
            // Ankara ve İzmir: İstanbul'la aynı oranlar — bugünkü yolcunun ~+%6 / +%35 / +%70'i, bugünkü yıllık kârın
            // ~2,3 katı; ilçeler ızgarada nüfuslu ve bugün az kapsanan ilçeler (2026-12-01 ölçümü).
            ["ankara"] = Build("ankara", "izmir", "Gölbaşı", 0.25, "Pursaklar", 0.25, "Kahramankazan", 0.20, "Akyurt", 0.20,
                340_000, 435_000, 545_000, 2_150_000_000),
            ["izmir"] = Build("izmir", null, "Menemen", 0.35, "Buca", 0.35, "Güzelbahçe", 0.25, "Karabağlar", 0.40,
                180_000, 230_000, 285_000, 190_000_000),
        };

        public static CityCareer For(string cityId) =>
            cityId != null && Cities.TryGetValue(cityId, out var c) ? c : null;

        /// <summary>Türü açan bölüm: 0 = kariyer başında açık, -1 = bu şehirde hiç açılmaz.</summary>
        public static int ChapterUnlocking(string cityId, TransitMode m)
        {
            if (Unlocks.StartModes.Contains(m)) return 0;
            var c = For(cityId);
            return c?.Chapters.FirstOrDefault(ch => ch.UnlockModes.Contains(m))?.Number ?? -1;
        }

        public static int ChapterUnlocking(string cityId, VehicleTier t)
        {
            if (Unlocks.StartTiers.Contains(t)) return 0;
            var c = For(cityId);
            return c?.Chapters.FirstOrDefault(ch => ch.UnlockTiers.Contains(t))?.Number ?? -1;
        }
    }
}
