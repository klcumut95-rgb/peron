using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using Peron.UI;
using UnityEditor;
using UnityEngine.UIElements;

namespace Peron.Presentation.Tests
{
    public class ProjectCardViewTests
    {
        readonly List<System.IDisposable> _views = new List<System.IDisposable>();

        [SetUp] public void SetUp() => Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");

        [TearDown] public void TearDown()
        {
            foreach (var v in _views) v.Dispose();
            _views.Clear();
        }

        (ProjectCardView v, VisualElement root) View()
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Peron/UI/ProjectCard.uxml");
            Assert.IsNotNull(tree);
            var root = tree.Instantiate();
            var v = new ProjectCardView(root);
            _views.Add(v);
            return (v, root);
        }

        static ProjectProposal Proposal() => new ProjectProposal(TransitMode.Metro, Elevation.Underground,
            new DraftStop[16], 21_700, 38_400_000_000, 174, 410_000, new[] { "Kadıköy", "Maltepe", "Kartal" },
            "project.name_two", new object[] { "Kadıköy", "Kartal", TransitMode.Metro }, "k");

        static CouncilVerdict Verdict(int yes, bool strong = false, params CouncilFactor[] obj) =>
            new CouncilVerdict(yes, 31 - yes, yes >= 16, yes / 31.0, obj, strong);

        static string T(VisualElement r, string name) => r.Q<Label>(name).text;

        [Test]
        public void ProjectCard_Show_FillsFromProposal()
        {
            var (v, r) = View();
            v.Show(Proposal(), Verdict(19, false, CouncilFactor.Debt), 0);
            Assert.IsTrue(v.Visible);
            Assert.AreEqual("Proje: Kadıköy–Kartal Metro", T(r, "project-name"));
            StringAssert.Contains("16 durak", T(r, "project-stats"));
            StringAssert.Contains(Fmt.Money(38_400_000_000, "tr"), T(r, "project-cost"));
            StringAssert.Contains("inşaat 174 gün", T(r, "project-cost"));
            StringAssert.Contains("+" + Fmt.Count(410_000, "tr") + "/gün", T(r, "project-riders"));
            Assert.AreEqual("Hizmet: Kadıköy, Maltepe, Kartal", T(r, "project-districts"));
            StringAssert.Contains("19 – 12", T(r, "project-trend-votes"));
            Assert.AreEqual(Loc.Get("council.objection.debt"), T(r, "project-objection"));
            Assert.IsTrue(r.Q<Button>("project-submit").enabledSelf);
        }

        [Test]
        public void ProjectCard_StrongSupport_ShowsReason()
        {
            var (v, r) = View();
            v.Show(Proposal(), Verdict(25, true), 0);
            Assert.AreEqual(Loc.Get("council.strong"), T(r, "project-objection"));
        }

        [Test]
        public void ProjectCard_CoolingDown_DisablesSubmit()
        {
            var (v, r) = View();
            v.Show(Proposal(), Verdict(10, false, CouncilFactor.Value), 12);
            Assert.IsFalse(r.Q<Button>("project-submit").enabledSelf);
            StringAssert.Contains("12", T(r, "project-objection"));
            Assert.IsFalse(v.Press("project-submit"));
        }

        [Test]
        public void ProjectCard_Result_StampsApprovedOrRejected()
        {
            var (v, r) = View();
            v.Show(Proposal(), Verdict(19), 0);
            v.ShowResult(SubmitOutcome.Approved, Verdict(19));
            Assert.AreEqual("Kabul edildi · 19 – 12", T(r, "project-stamp"));
            Assert.AreEqual(DisplayStyle.None, r.Q<Button>("project-submit").style.display.value);
            v.Show(Proposal(), Verdict(12), 0);
            Assert.AreEqual("", T(r, "project-stamp"));
            v.ShowResult(SubmitOutcome.Rejected, Verdict(12));
            Assert.AreEqual("Reddedildi · 12 – 19", T(r, "project-stamp"));
        }

        [Test]
        public void ProjectCard_Buttons_RaiseEvents()
        {
            var (v, _) = View();
            int submit = 0, edit = 0, cancel = 0;
            v.SubmitRequested += () => submit++;
            v.EditRequested += () => edit++;
            v.CancelRequested += () => cancel++;
            v.Show(Proposal(), Verdict(19), 0);
            v.Press("project-submit");
            v.Press("project-edit");
            v.Show(Proposal(), Verdict(19), 0);
            v.Press("project-cancel");
            Assert.AreEqual((1, 1, 1), (submit, edit, cancel));
        }

        [Test]
        public void ProjectCard_NameOf_LocalisesMode()
        {
            Assert.AreEqual("Kadıköy–Kartal Metro", ProjectCardView.NameOf(Proposal()));
            var one = Proposal() with { NameKey = "project.name_one", NameArgs = new object[] { "Fatih", TransitMode.Tram } };
            Assert.AreEqual("Fatih Tramvay", ProjectCardView.NameOf(one));
            var none = Proposal() with { NameKey = "project.name_none", NameArgs = new object[] { TransitMode.Ferry, 3 } };
            Assert.AreEqual("Vapur 3", ProjectCardView.NameOf(none));
        }
    }
}
