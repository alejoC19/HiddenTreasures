using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class SurfaceRulesTests
    {
        [Test]
        public void Shore_GivesGravel_ButNeverOverStone()
        {
            Assert.AreEqual(SurfaceKind.Gravel, SurfaceRules.Footstep(SurfaceKind.Grass, true, 0.05f, 0f));
            Assert.AreEqual(SurfaceKind.Gravel, SurfaceRules.Footstep(SurfaceKind.Dirt, true, -0.5f, 1f));
            Assert.AreEqual(SurfaceKind.Stone, SurfaceRules.Footstep(SurfaceKind.Stone, true, 0f, 1f));
            Assert.AreEqual(SurfaceKind.Grass, SurfaceRules.Footstep(SurfaceKind.Grass, true, -3f, 0f), "lejos de la orilla");
            Assert.AreEqual(SurfaceKind.Grass, SurfaceRules.Footstep(SurfaceKind.Grass, false, 0f, 0f), "sin agua");
        }

        [Test]
        public void Rain_TurnsDirtIntoMud_ButNotGrass()
        {
            Assert.AreEqual(SurfaceKind.Mud, SurfaceRules.Footstep(SurfaceKind.Dirt, false, 0f, 0.9f));
            Assert.AreEqual(SurfaceKind.Dirt, SurfaceRules.Footstep(SurfaceKind.Dirt, false, 0f, 0.2f));
            Assert.AreEqual(SurfaceKind.Grass, SurfaceRules.Footstep(SurfaceKind.Grass, false, 0f, 0.9f));
        }

        [Test]
        public void Mud_AppearsWithWetGround_AndGoesAwayWhenItDries()
        {
            Assert.AreEqual(SurfaceKind.Dirt, SurfaceRules.Footstep(SurfaceKind.Dirt, false, 0f, 0.49f));
            Assert.AreEqual(SurfaceKind.Mud, SurfaceRules.Footstep(SurfaceKind.Dirt, false, 0f, 0.5f));
            var w = new GroundWetness(); for (int i = 0; i < 100; i++) w.Tick(1f, WeatherKind.Rain);
            Assert.AreEqual(SurfaceKind.Mud, SurfaceRules.Footstep(SurfaceKind.Dirt, false, 0f, w.Value));
            for (int i = 0; i < 400; i++) w.Tick(1f, WeatherKind.Clear);
            Assert.AreEqual(SurfaceKind.Dirt, SurfaceRules.Footstep(SurfaceKind.Dirt, false, 0f, w.Value));
        }

        [Test]
        public void PlayerGrip_SlowsALittleOnMudAndWetStone_NeverBelowTwoThirds()
        {
            Assert.AreEqual(1f, PlayerGrip.Multiplier(SurfaceKind.Dirt, 0f), 1e-5f);
            Assert.Less(PlayerGrip.Multiplier(SurfaceKind.Mud, 1f), PlayerGrip.Multiplier(SurfaceKind.Mud, 0.5f));
            Assert.Less(PlayerGrip.Multiplier(SurfaceKind.Stone, 1f), PlayerGrip.Multiplier(SurfaceKind.Stone, 0f));
            foreach (SurfaceKind k in System.Enum.GetValues(typeof(SurfaceKind))) foreach (var w in new[] { -1f, 0f, 0.5f, 1f, 2f })
                Assert.That(PlayerGrip.Multiplier(k, w), Is.InRange(0.66f, 1f));
        }

        [Test]
        public void EverySurfaceHasAPlausibleProfile_AndBaseSurfacesAreUnchanged()
        {
            foreach (SurfaceKind k in System.Enum.GetValues(typeof(SurfaceKind)))
            { var p = SurfaceRules.ProfileOf(k); Assert.That(p.Volume, Is.InRange(0.5f, 1.5f)); Assert.That(p.Pitch, Is.InRange(0.7f, 1.3f)); }
            Assert.AreEqual(0, (int)SurfaceKind.Grass); Assert.AreEqual(1, (int)SurfaceKind.Dirt); Assert.AreEqual(2, (int)SurfaceKind.Stone);
            Assert.Less(SurfaceRules.ProfileOf(SurfaceKind.Mud).Pitch, 1f); Assert.Greater(SurfaceRules.ProfileOf(SurfaceKind.Gravel).Volume, SurfaceRules.ProfileOf(SurfaceKind.Grass).Volume);
        }
    }
}
