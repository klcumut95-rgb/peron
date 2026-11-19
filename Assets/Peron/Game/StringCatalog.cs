using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Peron.Game
{
    /// <summary>
    /// strings.csv (key,tr,en,note) okuyucusu. RFC 4180: tırnaklı alanda virgül, "" ve satır sonu olabilir.
    /// Oyuncuya görünen metnin tek kaynağı; Unity Localization tabloları bundan üretilir.
    /// </summary>
    public sealed class StringCatalog
    {
        public const string TableName = "Peron";
        public static readonly string[] Languages = { "tr", "en" };

        readonly List<string> _keys = new List<string>();
        readonly Dictionary<string, Dictionary<string, string>> _byLang = new Dictionary<string, Dictionary<string, string>>();

        public IReadOnlyList<string> Keys => _keys;

        public string Get(string lang, string key) =>
            lang != null && key != null && _byLang.TryGetValue(lang, out var d) && d.TryGetValue(key, out var v) ? v : null;

        static readonly Regex PlaceholderRx = new Regex(@"\{(\d+)\}");

        public static SortedSet<int> Placeholders(string text)
        {
            var set = new SortedSet<int>();
            if (text == null) return set;
            foreach (Match m in PlaceholderRx.Matches(text)) set.Add(int.Parse(m.Groups[1].Value));
            return set;
        }

        public static StringCatalog Parse(string csvText)
        {
            if (csvText == null) throw new ArgumentNullException(nameof(csvText));
            var rows = ReadRows(csvText.TrimStart('﻿'));
            if (rows.Count == 0) throw new FormatException("strings.csv boş");
            var header = rows[0];
            var cat = new StringCatalog();
            var columns = new List<(int index, string lang)>();
            for (int i = 1; i < header.Count; i++)
                if (Array.IndexOf(Languages, header[i]) >= 0)
                {
                    columns.Add((i, header[i]));
                    cat._byLang[header[i]] = new Dictionary<string, string>();
                }
            if (header.Count == 0 || header[0] != "key") throw new FormatException("ilk sütun 'key' olmalı");

            for (int r = 1; r < rows.Count; r++)
            {
                var row = rows[r];
                if (row.Count == 1 && row[0].Length == 0) continue;          // boş satır
                string key = row[0].Trim();
                if (key.Length == 0) throw new FormatException($"satır {r + 1}: boş anahtar");
                if (cat._byLang[Languages[0]].ContainsKey(key)) throw new FormatException($"satır {r + 1}: '{key}' tekrar ediyor");
                cat._keys.Add(key);
                foreach (var (index, lang) in columns)
                    cat._byLang[lang][key] = index < row.Count ? row[index] : "";
            }
            return cat;
        }

        static List<List<string>> ReadRows(string s)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var field = new StringBuilder();
            bool quoted = false, any = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < s.Length && s[i + 1] == '"') { field.Append('"'); i++; }
                        else quoted = false;
                    }
                    else field.Append(c);
                    continue;
                }
                switch (c)
                {
                    case '"': quoted = true; any = true; break;
                    case ',': row.Add(field.ToString()); field.Clear(); any = true; break;
                    case '\r': break;
                    case '\n':
                        row.Add(field.ToString()); field.Clear();
                        rows.Add(row); row = new List<string>(); any = false;
                        break;
                    default: field.Append(c); any = true; break;
                }
            }
            if (quoted) throw new FormatException("kapanmamış tırnak");
            if (any || field.Length > 0) { row.Add(field.ToString()); rows.Add(row); }
            return rows;
        }
    }
}
