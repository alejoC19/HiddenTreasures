using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class WaterPhysicsTests
    {
        [Test]
        public void WadeFactor_IsOneOnDryLand_AndDropsMonotonicallyWithDepth()
        {
            Assert.AreEqual(1f, WaterPhysics.WadeFactor(0f));
            Assert.AreEqual(1f, WaterPhysics.WadeFactor(0.05f));
            float prev = 1f;
            for (int i = 1; i <= 20; i++) { float f = WaterPhysics.WadeFactor(i * 0.1f); Assert.LessOrEqual(f, prev + 1e-6f); Assert.GreaterOrEqual(f, 0.3f); prev = f; }
            Assert.AreEqual(0.38f, WaterPhysics.WadeFactor(2f), 0.01f);
        }

        [Test]
        public void Submerged_GoesFromZeroToOne()
        {
            Assert.AreEqual(0f, WaterPhysics.Submerged(1f, 0.5f));
            Assert.AreEqual(1f, WaterPhysics.Submerged(-1f, 0.5f));
            Assert.AreEqual(0.5f, WaterPhysics.Submerged(0f, 0.5f), 1e-4f);
            Assert.AreEqual(0f, WaterPhysics.Submerged(0f, 0f));
        }

        [Test]
        public void Buoyancy_FloatsLightBodies_AndNotInAir()
        {
            Assert.AreEqual(0f, WaterPhysics.BuoyantAcceleration(0f, 0.6f));
            Assert.Greater(WaterPhysics.BuoyantAcceleration(1f, 0.6f), 9.81f);      // madera liviana: empuja mas que su peso
            Assert.Less(WaterPhysics.BuoyantAcceleration(1f, 2f), 9.81f);           // mas densa que el agua: se hunde
        }

        [Test]
        public void VehicleDrag_AndSplash_GrowWithDepthAndSpeed()
        {
            Assert.AreEqual(0f, WaterPhysics.VehicleDrag(0.1f));
            Assert.Greater(WaterPhysics.VehicleDrag(0.5f), 0f);
            Assert.LessOrEqual(WaterPhysics.VehicleDrag(10f), 3.2f);
            Assert.Greater(WaterPhysics.SplashDroplets(8f), WaterPhysics.SplashDroplets(2f));
            Assert.LessOrEqual(WaterPhysics.SplashDroplets(100f), 60);
        }
    }
}
