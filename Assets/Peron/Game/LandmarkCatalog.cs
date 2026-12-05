using System;
using System.Collections.Generic;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>Simge yapının biçimi: LandmarkBuilder her biri için ilkel parçalardan low-poly maket kurar.</summary>
    public enum LandmarkKind { StoneTower, MaidenTower, DomedMonument, SuspensionBridge, Mausoleum, TvTower, ClockTower, Elevator }

    /// <summary>Simge yapı: konum yerel metre (citybuilder projeksiyonu, WGS84'ten hesaplandı); köprüde A ve B kule konumları.</summary>
    public sealed record Landmark(string Id, LandmarkKind Kind, Float2 A, Float2? B = null);

    /// <summary>
    /// Şehirlerin simge yapıları (süs: tıklanmaz, simülasyonu etkilemez). Koordinatlar city.json'daki bbox ile
    /// tools/citybuilder LocalProjection.to_local'dan alındı.
    /// </summary>
    public static class LandmarkCatalog
    {
        static readonly Dictionary<string, Landmark[]> Cities = new Dictionary<string, Landmark[]>
        {
            ["istanbul"] = new[]
            {
                new Landmark("galata", LandmarkKind.StoneTower, new Float2(39993, 21726)),
                new Landmark("kizkulesi", LandmarkKind.MaidenTower, new Float2(42516, 21224)),
                new Landmark("ayasofya", LandmarkKind.DomedMonument, new Float2(40504, 19834)),
                // Köprü kuleleri: geometry.json'daki otoyolun su üstündeki parçasının iki kıyı ucu (haritadaki yolla hizalı)
                new Landmark("bogazici", LandmarkKind.SuspensionBridge, new Float2(44735, 24344), new Float2(45368, 23542)),
                new Landmark("fsm", LandmarkKind.SuspensionBridge, new Float2(46940, 29000), new Float2(47735, 29048)),
            },
            ["ankara"] = new[]
            {
                new Landmark("anitkabir", LandmarkKind.Mausoleum, new Float2(24574, 16106)),
                new Landmark("atakule", LandmarkKind.TvTower, new Float2(26208, 11753)),
            },
            ["izmir"] = new[]
            {
                new Landmark("saatkulesi", LandmarkKind.ClockTower, new Float2(24350, 13200)),
                new Landmark("asansor", LandmarkKind.Elevator, new Float2(23935, 11590)),
            },
        };

        public static IReadOnlyList<Landmark> For(string cityId) =>
            cityId != null && Cities.TryGetValue(cityId, out var l) ? l : Array.Empty<Landmark>();

        public static IEnumerable<string> CityIds => Cities.Keys;
    }
}
