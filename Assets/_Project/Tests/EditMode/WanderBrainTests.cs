using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class WanderBrainTests
    {
        static bool Anywhere(float x, float z) => true;

        [Test]
        public void StartsIdle_ThenEventuallyWalksToAPointInsideItsZone()
        {
            var b = new WanderBrain(5, 0f, 0f); float x = 0f, z = 0f; bool walked = false;
            for (int i = 0; i < 4000 && !walked; i++)
            {
                b.Update(0.1f, x, z, 500f, 500f, Anywhere);
                if (b.Mode == WanderMode.Walk)
                {
                    walked = true;
                    Assert.LessOrEqual(b.TargetX * b.TargetX + b.TargetZ * b.TargetZ, b.Roam * b.Roam + 1f);
                    Assert.Greater(b.Speed, 0f);
                }
            }
            Assert.IsTrue(walked);
        }

        [Test]
        public void FleesAwayFromAPlayerWhoGetsClose_AndCalmsDownWhenFarAway()
        {
            var b = new WanderBrain(1, 0f, 0f);
            b.Update(0.1f, 0f, 0f, 5f, 0f, Anywhere);                       // jugador a 5 m, al este
            Assert.AreEqual(WanderMode.Flee, b.Mode);
            Assert.Less(b.TargetX, 0f, "huye hacia el oeste, lejos del jugador");
            Assert.AreEqual(b.RunSpeed, b.Speed);
            b.Update(0.1f, -40f, 0f, 5f, 0f, Anywhere);                     // ya esta a 45 m
            Assert.AreEqual(WanderMode.Idle, b.Mode);
        }

        [Test]
        public void NeverChoosesForbiddenTargets_AndStaysPutIfNoneIsValid()
        {
            var b = new WanderBrain(9, 0f, 0f);
            for (int i = 0; i < 2000; i++) { b.Update(0.1f, 0f, 0f, 900f, 900f, (x, z) => false); Assert.AreNotEqual(WanderMode.Walk, b.Mode); }
        }

        [Test]
        public void SameSeedGivesSameBehaviour()
        {
            var a = new WanderBrain(3, 10f, 10f); var c = new WanderBrain(3, 10f, 10f);
            for (int i = 0; i < 600; i++)
            {
                a.Update(0.1f, 10f, 10f, 400f, 400f, Anywhere); c.Update(0.1f, 10f, 10f, 400f, 400f, Anywhere);
                Assert.AreEqual(a.Mode, c.Mode); Assert.AreEqual(a.TargetX, c.TargetX, 1e-4f);
            }
        }
    }
}
