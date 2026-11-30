using System.Linq;
using HuesoOxido.Economy;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class GarageTests
    {
        static (GarageService g, UpgradeService u, Wallet w) Make(int money)
        {
            var u = new UpgradeService(DefaultUpgrades.Create()); var w = new Wallet(money);
            return (new GarageService(u, w), u, w);
        }

        [Test]
        public void Rows_ListOnlyVehicleUpgrades()
        {
            var (g, _, _) = Make(0);
            var ids = g.Rows().Select(r => r.Id).ToList();
            CollectionAssert.AreEquivalent(new[] { "trunk", "tank", "engine", "tires", "battery" }, ids);
        }

        [Test]
        public void Buy_SpendsMoneyAndRaisesTheLevel_AndRespectsFunds()
        {
            var (g, u, w) = Make(100);
            Assert.IsFalse(g.Buy("engine"));                       // cuesta 220
            Assert.AreEqual(100, w.Money);
            Assert.IsTrue(g.Buy("battery"));                       // cuesta 90
            Assert.AreEqual(10, w.Money);
            Assert.AreEqual(1, u.Level("battery"));
            Assert.IsFalse(g.Rows().First(r => r.Id == "battery").CanBuy);
        }

        [Test]
        public void Buy_RejectsShopUpgradesAndUnknownIds()
        {
            var (g, u, w) = Make(5000);
            Assert.IsFalse(g.Buy("shovel"));
            Assert.IsFalse(g.Buy("nada"));
            Assert.AreEqual(5000, w.Money);
            Assert.AreEqual(0, u.Level("shovel"));
        }

        [Test]
        public void Buy_StopsAtMaxLevel()
        {
            var (g, _, w) = Make(100000);
            for (int i = 0; i < 10; i++) g.Buy("battery");
            var row = g.Rows().First(r => r.Id == "battery");
            Assert.AreEqual(row.MaxLevel, row.Level);
            Assert.AreEqual(-1, row.NextCost);
            Assert.IsFalse(row.CanBuy);
        }

        [Test]
        public void Tuning_FollowsLevels()
        {
            var (g, u, w) = Make(100000);
            Assert.AreEqual(1f, GarageService.EnginePower(u));
            g.Buy("engine"); g.Buy("engine");
            Assert.AreEqual(1.24f, GarageService.EnginePower(u), 1e-4f);
            g.Buy("tires");
            Assert.AreEqual(1, GarageService.TireLevel(u));
            g.Buy("battery");
            Assert.AreEqual(1.4f, GarageService.LightBoost(u), 1e-4f);
            Assert.AreEqual(3, g.Stats().Length);
            StringAssert.Contains("24%", g.Stats()[0]);
        }

        [Test]
        public void Stats_ReflectTankAndTrunkBonuses()
        {
            var (g, _, _) = Make(100000);
            StringAssert.Contains("40 L", g.Stats()[2]); StringAssert.Contains("40 kg", g.Stats()[2]);
            g.Buy("tank"); g.Buy("trunk");
            StringAssert.Contains("60 L", g.Stats()[2]); StringAssert.Contains("55 kg", g.Stats()[2]);
        }
    }
}
