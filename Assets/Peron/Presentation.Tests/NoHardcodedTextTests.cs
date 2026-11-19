using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Peron.Presentation.Tests
{
    /// <summary>
    /// Oyuncuya görünen metin strings.csv'den gelmeli: oyun kodunda Türkçe karakterli string literal olmamalı.
    /// İstisna: geliştiriciye yönelik metinler (istisna mesajları, log, duman testi hataları) ve Fmt.cs'teki ₺.
    /// </summary>
    public class NoHardcodedTextTests
    {
        static readonly Regex Literal = new Regex(@"\$?@?""(?:[^""\\]|\\.)*""");
        static readonly Regex Turkish = new Regex("[çğıöşüÇĞİÖŞÜ₺]");
        static readonly Regex DeveloperFacing = new Regex(@"Exception\(|Debug\.Log|\bFail\(|\bLogFail\(");

        [Test]
        public void Code_HasNoTurkishLiterals()
        {
            var found = new List<string>();
            foreach (var dir in new[] { "Assets/Peron/Game", "Assets/Peron/Presentation", "Assets/Peron/UI" })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
                {
                    var text = StripComments(File.ReadAllText(file));
                    var lines = text.Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        if (DeveloperFacing.IsMatch(lines[i])) continue;
                        foreach (Match m in Literal.Matches(lines[i]))
                        {
                            if (!Turkish.IsMatch(m.Value)) continue;
                            if (file.Replace(System.IO.Path.DirectorySeparatorChar, '/').EndsWith("/Fmt.cs") && m.Value == "\"₺\"") continue;
                            found.Add($"{file}:{i + 1}: {m.Value}");
                        }
                    }
                }
            }
            Assert.IsEmpty(found, string.Join("\n", found));
        }

        /// <summary>Yorumları siler, satır sayısını korur (string içindeki // dokunulmaz).</summary>
        static string StripComments(string s)
        {
            var sb = new System.Text.StringBuilder(s.Length);
            bool inStr = false, inChar = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (!inStr && !inChar && c == '/' && i + 1 < s.Length && s[i + 1] == '/')
                {
                    while (i < s.Length && s[i] != '\n') i++;
                    if (i < s.Length) sb.Append('\n');
                    continue;
                }
                if (!inStr && !inChar && c == '/' && i + 1 < s.Length && s[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < s.Length && !(s[i] == '*' && s[i + 1] == '/')) { if (s[i] == '\n') sb.Append('\n'); i++; }
                    i++;
                    continue;
                }
                const char Bs = (char)92;
                if (c == '"' && !inChar && (i == 0 || s[i - 1] != Bs || (i > 1 && s[i - 2] == Bs))) inStr = !inStr;
                else if (c == '\'' && !inStr && (i == 0 || s[i - 1] != Bs)) inChar = !inChar;
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
