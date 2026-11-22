using System.IO;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;

namespace Peron.Presentation.Tests
{
    public class LineLabelTests
    {
        TransitNetwork _n;
        StationId _a, _b;

        [SetUp]
        public void SetUp()
        {
            Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");
            _n = new TransitNetwork();
            _a = _n.AddStation(new Float2(0, 0));
            _b = _n.AddStation(new Float2(2500, 0));
        }

        LineId Add(TransitMode m) => _n.AddLine(m, m == TransitMode.Metro ? Elevation.Underground : Elevation.Surface, new[] { _a, _b }, 5);

        [Test]
        public void LineLabel_PlayerNumbering_SkipsInherited()
        {
            for (int i = 0; i < 3; i++) _n.SetLineIdentity(Add(TransitMode.Metro), "M" + (i + 1), "#00A650");
            var metro = Add(TransitMode.Metro);
            var tram = Add(TransitMode.Tram);
            Assert.AreEqual(1, LineLabel.PlayerNumber(_n.GetLine(metro), _n));
            Assert.AreEqual(1, LineLabel.PlayerNumber(_n.GetLine(tram), _n));
            Assert.AreEqual("M1", LineLabel.For(_n.GetLine(new LineId(0)), _n));
            Assert.AreEqual(Loc.Get(TextKeys.For(TransitMode.Metro)) + " 1", LineLabel.For(_n.GetLine(metro), _n));
        }

        [Test]
        public void LineLabel_EmptyCity_MatchesOldNumbering()
        {
            for (int i = 0; i < 3; i++)
            {
                var id = Add(TransitMode.Metro);
                Assert.AreEqual(id.Value + 1, LineLabel.PlayerNumber(_n.GetLine(id), _n));
                Assert.AreEqual(Loc.Get(TextKeys.For(TransitMode.Metro)) + " " + (id.Value + 1), LineLabel.For(_n.GetLine(id), _n));
            }
        }

        [Test]
        public void LineLabel_RemovedPlayerLine_Renumbers()
        {
            var first = Add(TransitMode.Metro);
            var second = Add(TransitMode.Metro);
            Assert.AreEqual(2, LineLabel.PlayerNumber(_n.GetLine(second), _n));
            _n.RemoveLine(first);
            Assert.AreEqual(1, LineLabel.PlayerNumber(_n.GetLine(second), _n));
        }
    }
}
