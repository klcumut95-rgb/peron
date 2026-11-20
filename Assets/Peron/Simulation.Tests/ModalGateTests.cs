using NUnit.Framework;
using Peron.Game;

namespace Peron.Simulation.Tests
{
    public class ModalGateTests
    {
        [Test]
        public void ModalGate_BlocksWhileOpen()
        {
            var g = new ModalGate();
            Assert.IsTrue(g.Blocks(5, anyOpen: true));
            Assert.IsFalse(g.Blocks(5, anyOpen: false));
        }

        [Test]
        public void ModalGate_KeyThatClosesWindow_DoesNotReachMapSameFrame()
        {
            // Enter/Esc raporu 10. karede kapatır; GameInput aynı karede taslağı açmamalı/silmemeli.
            var g = new ModalGate();
            g.MarkClosed(10);
            Assert.IsTrue(g.Blocks(10, anyOpen: false));
            Assert.IsFalse(g.Blocks(11, anyOpen: false));
        }
    }
}
