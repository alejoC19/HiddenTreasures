using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class WaterCurrentTests
    {
        [Test]
        public void Exposure_NoneInPuddles_FullAtKneeDepth()
        {
            Assert.AreEqual(0f, WaterPhysics.CurrentExposure(0.1f)); Assert.AreEqual(0f, WaterPhysics.CurrentExposure(0.2f));
            Assert.AreEqual(1f, WaterPhysics.CurrentExposure(0.7f)); Assert.AreEqual(1f, WaterPhysics.CurrentExposure(3f));
            Assert.Greater(WaterPhysics.CurrentExposure(0.45f), 0f); Assert.Less(WaterPhysics.CurrentExposure(0.45f), 1f);
        }

        [Test]
        public void FlowSpeed_GrowsWithSlope_WithinLimits()
        {
            Assert.AreEqual(0.5f, WaterPhysics.FlowSpeed(0f)); Assert.AreEqual(1.8f, WaterPhysics.FlowSpeed(1f));
            Assert.Greater(WaterPhysics.FlowSpeed(0.03f), WaterPhysics.FlowSpeed(0.01f));
            Assert.Less(WaterPhysics.FlowSpeed(0.05f), 1.8f + 1e-4f);
        }

        static RiverPath Straight(float dropPerSegment)
        {
            var r = new RiverPath { X = new[] { 0f, 4f, 8f }, Z = new[] { 0f, 0f, 0f }, WaterY = new[] { 2f, 2f - dropPerSegment, 2f - 2f * dropPerSegment } };
            return r;
        }

        [Test]
        public void Flow_PointsDownhill_EvenIfThePathIsDrawnUphill()
        {
            var down = Straight(0.2f); var f = down.FlowAt(0); Assert.AreEqual(1f, f.dirX, 1e-5f); Assert.AreEqual(0.05f, f.slope, 1e-5f);
            var up = new RiverPath { X = new[] { 0f, 4f }, Z = new[] { 0f, 0f }, WaterY = new[] { 1f, 2f } };
            Assert.AreEqual(-1f, up.FlowAt(0).dirX, 1e-5f);
        }

        [Test]
        public void FlatOrDegeneratePaths_GiveNoDirection()
        {
            var one = new RiverPath { X = new[] { 0f }, Z = new[] { 0f }, WaterY = new[] { 1f } }; Assert.AreEqual(0f, one.FlowAt(0).dirX);
            var same = new RiverPath { X = new[] { 3f, 3f }, Z = new[] { 3f, 3f }, WaterY = new[] { 1f, 1f } }; Assert.AreEqual(0f, same.FlowAt(5).dirZ);
            var flat = Straight(0f); Assert.AreEqual(0f, flat.FlowAt(1).slope);
        }
    }
}
