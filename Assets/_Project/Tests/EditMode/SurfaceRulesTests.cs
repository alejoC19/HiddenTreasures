using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class SurfaceRulesTests
    {
        [Test]
        public void Shore_GivesGravel_ButNeverOverStone()
        {
            Assert.AreEqual(SurfaceKind.Gravel, SurfaceRules.Footstep(SurfaceKind.Grass, true, 0.05f, false));
            Assert.AreEqual(SurfaceKind.Gravel, SurfaceRules.Footstep(SurfaceKind.Dirt, true, -0.5f, true));
            Assert.AreEqual(SurfaceKind.Stone, SurfaceRules.Footstep(SurfaceKind.Stone, true, 0f, true));
            Assert.AreEqual(SurfaceKind.Grass, SurfaceRules.Footstep(SurfaceKind.Grass, true, -3f, false), "lejos de la orilla");
            Assert.AreEqual(SurfaceKind.Grass, SurfaceRules.Footstep(SurfaceKind.Grass, false, 0f, false), "sin agua");
        }

        [Test]
        public void Rain_TurnsDirtIntoMud_ButNotGrass()
        {
            Assert.AreEqual(SurfaceKind.Mud, SurfaceRules.Footstep(SurfaceKind.Dirt, false, 0f, true));
            Assert.AreEqual(SurfaceKind.Dirt, SurfaceRules.Footstep(SurfaceKind.Dirt, false, 0f, false));
            Assert.AreEqual(SurfaceKind.Grass, SurfaceRules.Footstep(SurfaceKind.Grass, false, 0f, true));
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
