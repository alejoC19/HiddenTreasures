using System.Linq;
using HuesoOxido.Core;
using HuesoOxido.Economy;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class HomeTests
    {
        static (HomeService h, PlayerProgress p, Wallet w) Make(int money, int level = 1)
        {
            var p = new PlayerProgress(); p.Restore(PlayerProgress.XpForLevel(level)); var w = new Wallet(money);
            return (new HomeService(p, w), p, w);
        }

        [Test]
        public void StartsAsAnOldCaravan_WithNoFeatures()
        {
            var (h, _, _) = Make(0);
            Assert.AreEqual(0, h.Stage);
            Assert.AreEqual("Casilla rodante", h.CurrentStage.Name);
            Assert.IsFalse(h.Has(HomeCatalog.Restoration)); Assert.IsFalse(h.Has(HomeCatalog.Showcase));
            Assert.AreEqual(HomeState.Owned, h.StageState(0));
        }

        [Test]
        public void Catalog_StagesAndFeaturesAreConsistent()
        {
            var st = HomeCatalog.Stages;
            for (int i = 1; i < st.Count; i++) { Assert.Greater(st[i].Cost, st[i - 1].Cost); Assert.Greater(st[i].MinLevel, st[i - 1].MinLevel); }
            foreach (var s in st) Assert.IsNotEmpty(s.Asset);
            foreach (var f in HomeCatalog.Features) { Assert.GreaterOrEqual(f.MinStage, 0); Assert.Less(f.MinStage, st.Count); Assert.Greater(f.Cost, 0); }
            Assert.AreEqual(HomeCatalog.Features.Count, HomeCatalog.Features.Select(f => f.Id).Distinct().Count());
        }

        [Test]
        public void Stage_NeedsLevelThenMoney_AndIsBoughtInOrder()
        {
            var (h, p, w) = Make(5000, 1);
            Assert.AreEqual(HomeState.NeedsLevel, h.StageState(1));
            Assert.IsFalse(h.BuyNextStage());
            p.Restore(PlayerProgress.XpForLevel(4));
            Assert.AreEqual(HomeState.Available, h.StageState(1));
            Assert.AreEqual(HomeState.Later, h.StageState(2));
            Assert.IsTrue(h.BuyNextStage());
            Assert.AreEqual(1, h.Stage); Assert.AreEqual(4100, w.Money);
            Assert.AreEqual(HomeState.NeedsLevel, h.StageState(2));
            p.Restore(PlayerProgress.XpForLevel(8));
            Assert.IsTrue(h.BuyNextStage());
            Assert.IsNull(h.NextStage); Assert.IsFalse(h.BuyNextStage());
        }

        [Test]
        public void Stage_NeedsTheClaimedLevel_NotJustTheXp()
        {
            var p = new PlayerProgress(); p.Restore(PlayerProgress.XpForLevel(4), 2);
            var h = new HomeService(p, new Wallet(5000));
            Assert.AreEqual(HomeState.NeedsLevel, h.StageState(1));
            p.ClaimLevel(); p.ClaimLevel();                                    // va a la mesa y sube al nivel 4
            Assert.AreEqual(HomeState.Available, h.StageState(1));
        }

        [Test]
        public void Features_RespectLevelStageAndMoney()
        {
            var (h, p, w) = Make(1500, 1);
            Assert.AreEqual(HomeState.NeedsLevel, h.FeatureState(HomeCatalog.Restoration));
            p.Restore(PlayerProgress.XpForLevel(3));
            Assert.AreEqual(HomeState.Available, h.FeatureState(HomeCatalog.Restoration));
            Assert.AreEqual(HomeState.NeedsStage, h.FeatureState(HomeCatalog.Showcase));      // la vitrina pide la cabaña
            Assert.IsTrue(h.BuyFeature(HomeCatalog.Restoration));
            Assert.IsTrue(h.Has(HomeCatalog.Restoration)); Assert.AreEqual(1320, w.Money);
            Assert.IsFalse(h.BuyFeature(HomeCatalog.Restoration));                              // ya la tiene
            Assert.IsFalse(h.BuyFeature("nada"));
            p.Restore(PlayerProgress.XpForLevel(4));
            Assert.IsTrue(h.BuyNextStage());
            Assert.IsTrue(h.BuyFeature(HomeCatalog.Showcase));
        }

        [Test]
        public void Restore_KeepsStageAndFeatures_AndIgnoresUnknownOnes()
        {
            var (h, _, _) = Make(0);
            h.Restore(2, new[] { "restauracion", "inventada" });
            Assert.AreEqual(2, h.Stage);
            Assert.IsTrue(h.Has("restauracion")); Assert.IsFalse(h.Has("inventada"));
            CollectionAssert.AreEqual(new[] { "restauracion" }, h.FeaturesSnapshot());
            h.Restore(99, null); Assert.AreEqual(2, h.Stage);
            h.Restore(-4, null); Assert.AreEqual(0, h.Stage);
        }

        [Test]
        public void LevelUnlocks_ListBackpacksStagesAndFeaturesByLevel()
        {
            CollectionAssert.AreEquivalent(new[] { "Mochila de campo", "Mesa de restauración" }, LevelUnlocks.At(2));
            CollectionAssert.Contains(LevelUnlocks.At(4), "Cabaña de madera");
            CollectionAssert.Contains(LevelUnlocks.At(4), "Mochila de explorador");
            Assert.IsEmpty(LevelUnlocks.At(5));
            Assert.AreEqual(2, LevelUnlocks.NextWithUnlocks(1));
            Assert.AreEqual(3, LevelUnlocks.NextWithUnlocks(2));
            Assert.AreEqual(0, LevelUnlocks.NextWithUnlocks(PlayerProgress.MaxLevel));
            for (int l = 1; l <= PlayerProgress.MaxLevel; l++)                  // nada del catalogo queda sin nivel que lo habilite
                Assert.IsNotNull(LevelUnlocks.At(l));
        }

        [Test]
        public void GameStart_IsPoor_ShovelAndPickButNoFlashlightNorCompass()
        {
            var l = Loadout.GameStart();
            Assert.IsTrue(l.Owns("eq_detector_basic")); Assert.IsTrue(l.Owns("eq_shovel")); Assert.IsTrue(l.Owns("eq_pick"));
            Assert.IsTrue(l.IsEquipped("eq_shovel")); Assert.IsFalse(l.IsEquipped("eq_pick"));
            Assert.IsFalse(l.Owns("eq_flashlight")); Assert.IsFalse(l.Owns("eq_compass"));
            Assert.IsFalse(l.Owns("eq_trowel")); Assert.IsFalse(l.Owns("eq_brush"));
        }

        [Test]
        public void Compass_IsSoldAtTheCounter_AndPoorStartCanAffordPermitPlusCompass()
        {
            var l = Loadout.GameStart(); var w = new Wallet(60);
            var shop = new ToolShop(l, new ToolBelt(l), w);
            Assert.IsTrue(shop.Rows().Any(r => r.Id == "eq_compass"));
            Assert.IsTrue(w.TrySpend(PermitService.ForestRuins.Cost));
            Assert.IsTrue(shop.Buy("eq_compass"));
            Assert.IsTrue(l.Owns("eq_compass"));
        }
    }
}
