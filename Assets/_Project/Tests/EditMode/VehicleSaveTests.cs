using HuesoOxido.Collection;
using HuesoOxido.Core;
using HuesoOxido.SaveSystem;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class VehicleSaveTests
    {
        static SaveBundle Bundle(VehicleCondition vc)
        {
            var l = new HuesoOxido.Tests.TestLookup();
            return new SaveBundle
            {
                Wallet = new HuesoOxido.Economy.Wallet(0), Backpack = new HuesoOxido.Inventory.InventoryModel("m", 8f, l), Trunk = new HuesoOxido.Inventory.InventoryModel("b", 40f, l),
                Upgrades = new HuesoOxido.Economy.UpgradeService(HuesoOxido.Economy.DefaultUpgrades.Create()),
                Permits = new HuesoOxido.Economy.PermitService(new[] { HuesoOxido.Economy.PermitService.ForestRuins }),
                Collection = new CollectionLog(), Energy = new HuesoOxido.Survival.EnergyModel(100f),
                Clock = new HuesoOxido.Survival.GameClock(17f, 1), Weather = new HuesoOxido.Survival.WeatherModel(7), Fuel = new FuelTank(40f),
                Quests = new QuestManager(), VehicleState = vc,
            };
        }

        [Test]
        public void Condition_SurvivesSaveAndLoad()
        {
            var a = new VehicleCondition(); a.Set(0.37f);
            var d = new SaveData(); GameSaveCodec.Capture(d, Bundle(a));
            var b = new VehicleCondition(); GameSaveCodec.Restore(SaveMigrator.Migrate(d), Bundle(b));
            Assert.AreEqual(0.37f, b.Value, 1e-5f);
        }

        [Test]
        public void OldSaves_WithoutTheField_LoadAsNew()
        {
            var old = new SaveData();                       // VehicleCondition por defecto = -1
            var b = new VehicleCondition(); b.Set(0.2f);
            GameSaveCodec.Restore(SaveMigrator.Migrate(old), Bundle(b));
            Assert.AreEqual(1f, b.Value);
        }
    }
}
