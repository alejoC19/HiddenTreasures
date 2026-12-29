using HuesoOxido.Core;
using HuesoOxido.Materials;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class VehicleConditionTests
    {
        [Test]
        public void SoftBumps_DoNothing_HardHitsDamage_AndDamageIsCappedPerHit()
        {
            var c = new VehicleCondition();
            Assert.AreEqual(0f, c.Hit(3f)); Assert.AreEqual(1f, c.Value);
            float d = c.Hit(10f); Assert.Greater(d, 0f); Assert.Less(c.Value, 1f);
            Assert.AreEqual(VehicleCondition.MaxHitDamage, VehicleCondition.DamageFor(80f), 1e-6f);
            Assert.Greater(VehicleCondition.DamageFor(12f), VehicleCondition.DamageFor(8f));
        }

        [Test]
        public void Power_NeverBelowSixtyPercent_AndRepairRestoresIt()
        {
            var c = new VehicleCondition(); for (int i = 0; i < 20; i++) c.Hit(40f);
            Assert.AreEqual(0f, c.Value); Assert.AreEqual(VehicleCondition.MinPower, c.PowerFactor, 1e-5f);
            Assert.GreaterOrEqual(c.MoneyCost, 1);
            c.Repair(); Assert.AreEqual(1f, c.Value); Assert.AreEqual(1f, c.PowerFactor, 1e-5f); Assert.AreEqual(0, c.MoneyCost);
        }

        [Test]
        public void Set_ClampsAndLabelsChange()
        {
            var c = new VehicleCondition(); c.Set(2f); Assert.AreEqual(1f, c.Value); c.Set(-1f); Assert.AreEqual(0f, c.Value);
            c.Set(0.9f); StringAssert.Contains("buen", c.Label); c.Set(0.1f); StringAssert.Contains("muy", c.Label);
        }

        static (VehicleMaterialRepair r, CampStore s, VehicleCondition c) New()
        {
            var cat = MaterialCatalog.Default(); var s = new CampStore(new MaterialStash("P", cat, 50f), new MaterialStash("C", cat));
            var c = new VehicleCondition(); return (new VehicleMaterialRepair(s, c, cat), s, c);
        }

        [Test]
        public void MaterialRepair_NeedsDamageAndMaterials_AndIsIdempotent()
        {
            var t = New(); Assert.IsFalse(t.r.Quote().Needed);
            t.c.Set(0.4f);
            Assert.IsFalse(t.r.Quote().CanAfford); Assert.IsNotEmpty(t.r.Quote().MissingLines); Assert.IsFalse(t.r.Repair("a"));
            t.s.Shared.Add("sheet_metal", Grade.Normal, 5); t.s.Personal.Add("mech_parts", Grade.Poor, 3); t.s.Personal.Add("screws", Grade.Normal, 10);
            Assert.IsTrue(t.r.Repair("a")); Assert.AreEqual(1f, t.c.Value);
            int left = t.s.Personal.Count("screws"); Assert.Less(left, 10);
            Assert.IsFalse(t.r.Repair("a")); Assert.AreEqual(left, t.s.Personal.Count("screws"));
        }

        [Test]
        public void MaterialCost_ScalesWithDamage_MinimumOneEach()
        {
            var t = New(); t.c.Set(0.95f); var small = t.r.Quote(); t.c.Set(0.1f); var big = t.r.Quote();
            foreach (var l in small.Cost.Lines) Assert.GreaterOrEqual(l.amount, 1);
            int a = 0, b = 0; foreach (var l in small.Cost.Lines) a += l.amount; foreach (var l in big.Cost.Lines) b += l.amount;
            Assert.Greater(b, a);
        }
    }
}
