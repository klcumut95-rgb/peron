using System.IO;
using Peron.Simulation;
using UnityEngine;

namespace Peron.Game
{
    /// <summary>StreamingAssets/Cities/&lt;id&gt;/ altındaki şehir paketine erişim.</summary>
    public static class CityPackage
    {
        public static string Dir(string cityId) =>
            Path.Combine(Application.streamingAssetsPath, "Cities", cityId);

        public static CityGrid LoadGrid(string cityId)
        {
            using (var f = File.OpenRead(Path.Combine(Dir(cityId), "grid.bin"))) return GridFile.Read(f);
        }

        public static WorldData LoadWorld(string cityId)
        {
            using (var f = File.OpenRead(Path.Combine(Dir(cityId), "world.bin"))) return WorldFile.Read(f);
        }
    }
}
