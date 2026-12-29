using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class HearingModelTests
    {
        static float D(NoiseContext c) => HearingModel.FleeDistance(HearingModel.Level(c));

        [Test]
        public void Crouching_AllowsGettingCloser_AndSprintingScaresFromFar()
        {
            var g = SurfaceKind.Grass;
            float crouch = D(new NoiseContext { Moving = true, Crouched = true, Surface = g }), walk = D(new NoiseContext { Moving = true, Surface = g }), run = D(new NoiseContext { Moving = true, Sprinting = true, Surface = g });
            Assert.Less(crouch, walk); Assert.Less(walk, run); Assert.GreaterOrEqual(crouch, HearingModel.MinDistance);
            Assert.AreEqual(HearingModel.MinDistance, D(new NoiseContext { Surface = g }), 6f, "quieto = casi silencio");
        }

        [Test]
        public void LoudSurfacesCarryFurther_AndMudAndRainMuffle()
        {
            float Walk(SurfaceKind k, bool rain = false) => D(new NoiseContext { Moving = true, Sprinting = true, Surface = k, Raining = rain });
            Assert.Greater(Walk(SurfaceKind.Gravel), Walk(SurfaceKind.Grass)); Assert.Greater(Walk(SurfaceKind.Leaves), Walk(SurfaceKind.Mud));
            Assert.Less(Walk(SurfaceKind.Grass, true), Walk(SurfaceKind.Grass));
        }

        [Test]
        public void VehicleAndDigging_AreAudible_AndDistanceIsClamped()
        {
            Assert.Greater(D(new NoiseContext { InVehicle = true }), D(new NoiseContext { Moving = true }));
            Assert.Greater(D(new NoiseContext { Digging = true }), D(new NoiseContext { Moving = true, Crouched = true }));
            Assert.LessOrEqual(D(new NoiseContext { InVehicle = true, Wading = true, Moving = true, Surface = SurfaceKind.Gravel }), HearingModel.MaxDistance);
            Assert.AreEqual(HearingModel.MinDistance, HearingModel.FleeDistance(0f));
        }
    }
}
