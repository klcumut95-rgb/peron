using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class ToastQueueTests
    {
        [Test]
        public void ToastQueue_MaxThree_OldestDropped()
        {
            var q = new ToastQueue();
            q.Push("a", null, 0);
            q.Push("b", null, 0.1);
            q.Push("c", null, 0.2);
            q.Push("d", null, 0.3);
            var v = q.Visible(0.5);
            Assert.AreEqual(3, v.Count);
            Assert.AreEqual("b", v[0].Key);
            Assert.AreEqual("d", v[2].Key);
        }

        [Test]
        public void ToastQueue_ExpireAfter3s()
        {
            var q = new ToastQueue();
            q.Push("a", null, 10);
            Assert.AreEqual(1, q.Visible(12.9).Count);
            Assert.AreEqual(0, q.Visible(13.01).Count);
        }

        [Test]
        public void ToastQueue_DedupConsecutive_RefreshesTime()
        {
            var q = new ToastQueue();
            q.Push("a", new object[] { 1 }, 0);
            q.Push("a", new object[] { 1 }, 2);
            var v = q.Visible(4);
            Assert.AreEqual(1, v.Count);
            Assert.AreEqual(2, v[0].ShownAt, 1e-9);
            q.Push("a", new object[] { 2 }, 4);           // farklı argüman → yeni bildirim
            Assert.AreEqual(2, q.Visible(4).Count);
        }

        [Test]
        public void ToastQueue_NullOrEmptyKey_Ignored()
        {
            var q = new ToastQueue();
            q.Push(null, null, 0);
            q.Push("", null, 0);
            Assert.AreEqual(0, q.Visible(0).Count);
        }
    }
}
