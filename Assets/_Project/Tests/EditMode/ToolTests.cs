using System;
using System.Linq;
using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class ToolTests
    {
        static Loadout With(params string[] ids)
        {
            var l = new Loadout();
            foreach (var id in ids) { l.Grant(id); l.Equip(id); }
            return l;
        }

        static DigContext Ctx(SoilKind soil = SoilKind.Soft, float depth = 0.3f, Rarity r = Rarity.Common, bool dark = false, bool work = false)
            => new DigContext { Soil = soil, DepthMeters = depth, Rarity = r, Dark = dark, WorkLightPlaced = work };

        // ---------- DigTechnique ----------
        [Test]
        public void ShallowSoft_AnyToolWorks_ShovelIsFastest()
        {
            var l = With("eq_shovel", "eq_trowel");
            var f = DigTechnique.Feasible(l, Ctx(depth: 0.2f));
            CollectionAssert.AreEqual(new[] { DigTool.Shovel, DigTool.Trowel, DigTool.Hands }, f);
        }

        [Test]
        public void Depth_LimitsHandsAndTrowel()
        {
            var l = With("eq_trowel");
            CollectionAssert.AreEqual(new[] { DigTool.Trowel }, DigTechnique.Feasible(l, Ctx(depth: 0.4f)));
            Assert.IsFalse(DigTechnique.Plan(l, Ctx(depth: 0.8f)).Possible);
        }

        [Test]
        public void HardOrRockySoil_NeedsRealTools()
        {
            Assert.IsFalse(DigTechnique.Plan(With(), Ctx(SoilKind.Hard, 0.2f)).Possible);
            var rocky = DigTechnique.Plan(With("eq_shovel"), Ctx(SoilKind.Rocky, 0.5f));
            Assert.IsTrue(rocky.Possible);
            Assert.AreEqual(0.4f, rocky.SpeedMultiplier, 1e-4f);       // reusa EquipmentEffects.DigMultiplier
            Assert.IsFalse(DigTechnique.Plan(With("eq_trowel"), Ctx(SoilKind.Rocky, 0.2f)).Possible);
        }

        [Test]
        public void PickBeatsShovelOnHardSoil_AndPlanFollowsThePreferenceWhenValid()
        {
            var pick = With("eq_pick");
            Assert.AreEqual(DigTool.Pick, DigTechnique.Plan(pick, Ctx(SoilKind.Hard, 0.6f)).Tool);
            var both = With("eq_shovel", "eq_trowel");
            Assert.AreEqual(DigTool.Trowel, DigTechnique.Plan(both, Ctx(depth: 0.2f), DigTool.Trowel).Tool);
            Assert.AreEqual(DigTool.Shovel, DigTechnique.Plan(both, Ctx(depth: 0.2f), DigTool.Pick).Tool);   // el pico no esta: cae a la mas rapida
        }

        [Test]
        public void ShovelRisksShallowFinds_TrowelAndPinpointerProtectThem()
        {
            var shovel = DigTechnique.Plan(With("eq_shovel"), Ctx(depth: 0.2f));
            var trowel = DigTechnique.Plan(With("eq_shovel", "eq_trowel"), Ctx(depth: 0.2f), DigTool.Trowel);
            var guarded = DigTechnique.Plan(With("eq_shovel", "eq_pinpointer"), Ctx(depth: 0.2f));
            Assert.Greater(shovel.DamageRisk, trowel.DamageRisk * 3f);
            Assert.AreEqual(shovel.DamageRisk * 0.5f, guarded.DamageRisk, 1e-4f);
            Assert.IsTrue(trowel.RequiresCrouch);
            Assert.IsFalse(shovel.RequiresCrouch);
        }

        [Test]
        public void RareFinds_AreMoreFragile()
        {
            var l = With("eq_shovel");
            Assert.Greater(DigTechnique.Plan(l, Ctx(r: Rarity.Rare)).DamageRisk, DigTechnique.Plan(l, Ctx(r: Rarity.Common)).DamageRisk);
        }

        [Test]
        public void Darkness_SlowsAndRisksMoreUntilALampIsPlaced()
        {
            var basic = With("eq_shovel", "eq_flashlight");
            var strong = With("eq_shovel", "eq_flashlight_2");
            var day = DigTechnique.Plan(basic, Ctx());
            var night = DigTechnique.Plan(basic, Ctx(dark: true));
            var nightStrong = DigTechnique.Plan(strong, Ctx(dark: true));
            var nightLamp = DigTechnique.Plan(basic, Ctx(dark: true, work: true));
            Assert.Less(night.SpeedMultiplier, day.SpeedMultiplier);
            Assert.Greater(night.DamageRisk, day.DamageRisk);
            Assert.Greater(nightStrong.SpeedMultiplier, night.SpeedMultiplier);
            Assert.AreEqual(day.SpeedMultiplier, nightLamp.SpeedMultiplier, 1e-4f);
        }

        [Test]
        public void RiskNeverExceedsCap_AndRollIsDeterministic()
        {
            var plan = DigTechnique.Plan(With("eq_pick"), Ctx(SoilKind.Hard, 0.2f, Rarity.Legendary, dark: true));
            Assert.LessOrEqual(plan.DamageRisk, 0.9f);
            var a = new Random(9); var b = new Random(9);
            for (int i = 0; i < 100; i++) Assert.AreEqual(DigTechnique.RollConditionLoss(plan, a), DigTechnique.RollConditionLoss(plan, b));
            Assert.AreEqual(0f, DigTechnique.RollConditionLoss(new DigPlan { Possible = false }, a));
            Assert.Throws<ArgumentNullException>(() => DigTechnique.RollConditionLoss(plan, null));
        }

        // ---------- Equipo nuevo ----------
        [Test]
        public void NewEquipment_ExistsAndStrongFlashlightSeesFurther()
        {
            foreach (var id in new[] { "eq_trowel", "eq_pinpointer", "eq_worklight", "eq_flashlight_2" }) Assert.IsNotNull(DefaultEquipment.Get(id), id);
            Assert.AreEqual(24f, EquipmentEffects.From(With("eq_flashlight")).NightVisionMeters);
            Assert.AreEqual(34f, EquipmentEffects.From(With("eq_flashlight_2")).NightVisionMeters);
            Assert.IsTrue(EquipmentEffects.From(With("eq_worklight")).CanPlaceWorkLight);
            Assert.IsTrue(EquipmentEffects.From(With("eq_pinpointer")).HasPinpointer);
        }

        [Test]
        public void Flashlights_AreExclusive_TheBetterOneReplacesTheBasic()
        {
            var l = With("eq_flashlight", "eq_flashlight_2");
            Assert.IsFalse(l.IsEquipped("eq_flashlight"));
            Assert.IsTrue(l.IsEquipped("eq_flashlight_2"));
            Assert.AreEqual("eq_flashlight_2", l.OwnedIdOfKind(EquipmentKind.Flashlight));
        }

        // ---------- ToolBelt ----------
        [Test]
        public void Belt_LocksToolsYouDoNotOwn_AndSelectsOwnedOnes()
        {
            var belt = new ToolBelt(Loadout.Starter());
            Assert.AreEqual(ToolAvailability.Locked, belt.AvailabilityOf(EquipmentKind.Pick));
            Assert.IsFalse(belt.TrySelect(5));
            Assert.IsTrue(belt.TrySelect(3));   // pala
            Assert.AreEqual(EquipmentKind.Shovel, belt.Active);
            belt.Holster();
            Assert.IsNull(belt.Active);
        }

        [Test]
        public void Belt_SwitchingBetweenShovelAndPickEquipsTheRightOne()
        {
            var l = Loadout.Starter(); l.Grant("eq_pick");
            var belt = new ToolBelt(l);
            Assert.IsTrue(belt.TrySelect(5));
            Assert.IsTrue(l.Has(EquipmentKind.Pick)); Assert.IsFalse(l.Has(EquipmentKind.Shovel));
            Assert.IsTrue(belt.TrySelect(3));
            Assert.IsTrue(l.Has(EquipmentKind.Shovel)); Assert.IsFalse(l.Has(EquipmentKind.Pick));
        }

        [Test]
        public void Belt_Cycle_SkipsLockedSlotsAndWraps()
        {
            var l = Loadout.Starter(); l.Grant("eq_flashlight");
            var belt = new ToolBelt(l);
            Assert.IsTrue(belt.Cycle(1)); Assert.AreEqual(1, belt.ActiveSlot);   // linterna
            Assert.IsTrue(belt.Cycle(1)); Assert.AreEqual(2, belt.ActiveSlot);   // detector
            Assert.IsTrue(belt.Cycle(1)); Assert.AreEqual(3, belt.ActiveSlot);   // pala
            Assert.IsTrue(belt.Cycle(1)); Assert.AreEqual(1, belt.ActiveSlot);   // vuelve a la linterna (el resto esta bloqueado)
            Assert.IsTrue(belt.Cycle(-1)); Assert.AreEqual(3, belt.ActiveSlot);
            Assert.IsFalse(belt.Cycle(0));
        }

        [Test]
        public void Belt_ToolsWearOutBreakAndGetRepaired()
        {
            var l = Loadout.Starter();
            var belt = new ToolBelt(l);
            belt.TrySelect(3);
            for (int i = 0; i < 200; i++) belt.WearFromDig(EquipmentKind.Shovel, SoilKind.Rocky);
            Assert.AreEqual(0f, belt.Durability(EquipmentKind.Shovel));
            Assert.AreEqual(ToolAvailability.Broken, belt.AvailabilityOf(EquipmentKind.Shovel));
            Assert.IsNull(belt.Active);                 // se rompio en la mano
            Assert.IsFalse(belt.TrySelect(3));
            Assert.AreEqual(1, belt.RepairCost(EquipmentKind.Shovel));   // la pala basica cuesta 0: arreglarla vale lo minimo
            belt.Repair(EquipmentKind.Shovel);
            Assert.AreEqual(1f, belt.Durability(EquipmentKind.Shovel));
            Assert.IsTrue(belt.TrySelect(3));
        }

        [Test]
        public void Belt_WearDependsOnSoilAndTool()
        {
            Assert.Greater(ToolBelt.WearFor(EquipmentKind.Shovel, SoilKind.Rocky), ToolBelt.WearFor(EquipmentKind.Shovel, SoilKind.Soft));
            Assert.Greater(ToolBelt.WearFor(EquipmentKind.Trowel, SoilKind.Soft), ToolBelt.WearFor(EquipmentKind.Shovel, SoilKind.Soft));
            Assert.Less(ToolBelt.WearFor(EquipmentKind.Pick, SoilKind.Hard), ToolBelt.WearFor(EquipmentKind.Shovel, SoilKind.Hard));
            var belt = new ToolBelt(Loadout.Starter());
            belt.WearFromDig(EquipmentKind.Compass, SoilKind.Soft);   // no se desgasta
            Assert.AreEqual(1f, belt.Durability(EquipmentKind.Compass));
        }

        [Test]
        public void Belt_FlashlightDrainsShutsOffAndRechargesWithUpgrade()
        {
            var l = With("eq_flashlight");
            var belt = new ToolBelt(l);
            Assert.AreEqual(600f, belt.BatterySeconds);
            Assert.IsTrue(belt.ToggleLight());
            belt.Tick(100f);
            Assert.AreEqual(500f, belt.BatterySeconds, 1e-3f);
            belt.Tick(1000f);
            Assert.IsFalse(belt.LightOn);
            Assert.AreEqual(0f, belt.BatterySeconds);
            Assert.IsFalse(belt.ToggleLight());          // sin bateria no enciende
            l.Grant("eq_flashlight_2"); l.Equip("eq_flashlight_2");
            belt.RechargeFull();
            Assert.AreEqual(1200f, belt.BatterySeconds);
            Assert.IsTrue(belt.ToggleLight());
        }

        [Test]
        public void Belt_NoFlashlightMeansNoLight()
        {
            var belt = new ToolBelt(With("eq_shovel"));
            Assert.IsFalse(belt.ToggleLight());
            belt.Tick(5f);
            Assert.IsFalse(belt.LightOn);
        }
    }
}
