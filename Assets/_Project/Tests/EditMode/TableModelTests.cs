using System.Linq;
using HuesoOxido.Core;
using HuesoOxido.Economy;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class TableModelTests
    {
        static (TableModel t, PlayerProgress p, Wallet w, HomeService h, BackpackService b) Make(int money, int xpLevel = 1, int claimed = 0)
        {
            var p = new PlayerProgress(); p.Restore(PlayerProgress.XpForLevel(xpLevel), claimed);
            var w = new Wallet(money); var h = new HomeService(p, w); var b = new BackpackService(p, w);
            return (new TableModel(p, b, h, new UpgradeService(DefaultUpgrades.Create()), w), p, w, h, b);
        }

        [Test]
        public void Level_ReadyCardClaimsThroughThatLevel()
        {
            var (t, p, _, _, _) = Make(0, 4, 1);                 // alcanzo el 4, tiene el 1
            var cards = t.Cards(TablePage.Level);
            var l2 = cards.First(c => c.Id == "lvl2"); var l4 = cards.First(c => c.Id == "lvl4"); var l7 = cards.First(c => c.Id == "lvl7");
            Assert.AreEqual(CardState.Available, l2.State); Assert.IsTrue(l2.CanAct);
            Assert.AreEqual(CardState.Locked, l7.State); Assert.IsFalse(l7.CanAct);
            Assert.IsTrue(l4.Act());
            Assert.AreEqual(4, p.Level);
            Assert.AreEqual(CardState.Owned, t.Cards(TablePage.Level).First(c => c.Id == "lvl4").State);
            Assert.IsFalse(t.HasAction(TablePage.Level));
        }

        [Test]
        public void Backpacks_CardsShowStateRequirementsAndPreview()
        {
            var (t, _, w, _, b) = Make(1000, 4);
            var cards = t.Cards(TablePage.Backpacks);
            Assert.AreEqual(CardState.Current, cards[0].State);
            var camp = cards[1];
            Assert.AreEqual(CardState.Available, camp.State); Assert.IsTrue(camp.CanAct);
            Assert.IsTrue(camp.Preview.Any(x => x.Contains("14")));
            Assert.IsTrue(camp.Reqs.All(r => r.Met));
            Assert.IsTrue(camp.Act());
            Assert.AreEqual(1, b.Tier); Assert.AreEqual(850, w.Money);
            var cards2 = t.Cards(TablePage.Backpacks);
            Assert.AreEqual(CardState.Current, cards2[1].State); Assert.AreEqual(CardState.Owned, cards2[0].State);
            var tech = cards2.Last();
            Assert.AreEqual(CardState.Locked, tech.State); Assert.IsTrue(tech.Reqs.Any(r => !r.Met));
        }

        [Test]
        public void Home_CardsGateByLevelStageAndMoney()
        {
            var (t, _, _, h, _) = Make(2000, 3);
            var cards = t.Cards(TablePage.Home);
            Assert.AreEqual(CardState.Current, cards.First(c => c.Id == "stage0").State);
            Assert.AreEqual(CardState.Locked, cards.First(c => c.Id == "stage1").State);        // pide nivel 4
            var rest = cards.First(c => c.Id == HomeCatalog.Restoration);
            Assert.IsTrue(rest.CanAct); Assert.IsTrue(rest.Act()); Assert.IsTrue(h.Has(HomeCatalog.Restoration));
            var vit = cards.First(c => c.Id == HomeCatalog.Showcase);
            Assert.IsFalse(vit.CanAct); Assert.IsTrue(vit.Reqs.Any(r => !r.Met));
        }

        [Test]
        public void Upgrades_ListOnlyPersonalOnesAndBuy()
        {
            var (t, _, w, _, _) = Make(500, 1);
            var cards = t.Cards(TablePage.Upgrades);
            Assert.IsNotEmpty(cards);
            CollectionAssert.DoesNotContain(cards.Select(c => c.Id), "engine");
            var first = cards.First(c => c.CanAct);
            int before = w.Money; Assert.IsTrue(first.Act()); Assert.Less(w.Money, before);
        }

        [Test]
        public void Cards_AlwaysHaveNameIconAndButtonLabel()
        {
            var (t, _, _, _, _) = Make(0, 1);
            foreach (TablePage p in System.Enum.GetValues(typeof(TablePage)))
                foreach (var c in t.Cards(p)) { Assert.IsNotEmpty(c.Name); Assert.IsNotEmpty(c.Icon); Assert.IsNotEmpty(c.ButtonLabel); Assert.IsNotNull(c.Act); }
        }
    }
}
