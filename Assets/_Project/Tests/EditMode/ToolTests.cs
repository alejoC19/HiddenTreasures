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
            var guarded = DigTechnique.Plan(With("eq_shovel"), new DigContext { Soil = SoilKind.Soft, DepthMeters = 0.2f, Rarity = Rarity.Common, Pinpointed = true });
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
            Assert.IsTrue(belt.Cycle(1)); Assert.AreEqual(2, belt.ActiveSlot);   // detector (la linterna no se lleva en la mano)
            Assert.IsTrue(belt.Cycle(1)); Assert.AreEqual(3, belt.ActiveSlot);   // pala
            Assert.IsTrue(belt.Cycle(1)); Assert.AreEqual(2, belt.ActiveSlot);   // vuelve al detector (el resto esta bloqueado)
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

        // ---------- Distribucion de ranuras (la elige el jugador) ----------
        [Test]
        public void Layout_StartsWithTheDefaultOrder_AndCanBeReset()
        {
            var belt = new ToolBelt(Loadout.ExplorerStart());
            for (int i = 0; i < ToolBelt.SlotCount; i++) Assert.AreEqual(ToolBelt.DefaultLayout[i], belt.KindAt(i));
            Assert.AreEqual(7, belt.SlotOf(EquipmentKind.Pinpointer));
            Assert.AreEqual(-1, belt.SlotOf(EquipmentKind.WorkLight));
            belt.Assign(0, EquipmentKind.Detector);
            belt.ResetLayout();
            Assert.AreEqual(EquipmentKind.Compass, belt.KindAt(0));
        }

        [Test]
        public void Assign_PutsAnOwnedToolInAnySlot_SwappingWhenItWasElsewhere()
        {
            var belt = new ToolBelt(Loadout.ExplorerStart());
            Assert.IsTrue(belt.Assign(0, EquipmentKind.Shovel));          // la pala pasa a la tecla 1
            Assert.AreEqual(EquipmentKind.Shovel, belt.KindAt(0));
            Assert.AreEqual(EquipmentKind.Compass, belt.KindAt(3));       // la brujula ocupa el lugar que dejo la pala
            Assert.AreEqual(1, belt.Layout().Count(k => k == EquipmentKind.Shovel));
            Assert.IsTrue(belt.TrySelect(0));
            Assert.AreEqual(EquipmentKind.Shovel, belt.Active);
        }

        [Test]
        public void Assign_RejectsToolsYouDoNotHave_AndBadSlots()
        {
            var belt = new ToolBelt(Loadout.ExplorerStart());
            Assert.IsFalse(belt.Assign(4, EquipmentKind.Pick));           // no la tiene
            Assert.AreEqual(EquipmentKind.Trowel, belt.KindAt(4));
            Assert.IsFalse(belt.Assign(-1, EquipmentKind.Shovel));
            Assert.IsFalse(belt.Assign(9, EquipmentKind.Shovel));
            Assert.IsFalse(belt.Assign(0, EquipmentKind.Machete));        // no es una herramienta de la barra
        }

        [Test]
        public void Assign_CanEmptyASlot_AndAnEmptySlotIsNotUsable()
        {
            var belt = new ToolBelt(Loadout.ExplorerStart());
            Assert.IsTrue(belt.Assign(6, null));
            Assert.IsNull(belt.KindAt(6));
            Assert.AreEqual(ToolAvailability.Empty, belt.AvailabilityOfSlot(6));
            Assert.IsFalse(belt.TrySelect(6));
            Assert.IsTrue(belt.Assign(6, EquipmentKind.Shovel));          // la pala vuelve a una ranura vacia y deja la suya vacia
            Assert.IsNull(belt.KindAt(3));
        }

        [Test]
        public void Assign_ChangingTheHeldSlotHolstersIt()
        {
            var belt = new ToolBelt(Loadout.ExplorerStart());
            belt.TrySelect(3);
            belt.Assign(3, EquipmentKind.Detector);
            Assert.IsNull(belt.Active);
        }

        [Test]
        public void Layout_SurvivesSaveAndLoad_AndBadDataFallsBackToDefault()
        {
            var l = Loadout.ExplorerStart(); l.Grant("eq_worklight");
            var a = new ToolBelt(l);
            a.Assign(0, EquipmentKind.WorkLight); a.Assign(8, null); a.Assign(3, EquipmentKind.Detector);
            var b = new ToolBelt(l);
            b.RestoreLayout(a.LayoutSnapshot());
            for (int i = 0; i < ToolBelt.SlotCount; i++) Assert.AreEqual(a.KindAt(i), b.KindAt(i), "ranura " + i);
            b.RestoreLayout(null);
            Assert.AreEqual(EquipmentKind.Compass, b.KindAt(0));
            b.RestoreLayout(new[] { "Shovel", "Shovel", "Basura", "", "Pick", "Detector", "Detector", "", "" });
            Assert.AreEqual(1, b.Layout().Count(k => k == EquipmentKind.Shovel));          // sin repetidos
            Assert.AreEqual(1, b.Layout().Count(k => k == EquipmentKind.Detector));
            Assert.IsNull(b.KindAt(2));                                                    // un tipo desconocido deja la ranura vacia
        }

        [Test]
        public void Cycle_OnlyVisitsHandTools_InTheChosenLayout()
        {
            var l = Loadout.ExplorerStart();
            var belt = new ToolBelt(l);
            belt.Assign(0, EquipmentKind.Shovel);                          // la pala en la 1; la brujula en la 4
            Assert.IsTrue(belt.Cycle(1)); Assert.AreEqual(0, belt.ActiveSlot);
            Assert.IsTrue(belt.Cycle(1)); Assert.AreEqual(2, belt.ActiveSlot);   // salta la linterna (2) y llega al detector
            Assert.IsTrue(belt.Cycle(1)); Assert.AreEqual(0, belt.ActiveSlot);   // la brujula (4) no se lleva en la mano
        }

        [Test]
        public void KindHelpers_ClassifyHandToolsAndUtilities()
        {
            foreach (var k in new[] { EquipmentKind.Detector, EquipmentKind.Shovel, EquipmentKind.Trowel, EquipmentKind.Pick, EquipmentKind.Brush, EquipmentKind.Pinpointer, EquipmentKind.Camera })
                Assert.IsTrue(ToolBelt.IsHandTool(k), k.ToString());
            foreach (var k in new[] { EquipmentKind.Compass, EquipmentKind.Flashlight, EquipmentKind.WorkLight })
            { Assert.IsFalse(ToolBelt.IsHandTool(k), k.ToString()); Assert.IsTrue(ToolBelt.IsAssignable(k)); }
            foreach (var k in ToolBelt.Assignable) Assert.IsNotEmpty(ToolBelt.NameOfKind(k));
            Assert.IsFalse(ToolBelt.IsAssignable(EquipmentKind.Radio));
        }
    }
}
