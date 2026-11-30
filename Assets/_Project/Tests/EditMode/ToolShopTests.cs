using System.Linq;
using HuesoOxido.Core;
using HuesoOxido.Economy;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class ToolShopTests
    {
        static (ToolShop shop, Loadout l, ToolBelt belt, Wallet w) Make(int money)
        {
            var l = Loadout.Starter(); var w = new Wallet(money); var b = new ToolBelt(l);
            return (new ToolShop(l, b, w), l, b, w);
        }

        [Test]
        public void Rows_ListTheSoldToolsOnly()
        {
            var (shop, _, _, _) = Make(0);
            var ids = shop.Rows().Select(r => r.Id).ToList();
            CollectionAssert.AreEquivalent(new[] { "eq_trowel", "eq_pick", "eq_brush", "eq_pinpointer", "eq_compass", "eq_flashlight", "eq_flashlight_2", "eq_worklight", "eq_camera" }, ids);
            Assert.IsFalse(ids.Contains("eq_shovel"));       // ya se tiene y es gratis
            Assert.IsFalse(ids.Contains("eq_machete"));
        }

        [Test]
        public void Buy_SpendsGrantsAndStopsRepeats()
        {
            var (shop, l, _, w) = Make(50);
            Assert.IsTrue(shop.Buy("eq_trowel"));
            Assert.AreEqual(40, w.Money);
            Assert.IsTrue(l.Owns("eq_trowel")); Assert.IsTrue(l.IsEquipped("eq_trowel"));
            Assert.IsFalse(shop.Buy("eq_trowel"));
            Assert.AreEqual(40, w.Money);
            Assert.IsFalse(shop.Buy("eq_pick"));              // cuesta 60
            Assert.IsFalse(shop.Buy("eq_shovel"));
            Assert.IsFalse(shop.Buy("nada"));
        }

        [Test]
        public void Buy_PickDoesNotKickTheShovelOutOfTheHand()
        {
            var (shop, l, _, _) = Make(500);
            shop.Buy("eq_pick");
            Assert.IsTrue(l.Owns("eq_pick"));
            Assert.IsTrue(l.IsEquipped("eq_shovel"));          // el pico se equipa al elegirlo en la barra (tecla 6)
            Assert.IsFalse(l.IsEquipped("eq_pick"));
        }

        [Test]
        public void Buy_StrongFlashlightReplacesTheBasicOne_AndRefillsTheBattery()
        {
            var (shop, l, belt, _) = Make(500);
            shop.Buy("eq_flashlight");
            belt.ToggleLight(); belt.Tick(100f);
            Assert.IsTrue(shop.Buy("eq_flashlight_2"));
            Assert.IsTrue(l.IsEquipped("eq_flashlight_2")); Assert.IsFalse(l.IsEquipped("eq_flashlight"));
            Assert.AreEqual(1200f, belt.BatterySeconds);
            Assert.IsFalse(shop.Rows().Any(r => r.Id == "eq_flashlight"));
        }

        [Test]
        public void Repair_CostsAndRestores()
        {
            var (shop, l, belt, w) = Make(100);
            Assert.AreEqual(0, shop.Repairs().Count);
            for (int i = 0; i < 20; i++) belt.WearFromDig(EquipmentKind.Shovel, SoilKind.Rocky);
            var r = shop.Repairs().Single();
            Assert.AreEqual(EquipmentKind.Shovel, r.Kind);
            Assert.Greater(r.Cost, 0);
            Assert.IsTrue(shop.Repair(EquipmentKind.Shovel));
            Assert.AreEqual(1f, belt.Durability(EquipmentKind.Shovel));
            Assert.Less(w.Money, 100);
            Assert.IsFalse(shop.Repair(EquipmentKind.Shovel));    // ya esta nueva
            Assert.IsFalse(shop.Repair(EquipmentKind.Pick));      // no la tiene
        }

        [Test]
        public void Repair_NeedsTheMoney()
        {
            var (shop, _, belt, w) = Make(0);
            for (int i = 0; i < 40; i++) belt.WearFromDig(EquipmentKind.Shovel, SoilKind.Rocky);
            w.TrySpend(0);
            Assert.IsFalse(shop.Repair(EquipmentKind.Shovel));
            Assert.AreEqual(0f, belt.Durability(EquipmentKind.Shovel));
        }

        [Test]
        public void SoilMap_ReflectsBiomeAndSurface()
        {
            Assert.AreEqual(SoilKind.Rocky, SoilMap.From(Biomes.ForestId, SurfaceKind.Stone));
            Assert.AreEqual(SoilKind.Soft, SoilMap.From(Biomes.ForestId, SurfaceKind.Grass));
            Assert.AreEqual(SoilKind.Hard, SoilMap.From(Biomes.ForestId, SurfaceKind.Dirt));
            Assert.AreEqual(SoilKind.Hard, SoilMap.From(Biomes.SnowId, SurfaceKind.Grass));
            Assert.AreEqual(SoilKind.Soft, SoilMap.From(Biomes.SwampId, SurfaceKind.Dirt));
            Assert.AreEqual(SoilKind.Soft, SoilMap.From(Biomes.DesertId, SurfaceKind.Grass));
        }

        [Test]
        public void ToolFor_MapsTheHandToADigTool()
        {
            Assert.AreEqual(DigTool.Shovel, DigTechnique.ToolFor(EquipmentKind.Shovel));
            Assert.AreEqual(DigTool.Trowel, DigTechnique.ToolFor(EquipmentKind.Trowel));
            Assert.IsNull(DigTechnique.ToolFor(EquipmentKind.Detector));
            Assert.IsNull(DigTechnique.ToolFor(null));
            Assert.AreEqual(EquipmentKind.Pick, DigTechnique.KindOf(DigTool.Pick));
            Assert.IsNull(DigTechnique.KindOf(DigTool.Hands));
        }

        [Test]
        public void SwitchedOffFlashlight_BehavesLikeNone_AtNight()
        {
            var l = new Loadout(); l.Grant("eq_shovel"); l.Equip("eq_shovel"); l.Grant("eq_flashlight"); l.Equip("eq_flashlight");
            var on = DigTechnique.Plan(l, new DigContext { Soil = SoilKind.Soft, DepthMeters = 0.3f, Dark = true });
            var off = DigTechnique.Plan(l, new DigContext { Soil = SoilKind.Soft, DepthMeters = 0.3f, Dark = true, FlashlightOff = true });
            Assert.Less(off.SpeedMultiplier, on.SpeedMultiplier);
            Assert.Greater(off.DamageRisk, on.DamageRisk);
        }

        [Test]
        public void ToolBelt_StateRoundTrips()
        {
            var l = Loadout.Starter(); var a = new ToolBelt(l);
            a.WearFromDig(EquipmentKind.Shovel, SoilKind.Rocky);
            var b = new ToolBelt(l);
            b.RestoreState(a.DurabilitySnapshot(), 123f);
            Assert.AreEqual(a.Durability(EquipmentKind.Shovel), b.Durability(EquipmentKind.Shovel), 1e-6f);
            Assert.AreEqual(123f, b.BatterySeconds);
            b.RestoreState(null, 99999f);
            Assert.AreEqual(600f, b.BatterySeconds);              // acota a la capacidad (nivel 1 = 600 s)
            l.Grant("eq_flashlight"); l.Equip("eq_flashlight");
            b.RestoreState(null, 123f);
            Assert.AreEqual(123f, b.BatterySeconds);
            b.RestoreState(null, -1f);
            Assert.AreEqual(b.BatteryCapacity(), b.BatterySeconds);
            Assert.AreEqual(1f, b.Durability(EquipmentKind.Shovel));
        }
    }
}
