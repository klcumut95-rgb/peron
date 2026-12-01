using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Peron.Game;
using Peron.Simulation;
using Peron.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Peron.Presentation.Tests
{
    public class CareerLocksTests
    {
        GameSession _s;
        string _profileDir;

        [SetUp] public void SetUp()
        {
            Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");
            _profileDir = Path.Combine(Path.GetTempPath(), "peron-locks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_profileDir);
            GameSession.ProfilePath = Path.Combine(_profileDir, "career-profile.json");
        }

        [TearDown] public void TearDown()
        {
            if (_s != null) Object.DestroyImmediate(_s.gameObject);
            GameSession.ProfilePath = null;
            if (Directory.Exists(_profileDir)) Directory.Delete(_profileDir, true);
        }

        GameInput Input(StartMode mode)
        {
            _s = GameSession.Create("istanbul", mode);
            var input = _s.gameObject.AddComponent<GameInput>();
            input.Init(_s);
            return input;
        }

        string LastToast() => _s.Toasts.Visible(Time.unscaledTimeAsDouble).Last().Key;

        [Test]
        public void Locks_SelectLockedMode_RefusedWithToast()
        {
            var input = Input(StartMode.Career);
            input.SelectMode(TransitMode.Metro);
            input.SelectMode(TransitMode.Tram);
            Assert.AreEqual(TransitMode.Metro, _s.Editor.Mode);
            Assert.AreEqual("career.locked_mode", LastToast());
        }

        [Test]
        public void Locks_NextMode_SkipsLocked()
        {
            var input = Input(StartMode.Career);
            var seen = new HashSet<TransitMode>();
            for (int i = 0; i < 12; i++) { input.NextMode(); seen.Add(_s.Editor.Mode); }
            Assert.IsFalse(seen.Contains(TransitMode.Tram));
            Assert.IsFalse(seen.Contains(TransitMode.Funicular));
            Assert.AreEqual(4, seen.Count);
        }

        [Test]
        public void Locks_ProposeLockedMode_Locked()
        {
            Input(StartMode.Career);
            _s.Editor.Begin(TransitMode.Tram, Elevation.Surface);
            _s.Editor.Click(new Float2(10_000, 10_000), 50);
            _s.Editor.Click(new Float2(12_000, 10_000), 50);
            Assert.AreEqual(CommitResult.Locked, _s.Desk.Propose(out var p));
            Assert.IsNull(p);
            Assert.AreEqual("commit.locked", TextKeys.For(CommitResult.Locked));
        }

        [Test]
        public void Locks_InheritedTramLine_StillRuns()
        {
            _s = GameSession.Create("istanbul", StartMode.Career);
            var tram = _s.Network.OpenLines.First(l => l.Mode == TransitMode.Tram);
            for (int i = 0; i < 3; i++) _s.State.AdvanceDay();
            Assert.Greater(_s.State.LastRiders.RidersPerLine.TryGetValue(tram.Id, out var r) ? r : 0, 0);
        }

        [Test]
        public void Locks_BuyLockedModel_Refused_SellAllowed()
        {
            _s = GameSession.Create("istanbul", StartMode.Career);
            Assert.IsFalse(CareerRules.CanBuy(_s.State, "metro.karayel"));
            Assert.IsTrue(CareerRules.CanBuy(_s.State, "metro.poyraz"));
            Assert.IsFalse(CareerRules.CanDraw(_s.State, TransitMode.Tram));
            Assert.IsTrue(CareerRules.CanDraw(_s.State, TransitMode.Ferry));
            // Satış kilitten etkilenmez: Fleet.Sell kurala bakmaz (devralınan kilitli model satılabilir).
            var t = _s.Treasury;
            var net = _s.Network;
            var depot = net.Fleet.Depots.First(d => d.Mode == TransitMode.Metro);
            var model = VehicleCatalog.ForMode(TransitMode.Metro).First(m => !CareerRules.CanBuy(_s.State, m.Id)).Id;
            _s.State.Unlocks.Grant(null, new[] { VehicleCatalog.Get(model).Tier });
            Assert.AreEqual(FleetResult.Ok, net.Fleet.Buy(depot.Id, model, 1, t));
            _s.State.Unlocks = Unlocks.CareerStart();
            Assert.AreEqual(FleetResult.Ok, net.Fleet.Sell(depot.Id, model, 1, t));
        }

        [Test]
        public void Locks_FreePlay_NothingLocked()
        {
            var input = Input(StartMode.Today);
            input.SelectMode(TransitMode.Funicular);
            Assert.AreEqual(TransitMode.Funicular, _s.Editor.Mode);
            Assert.IsTrue(CareerRules.CanBuy(_s.State, "rail.dogan"));
        }

        [Test]
        public void DepotPanel_LockedModel_BuyDisabledWithReason()
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Peron/UI/DepotPanel.uxml");
            var root = tree.Instantiate();
            var view = new DepotPanelView(root);
            try
            {
                var net = new TransitNetwork();
                var t = new Treasury(100_000_000_000);
                var a = net.AddStation(new Float2(0, 0));
                net.Fleet.BuildDepot(a, TransitMode.Metro, t, out var depot);
                var state = new SimulationState(new CityGrid(2, 2, 250), net, t)
                {
                    Career = new CareerState(), Unlocks = Unlocks.CareerStart(),
                    Story = new StoryState(CareerCatalog.For("istanbul"), DistrictIndex.Empty, 0),
                };
                view.Show(DepotPanelModel.From(net.Fleet, net, depot, state));
                var locked = root.Q<Button>("depot-buy-metro.karayel");
                var open = root.Q<Button>("depot-buy-metro.poyraz");
                Assert.IsFalse(locked.enabledSelf);
                Assert.IsTrue(open.enabledSelf);
                Assert.AreEqual(Loc.Get("career.locked_model", Loc.Get(VehicleCatalog.Get("metro.karayel").NameKey), 2),
                    root.Q<Label>("depot-locked-metro.karayel").text);
                Assert.IsNull(root.Q<Label>("depot-locked-metro.poyraz"));
            }
            finally { view.Dispose(); }
        }

        [Test]
        public void Session_CityCompleted_WritesProfile()
        {
            _s = GameSession.Create("istanbul", StartMode.Career);
            var st = _s.State.Story;
            int today = CareerState.AbsoluteDay(_s.State.Year, _s.State.Day);
            st.Restore(4, Math.Max(0, today - CareerCatalog.ChapterDays + 1), new bool[3], 0, new TransitMode[0], null, false);
            for (int i = 0; i < CareerCatalog.ChapterDays && !st.Complete; i++) _s.State.AdvanceDay();
            Assert.IsTrue(st.Complete);
            Assert.IsTrue(CareerProfile.Load(GameSession.ProfilePath).IsCompleted("istanbul"));
        }
    }
}
