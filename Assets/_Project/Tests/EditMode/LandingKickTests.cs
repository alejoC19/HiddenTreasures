using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class LandingKickTests
    {
        [Test]
        public void SmallImpact_NoEffect_BigImpact_IsCapped()
        {
            Assert.AreEqual(0f, LandingKick.DipFor(3f));
            Assert.Greater(LandingKick.DipFor(8f), 0f);
            Assert.AreEqual(LandingKick.MaxDip, LandingKick.DipFor(50f), 1e-6f);
            Assert.Greater(LandingKick.DipFor(12f), LandingKick.DipFor(8f));
        }

        [Test]
        public void Kick_DipsThenReturnsToZero_WithoutBigOvershoot()
        {
            var k = new LandingKick(); k.Hit(14f);
            Assert.Less(k.Offset, 0f);
            float min = 0f, max = 0f;
            for (int i = 0; i < 300; i++) { k.Tick(1f / 60f); if (k.Offset < min) min = k.Offset; if (k.Offset > max) max = k.Offset; }
            Assert.AreEqual(0f, k.Offset);
            Assert.GreaterOrEqual(min, -LandingKick.MaxDip - 1e-4f);
            Assert.Less(max, 0.02f, "casi sin rebote hacia arriba");
        }

        [Test]
        public void LongFrame_IsClamped_AndWeakHitKeepsStrongerDip()
        {
            var k = new LandingKick(); k.Hit(20f); float big = k.Offset; k.Hit(7f);
            Assert.AreEqual(big, k.Offset, 1e-6f);
            k.Tick(10f); Assert.That(k.Offset, Is.InRange(-LandingKick.MaxDip, 0.05f));
        }
    }
}
