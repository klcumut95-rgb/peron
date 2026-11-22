using System;
using System.Collections.Generic;
using System.IO;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Game
{
    /// <summary>network.json'daki bir istasyon (yerel metre).</summary>
    public sealed class NetworkStation
    {
        public int Id { get; }
        public string Name { get; }
        public Float2 Position { get; }

        public NetworkStation(int id, string name, Float2 position)
        {
            Id = id; Name = name; Position = position;
        }
    }

    /// <summary>network.json'daki bir hat; Stops istasyon kimlikleri.</summary>
    public sealed class NetworkLine
    {
        public string Name { get; }
        public TransitMode Mode { get; }
        public Elevation Elevation { get; }
        public string ColorHex { get; }
        public double HeadwayMinutes { get; }
        public IReadOnlyList<int> Stops { get; }

        public NetworkLine(string name, TransitMode mode, Elevation elevation, string colorHex, double headwayMinutes,
            IReadOnlyList<int> stops)
        {
            Name = name; Mode = mode; Elevation = elevation; ColorHex = colorHex;
            HeadwayMinutes = headwayMinutes; Stops = stops;
        }
    }

    /// <summary>Bir şehrin bugünkü ağı (network.json).</summary>
    public sealed class NetworkData
    {
        public IReadOnlyList<NetworkStation> Stations { get; }
        public IReadOnlyList<NetworkLine> Lines { get; }

        public NetworkData(IReadOnlyList<NetworkStation> stations, IReadOnlyList<NetworkLine> lines)
        {
            Stations = stations ?? throw new ArgumentNullException(nameof(stations));
            Lines = lines ?? throw new ArgumentNullException(nameof(lines));
        }
    }

    /// <summary>network.json okuyucu (sürüm 1). Üretici: tools/citybuilder (package.write_network).</summary>
    public static class NetworkFile
    {
        public const int Version = 1;

        /// <summary>Şema dışı içerikte (sürüm, bilinmeyen tür/kot, eksik alan) InvalidDataException atar.</summary>
        public static NetworkData Parse(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            Root root;
            try { root = JsonUtility.FromJson<Root>(json); }
            catch (ArgumentException e) { throw new InvalidDataException("network.json okunamadı: " + e.Message, e); }
            if (root == null) throw new InvalidDataException("network.json boş.");
            if (root.version != Version) throw new InvalidDataException($"Desteklenmeyen network.json sürümü {root.version}.");

            var stations = new List<NetworkStation>();
            foreach (var s in root.stations ?? new StationJson[0])
                stations.Add(new NetworkStation(s.id, s.name, new Float2(s.x, s.y)));

            var lines = new List<NetworkLine>();
            foreach (var l in root.lines ?? new LineJson[0])
            {
                if (!Enum.TryParse(l.mode, false, out TransitMode mode) || !Enum.IsDefined(typeof(TransitMode), mode))
                    throw new InvalidDataException($"'{l.name}': bilinmeyen tür '{l.mode}'.");
                if (!Enum.TryParse(l.elevation, false, out Elevation elev) || !Enum.IsDefined(typeof(Elevation), elev))
                    throw new InvalidDataException($"'{l.name}': bilinmeyen kot '{l.elevation}'.");
                lines.Add(new NetworkLine(l.name, mode, elev, l.colour, l.headway_min,
                    Array.AsReadOnly(l.stops ?? new int[0])));
            }
            return new NetworkData(stations.AsReadOnly(), lines.AsReadOnly());
        }

#pragma warning disable 0649   // JsonUtility doldurur
        [Serializable] class Root { public int version; public StationJson[] stations; public LineJson[] lines; }
        [Serializable] class StationJson { public int id; public string name; public double x; public double y; }

        [Serializable]
        class LineJson
        {
            public string name; public string mode; public string elevation; public string colour;
            public double headway_min; public int[] stops;
        }
#pragma warning restore 0649
    }
}
