using System.IO;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using Peron.UI;
using UnityEditor;
using UnityEngine.UIElements;

namespace Peron.Presentation.Tests
{
    public class YearReportViewTests
    {
        YearReportView _view;
        VisualElement _root;

        [SetUp]
        public void SetUp()
        {
            Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Peron/UI/YearReport.uxml");
            Assert.IsNotNull(tree);
            _root = tree.Instantiate();
            _view = new YearReportView(_root);
        }

        [TearDown]
        public void TearDown() => _view.Dispose();

        string Text(string name) => _root.Q<TextElement>(name).text;

        static readonly YearReport Report = new YearReport(3, 1_500_000, 2_000_000, 45_000, 19_000_000_000);
        static readonly YearReport[] History =
        {
            new YearReport(1, 1, 1, 10_000, 1), new YearReport(2, 1, 1, 30_000, 1), Report,
        };

        [Test]
        public void YearReportView_CountsUpThenShowsExact_Tr()
        {
            _view.Show(Report, History);
            Assert.IsTrue(_view.IsOpen);
            Assert.AreEqual("0 ₺", Text("report-revenue"));
            Assert.AreEqual("3. yıl sonu raporu", Text("report-title"));
            _view.Tick(1.0f);
            Assert.AreEqual(Fmt.Money(Report.Revenue, "tr"), Text("report-revenue"));
            Assert.AreEqual(Fmt.Money(Report.Expenses, "tr"), Text("report-expenses"));
            Assert.AreEqual(Fmt.Count(Report.AverageDailyRiders, "tr"), Text("report-riders"));
            Assert.AreEqual(Fmt.Money(Report.EndBalance, "tr"), Text("report-balance"));
            Assert.AreEqual(History.Length, _root.Q("report-bars").childCount);
        }

        [Test]
        public void YearReportView_LossShownAsLoss()
        {
            _view.Show(Report, History);
            _view.Tick(2f);
            Assert.AreEqual(Loc.Get("report.loss"), Text("report-profit-label"));
            Assert.AreEqual(Fmt.Money(-500_000, "tr"), Text("report-profit"));
            Assert.IsTrue(_root.Q("report-profit").ClassListContains("error"));
        }

        [Test]
        public void YearReportView_ContinueClosesAndRaises()
        {
            _view.Show(Report, History);
            int closed = 0;
            _view.Closed += () => closed++;
            Assert.IsTrue(_view.Press("report-continue"));
            Assert.AreEqual(1, closed);
            Assert.IsFalse(_view.IsOpen);
        }

        [Test]
        public void YearReportView_LanguageChange_RewritesFinalValues()
        {
            _view.Show(Report, History);
            _view.Tick(2f);
            Loc.SetLanguage("en");
            Assert.AreEqual(Fmt.Money(Report.Revenue, "en"), Text("report-revenue"));
            Assert.AreEqual("Year 3 report", Text("report-title"));
        }

        [Test]
        public void YearReportView_BarsGrowOverTime()
        {
            _view.Show(Report, History);
            _view.Tick(0f);
            var last = _root.Q("report-bars")[History.Length - 1].Q("bar-fill");
            float h0 = last.style.height.value.value;
            _view.Tick(2f);
            float h1 = last.style.height.value.value;
            Assert.Less(h0, h1);
            Assert.AreEqual(100f, h1, 0.01f);                  // en yüksek yıl %100
        }
    }
}
