using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using Peron.UI;
using UnityEditor;
using UnityEngine.UIElements;

namespace Peron.Presentation.Tests
{
    /// <summary>Kart + proje masası + saat: kariyerde taslaktan meclis sonucuna kadar akış (GameUi bunu bağlar).</summary>
    public class ProjectFlowTests
    {
        ProjectCardView _card;
        SimulationClock _clock;
        TransitNetwork _net;
        LineEditor _e;
        ProjectDesk _desk;
        ProjectFlow _flow;
        readonly List<string> _toasts = new List<string>();

        [SetUp] public void SetUp()
        {
            Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");
            _toasts.Clear();
        }

        [TearDown] public void TearDown() => _card?.Dispose();

        void Build(double support, double population)
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Peron/UI/ProjectCard.uxml");
            _card = new ProjectCardView(tree.Instantiate());
            var grid = new CityGrid(10, 10, 250);
            for (int i = 0; i < grid.CellCount; i++) { grid.Population[i] = population; grid.Attraction[i] = 1; }
            _net = new TransitNetwork();
            var t = new Treasury(100_000_000_000);
            var s = new SimulationState(grid, _net, t) { Career = new CareerState() };
            s.Career.Restore(support, support, 0, 0, 0, new double[0], new KeyValuePair<string, int>[0]);
            _e = new LineEditor(_net, t, TerrainMask.AllLand(10_000, 10_000));
            _desk = new ProjectDesk(s, _net, t, _e, grid, null);
            _clock = new SimulationClock { Speed = 2 };
            _flow = new ProjectFlow(_card, _desk, _clock, (k, a) => _toasts.Add(k));
            _e.Begin(TransitMode.Tram, Elevation.Surface);
            _e.Click(new Float2(250, 1250), 200);
            _e.Click(new Float2(2250, 1250), 200);
        }

        void Open()
        {
            Assert.AreEqual(CommitResult.Built, _desk.Propose(out var p));
            _flow.Open(p);
        }

        [Test]
        public void Flow_Open_PausesAndShowsCard()
        {
            Build(100, 2000);
            Open();
            Assert.IsTrue(_card.Visible);
            Assert.AreEqual(0, _clock.Speed);
            _card.Press("project-edit");
            Assert.IsFalse(_card.Visible);
            Assert.AreEqual(2, _clock.Speed);
            Assert.AreEqual(2, _e.Draft.Count);
        }

        [Test]
        public void Ui_Career_SubmitApproved_LineUnderConstruction()
        {
            Build(100, 2000);
            Open();
            _card.Press("project-submit");
            var l = _net.Lines.Single();
            Assert.AreEqual(LineStatus.Construction, l.Status);
            Assert.AreEqual(ProjectCardView.NameOf(_flow.Last), l.ProjectName);
            StringAssert.StartsWith("Kabul", _card.Root.Q<Label>("project-stamp").text);
            Assert.Contains("project.approved_toast", _toasts);
            Assert.AreEqual("Kapat", _card.Root.Q<Button>("project-edit").text);
            _card.Press("project-edit");
            Assert.IsFalse(_card.Visible);
            Assert.AreEqual(2, _clock.Speed);
        }

        [Test]
        public void Ui_Career_SubmitRejected_DraftKeptForEditing()
        {
            Build(0, 0);
            Open();
            _card.Press("project-submit");
            Assert.AreEqual(0, _net.Lines.Count);
            StringAssert.StartsWith("Reddedildi", _card.Root.Q<Label>("project-stamp").text);
            Assert.Contains("project.rejected_toast", _toasts);
            _card.Press("project-edit");
            Assert.IsTrue(_e.IsDrawing);
            Assert.AreEqual(2, _e.Draft.Count);
        }

        [Test]
        public void Flow_RejectedSameDrawing_ReopensCoolingDown()
        {
            Build(0, 0);
            Open();
            _card.Press("project-submit");
            _card.Press("project-edit");
            Open();
            Assert.IsFalse(_card.Root.Q<Button>("project-submit").enabledSelf);
            StringAssert.Contains("30", _card.Root.Q<Label>("project-objection").text);
        }

        [Test]
        public void Flow_Cancel_DiscardsDraft()
        {
            Build(100, 2000);
            Open();
            _card.Press("project-cancel");
            Assert.IsFalse(_e.IsDrawing);
            Assert.AreEqual(0, _e.Draft.Count);
            Assert.AreEqual(2, _clock.Speed);
        }
    }
}
