using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Peron.Game
{
    /// <summary>
    /// Web (WebGL) sürümü: StreamingAssets tarayıcıda bir URL'dir ve File API'leriyle okunamaz. Açılışta
    /// Cities/cities.txt'deki şehirlerin paket dosyaları indirilir, bellek dosya sistemine yazılır ve
    /// <see cref="CityPackage.RootOverride"/> oraya çevrilir. Masaüstü sürümünde hiç çalışmaz.
    /// </summary>
    public static class WebCityPreload
    {
        public static readonly string[] Files = { "city.json", "geometry.json", "grid.bin", "network.json", "world.bin" };

        public static IEnumerator Run()
        {
            string src = Application.streamingAssetsPath.TrimEnd('/') + "/Cities/";
            string dst = Path.Combine(Application.temporaryCachePath, "Cities");
            string[] cities;
            using (var r = UnityWebRequest.Get(src + "cities.txt"))
            {
                yield return r.SendWebRequest();
                if (r.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError("PERON_WEB cities.txt alınamadı: " + r.error);
                    yield break;
                }
                cities = r.downloadHandler.text.Split(new[] { '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries);
            }
            foreach (var city in cities)
            {
                string dir = Path.Combine(dst, city.Trim());
                Directory.CreateDirectory(dir);
                foreach (var f in Files)
                {
                    using (var r = UnityWebRequest.Get(src + city.Trim() + "/" + f))
                    {
                        yield return r.SendWebRequest();
                        if (r.result == UnityWebRequest.Result.Success)
                            File.WriteAllBytes(Path.Combine(dir, f), r.downloadHandler.data);
                        else
                            Debug.LogWarning("PERON_WEB " + city + "/" + f + " alınamadı: " + r.error);
                    }
                }
            }
            CityPackage.RootOverride = dst;
        }
    }
}
