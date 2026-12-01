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
    public class GameInputCareerTests
    {
        GameSession _s;
        MainMenuView _menu;

        [SetUp] public void SetUp() => Loc.UseCatalog(StringCatalog.Parse(File.ReadAllText(Loc.CsvPath)), "tr");

        [TearDown] public void TearDown()
        {
            if (_s != null) Object.DestroyImmediate(_s.gameObject);
            _menu?.Dispose();
        }

        /// <summary>Var olan ilk hattın iki durağı arasında aynı tür ve kotta taslak (coğrafya sorunsuz).</summary>
        GameInput Drafted(StartMode mode)
        {
            _s = GameSession.Create("istanbul", mode);
            var input = _s.gameObject.AddComponent<GameInput>();
            input.Init(_s);
            var l = _s.Network.Lines.OrderBy(x => x.Id.Value).First();
            _s.Editor.Begin(l.Mode, l.Elevation);
            _s.Editor.Click(_s.Network.GetStation(l.Stops[0]).Position, 50);
            _s.Editor.Click(_s.Network.GetStation(l.Stops[1]).Position, 50);
            return input;
        }

        [Test]
        public void Input_Career_CommitOpensCard_NoBuild()
        {
            var input = Drafted(StartMode.Career);
            int before = _s.Network.Lines.Count;
            ProjectProposal proposed = null;
            input.ProjectProposed += p => proposed = p;
            input.Commit();
            Assert.AreEqual(before, _s.Network.Lines.Count);
            Assert.IsNotNull(proposed);
            Assert.AreEqual(2, proposed.Stops.Count);
            Assert.IsTrue(_s.Editor.IsDrawing);
        }

        [Test]
        public void Input_FreePlay_CommitBuildsInstantly()
        {
            var input = Drafted(StartMode.Today);
            int before = _s.Network.Lines.Count;
            bool proposed = false;
            input.ProjectProposed += p => proposed = true;
            input.Commit();
            Assert.AreEqual(before + 1, _s.Network.Lines.Count);
            Assert.IsFalse(proposed);
        }

        [Test]
        public void Input_Career_TooFewStops_NotifiesInsteadOfCard()
        {
            var input = Drafted(StartMode.Career);
            _s.Editor.UndoLast();
            bool proposed = false;
            input.ProjectProposed += p => proposed = true;
            input.Commit();
            Assert.IsFalse(proposed);
            Assert.AreEqual(TextKeys.For(CommitResult.TooFewStops), _s.Toasts.Visible(Time.unscaledTimeAsDouble).Last().Key);
        }

        [Test]
        public void Menu_CareerMode_Selectable()
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Peron/UI/MainMenu.uxml");
            var root = tree.Instantiate();
            _menu = new MainMenuView(root, CityPackage.ListCities());
            Assert.IsTrue(_menu.Press("menu-mode-career"));
            Assert.AreEqual(StartMode.Career, _menu.Mode);
            Assert.AreEqual("Kariyer", root.Q<Button>("menu-mode-career").text);
            Assert.IsTrue(root.Q<Button>("menu-mode-career").ClassListContains("btn--active"));
            Assert.IsFalse(root.Q<Button>("menu-mode-today").ClassListContains("btn--active"));
        }
    }
}
