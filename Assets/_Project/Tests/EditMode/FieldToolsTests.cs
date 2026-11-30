using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class FieldToolsTests
    {
        [Test]
        public void Proximity_RisesAsYouGetCloser_AndIsZeroOutOfRange()
        {
            Assert.AreEqual(0f, Pinpointer.Proximity(Pinpointer.Range));
            Assert.AreEqual(0f, Pinpointer.Proximity(50f));
            Assert.AreEqual(1f, Pinpointer.Proximity(0f), 1e-5f);
            Assert.Greater(Pinpointer.Proximity(0.5f), Pinpointer.Proximity(1.5f));
            Assert.AreEqual(0f, Pinpointer.Proximity(float.NaN));
        }

        [Test]
        public void BeepInterval_GetsShorterWhenCloser_AndSilentWhenFar()
        {
            Assert.IsTrue(float.IsPositiveInfinity(Pinpointer.BeepInterval(0f)));
            Assert.AreEqual(0.1f, Pinpointer.BeepInterval(1f), 1e-4f);
            Assert.Less(Pinpointer.BeepInterval(0.8f), Pinpointer.BeepInterval(0.3f));
            Assert.LessOrEqual(Pinpointer.BeepInterval(0.01f), 1.0f);
            Assert.GreaterOrEqual(Pinpointer.BeepInterval(5f), 0.1f - 1e-4f);
        }

        [Test]
        public void Frequency_GoesUpWithProximity()
        {
            Assert.AreEqual(880f, Pinpointer.Frequency(0f), 1e-3f);
            Assert.AreEqual(1760f, Pinpointer.Frequency(1f), 1e-3f);
            Assert.AreEqual(1760f, Pinpointer.Frequency(9f), 1e-3f);
        }

        [Test]
        public void Session_LocatesAfterHoldingOverThePiece()
        {
            var s = new PinpointSession();
            bool located = false;
            for (int i = 0; i < 11 && !located; i++) located = s.Update(0.1f, 0.3f);
            Assert.IsFalse(located);                                   // 1,1 s todavia no
            Assert.IsTrue(s.Update(0.2f, 0.3f));                       // supera 1,2 s
            Assert.IsTrue(s.Located);
            Assert.AreEqual(1f, s.Progress01);
            Assert.IsFalse(s.Update(1f, 0.3f));                        // avisa una sola vez
        }

        [Test]
        public void Session_LosesProgressWhenYouMoveAway()
        {
            var s = new PinpointSession();
            s.Update(1.0f, 0.2f);
            Assert.Greater(s.Progress01, 0.5f);
            s.Update(1.0f, 2.0f);
            Assert.AreEqual(0f, s.Progress01);
            Assert.IsFalse(s.Located);
            s.Update(0.5f, 0.2f); s.Reset();
            Assert.AreEqual(0f, s.Progress01);
            Assert.IsFalse(s.Update(-1f, 0.1f));
        }

        [Test]
        public void WorkLight_PlacesCoversAndPicksUp()
        {
            var w = new WorkLightModel();
            Assert.IsFalse(w.Placed);
            Assert.IsFalse(w.Covers(0f, 0f));
            Assert.AreEqual(WorkLightAction.Placed, w.Toggle(0f, 0f, 0f, 1f, 0f, 1f));
            Assert.IsTrue(w.Placed);
            Assert.IsTrue(w.Covers(5f, 5f));
            Assert.IsFalse(w.Covers(30f, 0f));
            Assert.AreEqual(WorkLightAction.PickedUp, w.Toggle(1.5f, 0f, 1f, 2f, 0f, 2f));    // cerca de la lampara: la guarda
            Assert.IsFalse(w.Placed);
            Assert.IsFalse(w.Covers(1f, 1f));
        }

        [Test]
        public void WorkLight_FarFromIt_MovesItInsteadOfPickingUp()
        {
            var w = new WorkLightModel();
            w.Toggle(0f, 0f, 0f, 1f, 0f, 1f);
            Assert.AreEqual(WorkLightAction.Placed, w.Toggle(40f, 0f, 40f, 41f, 0f, 41f));
            Assert.IsTrue(w.Placed);
            Assert.AreEqual(41f, w.X); Assert.AreEqual(41f, w.Z);
            Assert.IsFalse(w.Covers(1f, 1f));
            Assert.IsTrue(w.Covers(41f, 45f));
            w.PickUp();
            Assert.IsFalse(w.Placed);
        }

        [Test]
        public void Pinpointed_HalvesTheRiskOfDamagingThePiece()
        {
            var l = new Loadout(); l.Grant("eq_shovel"); l.Equip("eq_shovel");
            var plain = DigTechnique.Plan(l, new DigContext { Soil = SoilKind.Soft, DepthMeters = 0.2f });
            var located = DigTechnique.Plan(l, new DigContext { Soil = SoilKind.Soft, DepthMeters = 0.2f, Pinpointed = true });
            Assert.AreEqual(plain.DamageRisk * 0.5f, located.DamageRisk, 1e-4f);
        }
    }
}
