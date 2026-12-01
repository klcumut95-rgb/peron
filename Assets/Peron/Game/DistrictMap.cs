using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Peron.Simulation;

namespace Peron.Game
{
    /// <summary>
    /// İlçe sınırları (şehir paketindeki geometry.json "districts" dizisi): nokta → ilçe adı. Yalnız ad için
    /// kullanılır (proje kartı, otomatik proje adı). JsonUtility iç içe dizileri okuyamadığından küçük bir
    /// ayrıştırıcı kullanılır. Dosya yoksa ya da okunamazsa boş harita (her yer null).
    /// </summary>
    public sealed class DistrictMap
    {
        sealed class District
        {
            public string Name;
            public List<List<Float2[]>> Polygons;   // çokgen → halkalar (ilki dış, diğerleri delik)
            public double MinX, MinY, MaxX, MaxY;
        }

        readonly List<District> _districts;

        DistrictMap(List<District> districts) { _districts = districts; }

        public static readonly DistrictMap Empty = new DistrictMap(new List<District>());

        public static DistrictMap Load(string cityId)
        {
            try
            {
                string path = Path.Combine(CityPackage.Dir(cityId), "geometry.json");
                if (!File.Exists(path)) return Empty;
                return Parse(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException)
            {
                return Empty;
            }
        }

        public static DistrictMap Parse(string json)
        {
            var root = new MiniJson(json).Value() as Dictionary<string, object>
                       ?? throw new FormatException("geometry kökü nesne değil");
            var list = new List<District>();
            if (!root.TryGetValue("districts", out var ds) || !(ds is List<object> arr)) return new DistrictMap(list);
            foreach (var o in arr)
            {
                if (!(o is Dictionary<string, object> d) || !(d.TryGetValue("name", out var n) && n is string name)) continue;
                if (!(d.TryGetValue("polygons", out var ps) && ps is List<object> polys)) continue;
                var dist = new District { Name = name, Polygons = new List<List<Float2[]>>(),
                    MinX = double.MaxValue, MinY = double.MaxValue, MaxX = double.MinValue, MaxY = double.MinValue };
                foreach (var p in polys.OfType<List<object>>())
                {
                    var rings = new List<Float2[]>();
                    foreach (var r in p.OfType<List<object>>())
                    {
                        var pts = r.OfType<List<object>>().Where(xy => xy.Count >= 2)
                            .Select(xy => new Float2(Convert.ToDouble(xy[0], CultureInfo.InvariantCulture),
                                Convert.ToDouble(xy[1], CultureInfo.InvariantCulture))).ToArray();
                        if (pts.Length < 3) continue;
                        rings.Add(pts);
                        foreach (var q in pts)
                        {
                            dist.MinX = Math.Min(dist.MinX, q.X); dist.MaxX = Math.Max(dist.MaxX, q.X);
                            dist.MinY = Math.Min(dist.MinY, q.Y); dist.MaxY = Math.Max(dist.MaxY, q.Y);
                        }
                    }
                    if (rings.Count > 0) dist.Polygons.Add(rings);
                }
                if (dist.Polygons.Count > 0) list.Add(dist);
            }
            return new DistrictMap(list);
        }

        /// <summary>Hücre → ilçe tablosu (hücre merkezinin ilçesi); ilçe adları ilk görülme sırasıyla tekrarsız.</summary>
        public DistrictIndex BuildIndex(CityGrid g)
        {
            if (g == null) throw new ArgumentNullException(nameof(g));
            var names = new List<string>();
            foreach (var d in _districts) if (!names.Contains(d.Name)) names.Add(d.Name);
            var cells = new int[g.CellCount];
            for (int i = 0; i < cells.Length; i++)
            {
                var n = At(g.CellCenter(i));
                cells[i] = n == null ? -1 : names.IndexOf(n);
            }
            return new DistrictIndex(names, cells);
        }

        /// <summary>Noktanın ilçesi (dış halkanın içinde, deliklerin dışında); yoksa null.</summary>
        public string At(Float2 p)
        {
            foreach (var d in _districts)
            {
                if (p.X < d.MinX || p.X > d.MaxX || p.Y < d.MinY || p.Y > d.MaxY) continue;
                foreach (var poly in d.Polygons)
                    if (Inside(p, poly[0]) && !poly.Skip(1).Any(h => Inside(p, h))) return d.Name;
            }
            return null;
        }

        /// <summary>Durakların sırasıyla geçtiği ilçeler, tekrarsız (ilçesiz duraklar atlanır).</summary>
        public IReadOnlyList<string> Along(IEnumerable<Float2> stops)
        {
            var result = new List<string>();
            foreach (var s in stops)
            {
                var n = At(s);
                if (n != null && !result.Contains(n)) result.Add(n);
            }
            return result;
        }

        static bool Inside(Float2 p, Float2[] ring)
        {
            bool c = false;
            for (int i = 0, j = ring.Length - 1; i < ring.Length; j = i++)
            {
                var a = ring[i]; var b = ring[j];
                if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) c = !c;
            }
            return c;
        }

        /// <summary>Nesne → Dictionary, dizi → List, sayı → double, metin → string, true/false/null.</summary>
        sealed class MiniJson
        {
            readonly string _s;
            int _i;
            public MiniJson(string s) { _s = s ?? throw new FormatException("boş json"); }

            public object Value()
            {
                Ws();
                if (_i >= _s.Length) throw new FormatException("beklenmeyen son");
                char c = _s[_i];
                if (c == '{') return Obj();
                if (c == '[') return Arr();
                if (c == '"') return Str();
                if (c == 't') { Lit("true"); return true; }
                if (c == 'f') { Lit("false"); return false; }
                if (c == 'n') { Lit("null"); return null; }
                return Num();
            }

            Dictionary<string, object> Obj()
            {
                var d = new Dictionary<string, object>();
                _i++; Ws();
                if (Peek('}')) { _i++; return d; }
                while (true)
                {
                    Ws(); var k = Str(); Ws(); Expect(':');
                    d[k] = Value(); Ws();
                    if (Peek(',')) { _i++; continue; }
                    Expect('}'); return d;
                }
            }

            List<object> Arr()
            {
                var a = new List<object>();
                _i++; Ws();
                if (Peek(']')) { _i++; return a; }
                while (true)
                {
                    a.Add(Value()); Ws();
                    if (Peek(',')) { _i++; continue; }
                    Expect(']'); return a;
                }
            }

            string Str()
            {
                Expect('"');
                var sb = new StringBuilder();
                while (_i < _s.Length)
                {
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (_i >= _s.Length) break;
                    char e = _s[_i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (_i + 4 > _s.Length) throw new FormatException("\\u");
                            sb.Append((char)int.Parse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            _i += 4; break;
                        default: sb.Append(e); break;
                    }
                }
                throw new FormatException("bitmemiş metin");
            }

            double Num()
            {
                int start = _i;
                while (_i < _s.Length && "+-0123456789.eE".IndexOf(_s[_i]) >= 0) _i++;
                if (start == _i) throw new FormatException("beklenmeyen karakter " + _s[_i]);
                return double.Parse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            void Lit(string w)
            {
                if (string.CompareOrdinal(_s, _i, w, 0, w.Length) != 0) throw new FormatException("beklenen " + w);
                _i += w.Length;
            }

            void Ws() { while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++; }
            bool Peek(char c) => _i < _s.Length && _s[_i] == c;
            void Expect(char c)
            {
                if (!Peek(c)) throw new FormatException("beklenen '" + c + "'");
                _i++;
            }
        }
    }
}
