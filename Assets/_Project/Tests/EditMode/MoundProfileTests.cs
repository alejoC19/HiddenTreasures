using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class MoundProfileTests
    {
        [Test]
        public void Heap_IsHighestAtCenter_FallsToZeroAtTheEdge_AndNeverNegative()
        {
            float prev = MoundProfile.Heap(0f, 0.5f, 0.3f);
            Assert.AreEqual(0.3f, prev, 1e-4f);
            for (int i = 1; i <= 20; i++)
            {
                float h = MoundProfile.Heap(i * 0.025f, 0.5f, 0.3f);
                Assert.LessOrEqual(h, prev + 1e-5f); Assert.GreaterOrEqual(h, 0f); prev = h;
            }
            Assert.AreEqual(0f, MoundProfile.Heap(0.5f, 0.5f, 0.3f), 1e-6f);
            Assert.AreEqual(0f, MoundProfile.Heap(2f, 0.5f, 0.3f));
            Assert.AreEqual(0f, MoundProfile.Heap(0.1f, 0f, 0.3f));
        }

        [Test]
        public void Rim_IsZeroOutsideTheRing_AndPeaksInTheMiddle()
        {
            Assert.AreEqual(0f, MoundProfile.Rim(0.2f, 0.4f, 0.7f, 0.06f));
            Assert.AreEqual(0f, MoundProfile.Rim(0.9f, 0.4f, 0.7f, 0.06f));
            Assert.AreEqual(0.06f, MoundProfile.Rim(0.55f, 0.4f, 0.7f, 0.06f), 1e-4f);
            Assert.Greater(MoundProfile.Rim(0.5f, 0.4f, 0.7f, 0.06f), 0f);
        }

        [Test]
        public void Growth_StartsSmall_EndsAtOne_AndIsMonotonic()
        {
            Assert.AreEqual(0.12f, MoundProfile.Growth(0f), 1e-4f);
            Assert.AreEqual(1f, MoundProfile.Growth(1f), 1e-4f);
            Assert.AreEqual(1f, MoundProfile.Growth(3f), 1e-4f);
            float prev = 0f;
            for (int i = 0; i <= 10; i++) { float g = MoundProfile.Growth(i / 10f); Assert.GreaterOrEqual(g, prev); prev = g; }
        }
    }
}
