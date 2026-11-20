using System;
using System.IO;
using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class StringCatalogTests
    {
        const string CsvPath = "Assets/Peron/Localization/strings.csv";
        static StringCatalog Real() => StringCatalog.Parse(File.ReadAllText(CsvPath));

        [Test]
        public void Parse_QuotedCommaQuoteNewline()
        {
            var c = StringCatalog.Parse("key,tr,en,note\na.b,\"x, \"\"y\"\"\nz\",q,\n");
            Assert.AreEqual("x, \"y\"\nz", c.Get("tr", "a.b"));
            Assert.AreEqual("q", c.Get("en", "a.b"));
        }

        [Test]
        public void Parse_CrLfAndBom()
        {
            var c = StringCatalog.Parse("﻿key,tr,en,note\r\na,bir,one,\r\n");
            Assert.AreEqual("bir", c.Get("tr", "a"));
            Assert.AreEqual(1, c.Keys.Count);
        }

        [Test]
        public void Parse_DuplicateKey_Throws() =>
            Assert.Throws<FormatException>(() => StringCatalog.Parse("key,tr,en,note\na,1,1,\na,2,2,\n"));

        [Test]
        public void Parse_EmptyKey_Throws() =>
            Assert.Throws<FormatException>(() => StringCatalog.Parse("key,tr,en,note\n,1,1,\n"));

        [Test]
        public void Get_UnknownKeyOrLanguage_ReturnsNull()
        {
            var c = StringCatalog.Parse("key,tr,en,note\na,1,1,\n");
            Assert.IsNull(c.Get("tr", "b"));
            Assert.IsNull(c.Get("de", "a"));
        }

        [Test]
        public void Placeholders_FindsIndices()
        {
            CollectionAssert.AreEqual(new[] { 0, 1 }, StringCatalog.Placeholders("{1} ve {0} ve {0}"));
            CollectionAssert.IsEmpty(StringCatalog.Placeholders("%{x} yok"));
        }

        [Test]
        public void Catalog_EveryKeyHasBothLanguages()
        {
            var c = Real();
            Assert.Greater(c.Keys.Count, 60);
            foreach (var k in c.Keys)
                foreach (var l in StringCatalog.Languages)
                    Assert.IsFalse(string.IsNullOrWhiteSpace(c.Get(l, k)), $"{k}/{l} boş");
        }

        [Test]
        public void Catalog_PlaceholdersMatchAcrossLanguages()
        {
            var c = Real();
            foreach (var k in c.Keys)
                CollectionAssert.AreEqual(StringCatalog.Placeholders(c.Get("tr", k)),
                    StringCatalog.Placeholders(c.Get("en", k)), k);
        }

        [Test]
        public void Catalog_ContainsEveryKeyTheCodeUses()
        {
            var c = Real();
            void Has(string key) => Assert.IsNotNull(c.Get("tr", key), key);
            foreach (CommitResult r in Enum.GetValues(typeof(CommitResult))) Has(TextKeys.For(r));
            foreach (GeographyIssue g in Enum.GetValues(typeof(GeographyIssue))) Has(TextKeys.For(g));
            foreach (TransitMode m in Enum.GetValues(typeof(TransitMode))) Has(TextKeys.For(m));
            foreach (Elevation e in Enum.GetValues(typeof(Elevation))) Has(TextKeys.For(e));
            foreach (var k in TextKeys.Fixed) Has(k);
        }
    }
}
