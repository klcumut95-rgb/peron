using System.IO;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using Peron.UI;
using UnityEditor;
using UnityEngine.UIElements;

namespace Peron.Presentation.Tests
{
    public class YearReportCareerTests
    {
        YearReportView _view;
        VisualElement _root;

        [SetUp]
        public void SetUp()
        {
            Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");
            _root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Peron/UI/YearReport.uxml").Instantiate();
            _view = new YearReportView(_root);
        }

        [TearDown] public void TearDown() => _view.Dispose();

        string Text(string name) => _root.Q<TextElement>(name).text;
        bool Shown(string name) => _root.Q(name).style.display != DisplayStyle.None;

        [Test]
        public void Report_Investment_ShownAlways()
        {
            var r = new YearReport(2, 10, 5, 100, 1000, 7_500_000_000);
            _view.Show(r, new[] { r });
            _view.Tick(2f);
            Assert.AreEqual("Yatırım", Text("report-investment-label"));
            Assert.AreEqual(Fmt.Money(7_500_000_000, "tr"), Text("report-investment"));
        }

        [Test]
        public void Report_Career_ShowsSupportAndProjects()
        {
            var r = new YearReport(2, 10, 5, 100, 1000, 0, new CareerYear(55, 61.6, 1, 2, 3));
            _view.Show(r, new[] { r });
            _view.Tick(2f);
            Assert.IsTrue(Shown("report-career"));
            Assert.AreEqual("Halk desteği %55 → %62", Text("report-support"));
            Assert.AreEqual("1 açıldı · 2 kabul · 3 ret", Text("report-projects"));
            Loc.SetLanguage("en");
            Assert.AreEqual("1 opened · 2 approved · 3 rejected", Text("report-projects"));
        }

        [Test]
        public void Report_FreePlay_NoCareerBlock()
        {
            var r = new YearReport(2, 10, 5, 100, 1000);
            _view.Show(r, new[] { r });
            _view.Tick(2f);
            Assert.IsFalse(Shown("report-career"));
        }
    }
}
