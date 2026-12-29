using System.Collections.Generic;
using HuesoOxido.Collection;
using HuesoOxido.Core;
using HuesoOxido.Economy;
using HuesoOxido.Materials;
using HuesoOxido.SaveSystem;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class WoodAndHomeBuildTests
    {
        static readonly MaterialCatalog Cat = MaterialCatalog.Default();
        static MaterialStash Stash(float kg = 50f) => new MaterialStash("p", Cat, kg);

        [Test]
        public void Wood_GivesTwoOrThree_OncePerLog_AndRegrowsAfterDays()
        {
            var w = new WoodSupply(); var s = Stash();
            int a = w.Gather("log:1:1", 3, s); Assert.That(a, Is.InRange(2, 3)); Assert.AreEqual(a, s.Count("timber"));
            Assert.AreEqual(0, w.Gather("log:1:1", 3, s), "el mismo dia no da mas");
            Assert.AreEqual(0, w.Gather("log:1:1", 3 + WoodSupply.RegrowDays - 1, s));
            Assert.Greater(w.Gather("log:1:1", 3 + WoodSupply.RegrowDays, s), 0);
            Assert.AreEqual(WoodSupply.YieldFor("log:9:9"), WoodSupply.YieldFor("log:9:9"), "determinista");
        }

        [Test]
        public void Wood_WithNoRoom_DoesNotMarkTheLogAsTaken()
        {
            var w = new WoodSupply(); var s = Stash(0.1f);
            Assert.AreEqual(0, w.Gather("log:2:2", 1, s)); Assert.IsTrue(w.Available("log:2:2", 1));
        }

        [Test]
        public void Wood_RestoreDropsCorruptRows_AndSnapshotIsSorted()
        {
            var w = new WoodSupply(); w.Restore(new[] { ("b", 5), ("", 3), ("a", -1), ("c", 2) });
            var snap = w.Snapshot(); Assert.AreEqual(2, snap.Count); Assert.AreEqual("b", snap[0].id);
        }

        static (HomeService home, HomeMaterials mats, CampStore store, Wallet wallet) Home(int money, int level, params (string, int)[] stock)
        {
            var p = new PlayerProgress(); p.Restore(PlayerProgress.XpForLevel(level)); var wl = new Wallet(money);
            var store = new CampStore(Stash(), new MaterialStash("c", Cat));
            foreach (var (m, n) in stock) store.Shared.Add(m, Grade.Normal, n);
            return (new HomeService(p, wl), new HomeMaterials(store, Cat), store, wl);
        }

        [Test]
        public void Cabin_WithMaterials_CostsHalfTheMoney_AndConsumesThem()
        {
            var t = Home(1000, 4, ("timber", 12), ("nails", 12), ("sheet_metal", 4));
            Assert.IsTrue(t.home.CanBuyNextStageWithMaterials(t.mats));
            Assert.IsTrue(t.home.BuyNextStageWithMaterials(t.mats));
            Assert.AreEqual(1, t.home.Stage); Assert.AreEqual(1000 - 450, t.wallet.Money);
            Assert.AreEqual(0, t.store.Shared.Count("timber"));
        }

        [Test]
        public void MissingMaterialsOrMoney_ChargesNothing()
        {
            var a = Home(1000, 4, ("timber", 11), ("nails", 12), ("sheet_metal", 4));
            Assert.IsFalse(a.home.BuyNextStageWithMaterials(a.mats)); Assert.AreEqual(1000, a.wallet.Money); Assert.AreEqual(11, a.store.Shared.Count("timber"));
            var b = Home(400, 4, ("timber", 12), ("nails", 12), ("sheet_metal", 4));
            Assert.IsFalse(b.home.BuyNextStageWithMaterials(b.mats)); Assert.AreEqual(12, b.store.Shared.Count("timber"));
        }

        [Test]
        public void MaterialsDoNotSkipLevelOrStageRequirements()
        {
            var lowLevel = Home(5000, 1, ("timber", 30), ("nails", 24), ("sheet_metal", 8));
            Assert.IsFalse(lowLevel.home.BuyNextStageWithMaterials(lowLevel.mats));
            var noCabin = Home(5000, 8, ("timber", 6), ("nails", 8));
            Assert.IsFalse(noCabin.home.BuyFeatureWithMaterials(HomeCatalog.Showcase, noCabin.mats), "la vitrina pide cabaña");
        }

        [Test]
        public void FeatureWithMaterials_Works_AndEveryRecipeUsesObtainableMaterials()
        {
            var t = Home(1000, 2, ("iron", 4), ("screws", 6));
            Assert.IsTrue(t.home.BuyFeatureWithMaterials(HomeCatalog.Restoration, t.mats)); Assert.IsTrue(t.home.Has(HomeCatalog.Restoration));
            Assert.AreEqual(1000 - HomeService.DiscountedCost(180), t.wallet.Money);
            var lib = SalvageLibrary.Default(Cat); var ok = new HashSet<string> { "timber" };
            foreach (var p in lib.All) foreach (var c in p.Composition) ok.Add(c.material);
            foreach (var id in HomeMaterials.Ids) foreach (var (m, _) in HomeMaterials.RecipeOf(id)) Assert.IsTrue(ok.Contains(m), id + " pide " + m);
        }

        [Test]
        public void TableCard_ShowsTheMaterialsOption()
        {
            var t = Home(1000, 4, ("timber", 12), ("nails", 12), ("sheet_metal", 4));
            var model = new TableModel(new PlayerProgress(), new BackpackService(new PlayerProgress(), t.wallet), t.home, new UpgradeService(DefaultUpgrades.Create()), t.wallet) { HomeMaterials = t.mats };
            var cards = model.Cards(TablePage.Home); TableCard cabin = null; foreach (var c in cards) if (c.Id == "stage1") cabin = c;
            Assert.IsNotNull(cabin); StringAssert.Contains("Con materiales", cabin.AltLabel); Assert.IsTrue(cabin.AltCanAct); StringAssert.Contains("Madera", cabin.AltDetail);
        }

        [Test]
        public void WoodTaken_SurvivesSaveAndLoad_AndOldSavesLoadEmpty()
        {
            var l = new TestLookup(); var wood = new WoodSupply(); wood.Gather("log:5:5", 7, Stash());
            SaveBundle B(WoodSupply ws) => new SaveBundle
            {
                Wallet = new Wallet(0), Backpack = new HuesoOxido.Inventory.InventoryModel("m", 8f, l), Trunk = new HuesoOxido.Inventory.InventoryModel("b", 40f, l),
                Upgrades = new UpgradeService(DefaultUpgrades.Create()), Permits = new PermitService(new[] { PermitService.ForestRuins }), Collection = new CollectionLog(),
                Energy = new HuesoOxido.Survival.EnergyModel(100f), Clock = new HuesoOxido.Survival.GameClock(17f, 1), Weather = new HuesoOxido.Survival.WeatherModel(7),
                Fuel = new FuelTank(40f), Quests = new QuestManager(), Wood = ws,
            };
            var d = new SaveData(); GameSaveCodec.Capture(d, B(wood));
            var w2 = new WoodSupply(); GameSaveCodec.Restore(SaveMigrator.Migrate(d), B(w2)); Assert.IsFalse(w2.Available("log:5:5", 8));
            var w3 = new WoodSupply(); w3.Restore(new[] { ("x", 1) }); GameSaveCodec.Restore(SaveMigrator.Migrate(new SaveData()), B(w3)); Assert.IsTrue(w3.Available("x", 1));
        }
    }
}

namespace HuesoOxido.Tests
{
    public sealed class LoadWithMaterialsTests
    {
        [Test]
        public void MaterialsCarriedAddToTheLoad_ButCampStockDoesNot()
        {
            var cat = MaterialCatalog.Default(); var inv = new HuesoOxido.Inventory.InventoryModel("m", 8f, new TestLookup());
            var mats = new MaterialStash("p", cat, 6f); var camp = new MaterialStash("c", cat);
            var load = new LoadWithMaterials(inv, mats);
            Assert.AreEqual(0f, load.LoadFraction, 1e-5f);
            mats.Add("timber", Grade.Normal, 5);                       // 5 x 0.6 = 3 kg de 14 kg totales
            Assert.AreEqual(3f / 14f, load.LoadFraction, 1e-4f);
            camp.Add("timber", Grade.Normal, 20); Assert.AreEqual(3f / 14f, load.LoadFraction, 1e-4f);
        }
    }
}

namespace HuesoOxido.Tests
{
    public sealed class ClueStoreTests
    {
        static HuesoOxido.Core.Clue C(HuesoOxido.Core.ClueKind k, string t, HuesoOxido.Core.ClueTone tone = HuesoOxido.Core.ClueTone.Neutral) => new HuesoOxido.Core.Clue { Kind = k, Text = t, Tone = tone };

        [Test]
        public void CleaningAgain_NeverLosesClues_AndSurvivesRoundTrip()
        {
            var s = new HuesoOxido.Discovery.ClueStore();
            s.Set("u1", new[] { C(HuesoOxido.Core.ClueKind.Patina, "Pátina pareja") });
            s.Set("u1", new[] { C(HuesoOxido.Core.ClueKind.Wear, "Desgaste de uso", HuesoOxido.Core.ClueTone.Suspicious) });
            s.Set("u1", new HuesoOxido.Core.Clue[0]);
            Assert.AreEqual(2, s.Get("u1").Count);
            var s2 = new HuesoOxido.Discovery.ClueStore(); s2.Restore(s.Snapshot());
            Assert.AreEqual(2, s2.Get("u1").Count); Assert.AreEqual(0, s2.Get("zz").Count);
        }

        [Test]
        public void CorruptRows_AreDropped_AndLongTextIsTrimmed()
        {
            var s = new HuesoOxido.Discovery.ClueStore();
            s.Restore(new[] { ("", 0, 0, "x"), ("u", 99, 0, "x"), ("u", 0, 77, "x"), ("u", 0, 0, ""), ("u", 1, 0, new string('a', 1000)) });
            var l = s.Get("u"); Assert.AreEqual(1, l.Count); Assert.AreEqual(HuesoOxido.Discovery.ClueStore.MaxText, l[0].Text.Length);
        }

        [Test]
        public void ThroughTheRealCodec_AndOldSavesLoadEmpty()
        {
            var l = new TestLookup(); var a = new HuesoOxido.Discovery.ClueStore(); a.Set("u1", new[] { C(HuesoOxido.Core.ClueKind.Maker, "Marca de herrero") });
            SaveBundle B(HuesoOxido.Discovery.ClueStore cs) => new SaveBundle
            {
                Wallet = new Wallet(0), Backpack = new HuesoOxido.Inventory.InventoryModel("m", 8f, l), Trunk = new HuesoOxido.Inventory.InventoryModel("b", 40f, l),
                Upgrades = new UpgradeService(DefaultUpgrades.Create()), Permits = new PermitService(new[] { PermitService.ForestRuins }), Collection = new CollectionLog(),
                Energy = new HuesoOxido.Survival.EnergyModel(100f), Clock = new HuesoOxido.Survival.GameClock(17f, 1), Weather = new HuesoOxido.Survival.WeatherModel(7),
                Fuel = new FuelTank(40f), Quests = new QuestManager(), Clues = cs,
            };
            var d = new SaveData(); GameSaveCodec.Capture(d, B(a));
            var b = new HuesoOxido.Discovery.ClueStore(); GameSaveCodec.Restore(SaveMigrator.Migrate(d), B(b)); Assert.AreEqual("Marca de herrero", b.Get("u1")[0].Text);
            GameSaveCodec.Restore(SaveMigrator.Migrate(new SaveData()), B(b)); Assert.AreEqual(0, b.Get("u1").Count);
        }
    }
}
