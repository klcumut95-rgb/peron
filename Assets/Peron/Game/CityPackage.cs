using System;
using System.Collections.Generic;
using System.IO;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Game
{
    /// <summary>StreamingAssets/Cities/&lt;id&gt;/ altındaki şehir paketine erişim.</summary>
    public static class CityPackage
    {
        /// <summary>Şehir paketlerinin kökü. Web sürümünde StreamingAssets bir URL olduğu için paketler önce
        /// <see cref="WebCityPreload"/> ile tarayıcının bellek dosya sistemine indirilir ve kök oraya çevrilir.</summary>
        public static string RootOverride;

        public static string Root => RootOverride ?? Path.Combine(Application.streamingAssetsPath, "Cities");

        public static string Dir(string cityId) => Path.Combine(Root, cityId);

        public static CityGrid LoadGrid(string cityId)
        {
            using (var f = File.OpenRead(Path.Combine(Dir(cityId), "grid.bin"))) return GridFile.Read(f);
        }

        /// <summary>Paketlerdeki şehirler (city.json'u okunabilenler), kimliğe göre sıralı. Bozuk paket atlanır.</summary>
        public static IReadOnlyList<CityInfo> ListCities()
        {
            var list = new List<CityInfo>();
            string root = Root;
            if (!Directory.Exists(root)) return list;
            foreach (var dir in Directory.GetDirectories(root))
            {
                string json = Path.Combine(dir, "city.json");
                if (!File.Exists(json)) continue;
                try
                {
                    var dto = JsonUtility.FromJson<CityJson>(File.ReadAllText(json));
                    string id = string.IsNullOrEmpty(dto.id) ? Path.GetFileName(dir) : dto.id;
                    list.Add(new CityInfo(id, dto.name?.tr, dto.name?.en, dto.attribution ?? new string[0]));
                }
                catch (Exception e)
                {
                    Debug.LogWarning("city.json okunamadı: " + json + " " + e.Message);
                }
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return list;
        }

        [Serializable] class CityJson { public string id; public NameJson name; public string[] attribution; }
        [Serializable] class NameJson { public string tr; public string en; }

        /// <summary>Bugünkü ağ (network.json). Dosya yoksa FileNotFoundException.</summary>
        public static NetworkData LoadNetwork(string cityId)
        {
            string path = Path.Combine(Dir(cityId), "network.json");
            if (!File.Exists(path)) throw new FileNotFoundException("network.json yok: " + path, path);
            return NetworkFile.Parse(File.ReadAllText(path));
        }

        public static WorldData LoadWorld(string cityId)
        {
            using (var f = File.OpenRead(Path.Combine(Dir(cityId), "world.bin"))) return WorldFile.Read(f);
        }
    }

    public sealed class CityInfo
    {
        public string Id { get; }
        public IReadOnlyList<string> Attribution { get; }
        readonly string _tr, _en;

        public CityInfo(string id, string nameTr, string nameEn, IReadOnlyList<string> attribution)
        {
            Id = id;
            _tr = nameTr;
            _en = nameEn;
            Attribution = attribution;
        }

        /// <summary>Dildeki ad; yoksa diğer dil, o da yoksa kimlik.</summary>
        public string Name(string lang)
        {
            string a = lang == "en" ? _en : _tr, b = lang == "en" ? _tr : _en;
            return !string.IsNullOrEmpty(a) ? a : !string.IsNullOrEmpty(b) ? b : Id;
        }
    }
}
