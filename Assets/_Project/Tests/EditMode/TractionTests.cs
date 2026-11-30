using System.Linq;
using HuesoOxido.Core;
using HuesoOxido.Economy;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class TractionTests
    {
        static Traction T(TerrainSurface s, float wet = 0f, int tires = 0) => TractionModel.Evaluate(s, wet, tires);

        [Test]
        public void DryRoad_IsTheReference()
        {
            var t = T(TerrainSurface.Road);
            Assert.AreEqual(1f, t.Grip, 1e-4f);
            Assert.AreEqual(1f, t.Drag, 1e-4f);
            Assert.IsFalse(t.IsHard);
        }

        [Test]
        public void Rain_TurnsDirtAndGrassIntoHardMud()
        {
            var dry = T(TerrainSurface.Dirt); var soaked = T(TerrainSurface.Dirt, 1f);
            Assert.Less(soaked.Grip, dry.Grip - 0.3f);
            Assert.Greater(soaked.Drag, dry.Drag * 1.5f);
            Assert.AreEqual("Barro", soaked.Label);
            Assert.IsTrue(soaked.IsHard);
            Assert.Less(T(TerrainSurface.Grass, 1f).Grip, T(TerrainSurface.Grass).Grip);
        }

        [Test]
        public void WetSand_FirmsUp_ButSnowSoftens()
        {
            Assert.Greater(T(TerrainSurface.Sand, 1f).Grip, T(TerrainSurface.Sand).Grip);
            Assert.Less(T(TerrainSurface.Sand, 1f).Drag, T(TerrainSurface.Sand).Drag);
            Assert.Less(T(TerrainSurface.Snow, 1f).Grip, T(TerrainSurface.Snow).Grip);
        }

        [Test]
        public void Ordering_MudIsWorseThanSnowWorseThanSandWorseThanGrassWorseThanRoad()
        {
            var g = new[] { TerrainSurface.Mud, TerrainSurface.Snow, TerrainSurface.Sand, TerrainSurface.Grass, TerrainSurface.Road }.Select(s => T(s).Grip).ToList();
            CollectionAssert.AreEqual(g.OrderBy(x => x).ToList(), g);
        }

        [Test]
        public void BetterTires_RecoverGripAndDrag_ButOnlyWhereTheTerrainIsBad()
        {
            var bad0 = T(TerrainSurface.Mud, 0f, 0); var bad3 = T(TerrainSurface.Mud, 0f, 3);
            Assert.Greater(bad3.Grip, bad0.Grip + 0.15f);
            Assert.Less(bad3.Drag, bad0.Drag);
            Assert.AreEqual(1f, T(TerrainSurface.Road, 0f, 3).Grip, 1e-4f);       // el camino seco no mejora
            Assert.LessOrEqual(T(TerrainSurface.Rock, 0f, 3).Grip, 1.05f + 1e-4f);
            for (int i = 1; i <= 3; i++) Assert.Greater(T(TerrainSurface.Snow, 0f, i).Grip, T(TerrainSurface.Snow, 0f, i - 1).Grip);
        }

        [Test]
        public void Inputs_AreClamped()
        {
            Assert.AreEqual(T(TerrainSurface.Dirt, 1f).Grip, T(TerrainSurface.Dirt, 5f).Grip, 1e-5f);
            Assert.AreEqual(T(TerrainSurface.Dirt, 0f).Grip, T(TerrainSurface.Dirt, -2f).Grip, 1e-5f);
            Assert.AreEqual(T(TerrainSurface.Mud, 0f, 3).Grip, T(TerrainSurface.Mud, 0f, 9).Grip, 1e-5f);
            foreach (TerrainSurface s in System.Enum.GetValues(typeof(TerrainSurface)))
                foreach (var w in new[] { 0f, 0.5f, 1f })
                { var t = T(s, w, 0); Assert.GreaterOrEqual(t.Grip, 0.25f); Assert.GreaterOrEqual(t.Drag, 0.6f); Assert.IsNotEmpty(t.Label); }
        }

        [Test]
        public void BiomeMapping_SameGrassDifferentWorld()
        {
            Assert.AreEqual(TerrainSurface.Grass, TractionModel.Map(Biomes.ForestId, SurfaceKind.Grass));
            Assert.AreEqual(TerrainSurface.Sand, TractionModel.Map(Biomes.DesertId, SurfaceKind.Grass));
            Assert.AreEqual(TerrainSurface.Snow, TractionModel.Map(Biomes.SnowId, SurfaceKind.Grass));
            Assert.AreEqual(TerrainSurface.Mud, TractionModel.Map(Biomes.SwampId, SurfaceKind.Grass));
            Assert.AreEqual(TerrainSurface.Road, TractionModel.Map(Biomes.ForestId, SurfaceKind.Dirt));
            Assert.AreEqual(TerrainSurface.Rock, TractionModel.Map(Biomes.SwampId, SurfaceKind.Stone));
        }

        [Test]
        public void Wetness_RisesInRain_DriesSlowlyAfter()
        {
            var w = new GroundWetness();
            w.Tick(GroundWetness.SoakSecondsInRain, WeatherKind.Rain);
            Assert.AreEqual(1f, w.Value, 1e-4f);
            w.Tick(60f, WeatherKind.Clear);
            Assert.Greater(w.Value, 0.8f);                                         // un rato despues de llover sigue mojado
            w.Tick(GroundWetness.DrySecondsClear, WeatherKind.Clear);
            Assert.AreEqual(0f, w.Value, 1e-4f);
            w.Tick(1000f, WeatherKind.Clear);
            Assert.AreEqual(0f, w.Value);                                          // nunca baja de 0
            w.Tick(100000f, WeatherKind.Rain);
            Assert.AreEqual(1f, w.Value);                                          // ni pasa de 1
        }

        [Test]
        public void Wetness_CloudsDryMoreSlowlyThanSun_AndFogAddsLittle()
        {
            var a = new GroundWetness(); a.Set(0.8f); a.Tick(100f, WeatherKind.Clear);
            var b = new GroundWetness(); b.Set(0.8f); b.Tick(100f, WeatherKind.Cloudy);
            var c = new GroundWetness(); c.Set(0.2f); c.Tick(100f, WeatherKind.Fog);
            Assert.Less(a.Value, b.Value);
            Assert.Greater(c.Value, 0.2f); Assert.Less(c.Value, 0.35f);
            a.Tick(-5f, WeatherKind.Rain);
            Assert.Less(a.Value, 0.8f);                                            // dt negativo no hace nada
        }

        [Test]
        public void GarageUpgrades_ExistAndAreSeparatedFromTheShop()
        {
            var ups = DefaultUpgrades.Create();
            foreach (var id in new[] { "engine", "tires", "battery", "tank", "trunk" }) Assert.IsTrue(ups.Any(u => u.Id == id && UpgradeKinds.IsGarage(u.Kind)), id);
            Assert.IsFalse(UpgradeKinds.IsGarage(UpgradeKind.DigSpeed));
            Assert.IsFalse(UpgradeKinds.IsGarage(UpgradeKind.BackpackCapacity));
            Assert.AreEqual(ups.Count, ups.Select(u => u.Id).Distinct().Count());
        }

        [Test]
        public void Garage_PurchasesAffectTuning()
        {
            var svc = new UpgradeService(DefaultUpgrades.Create()); var wallet = new Wallet(5000);
            Assert.AreEqual(0f, svc.Bonus(UpgradeKind.VehicleTires));
            Assert.IsTrue(svc.TryPurchase("tires", wallet)); Assert.IsTrue(svc.TryPurchase("tires", wallet));
            Assert.AreEqual(2f, svc.Bonus(UpgradeKind.VehicleTires));
            Assert.Greater(T(TerrainSurface.Mud, 0f, (int)svc.Bonus(UpgradeKind.VehicleTires)).Grip, T(TerrainSurface.Mud).Grip);
            Assert.IsTrue(svc.TryPurchase("engine", wallet));
            Assert.AreEqual(1f, svc.Bonus(UpgradeKind.VehicleEngine));
        }
    }
}
