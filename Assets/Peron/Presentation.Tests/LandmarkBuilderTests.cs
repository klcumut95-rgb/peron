using NUnit.Framework;
using Peron.Game;
using UnityEngine;

namespace Peron.Presentation.Tests
{
    public class LandmarkBuilderTests
    {
        GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }

        [Test]
        public void Build_OneChildPerLandmark_WithMeshesAndNoColliders()
        {
            _root = LandmarkBuilder.Build("istanbul", null);
            Assert.AreEqual(LandmarkCatalog.For("istanbul").Count, _root.transform.childCount);
            foreach (Transform c in _root.transform)
                Assert.Greater(c.GetComponentsInChildren<MeshRenderer>().Length, 0, c.name);
            // Süs: haritaya tıklamayı (durak koyma) engellememeli
            Assert.IsEmpty(_root.GetComponentsInChildren<Collider>());
        }

        [Test]
        public void Bridge_SpansBetweenTowers()
        {
            _root = LandmarkBuilder.Build("istanbul", null);
            var bridge = _root.transform.Find("landmark_bogazici");
            Assert.IsNotNull(bridge);
            var l = LandmarkCatalog.For("istanbul")[3];
            var b = l.B.Value;
            float span = new Vector2((float)(b.X - l.A.X), (float)(b.Y - l.A.Y)).magnitude;
            Transform deck = null;
            foreach (Transform c in bridge) if (c.name == "deck") deck = c;
            Assert.IsNotNull(deck);
            Assert.Greater(deck.localScale.z, span, "tabliye kuleler arası açıklıktan uzun");
        }

        [Test]
        public void UnknownCity_BuildsEmptyRoot()
        {
            _root = LandmarkBuilder.Build("paris", null);
            Assert.AreEqual(0, _root.transform.childCount);
        }
    }
}
