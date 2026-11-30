using System.Linq;
using HuesoOxido.Core;
using HuesoOxido.Economy;
using HuesoOxido.Inventory;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class ProgressAndBackpackTests
    {
        // ---------- Nivel ----------
        [Test]
        public void Level_StartsAtOne_AndFollowsTheXpThresholds()
        {
            var p = new PlayerProgress();
            Assert.AreEqual(1, p.ReachedLevel);
            p.Add(59); Assert.AreEqual(1, p.ReachedLevel);
            p.Add(1); Assert.AreEqual(2, p.ReachedLevel);
            Assert.AreEqual(PlayerProgress.XpForLevel(2), p.Xp);
            p.Add(100000); Assert.AreEqual(PlayerProgress.MaxLevel, p.ReachedLevel);
            Assert.AreEqual(1f, p.Progress01);
            Assert.AreEqual(0, p.XpToNext);
        }

        [Test]
        public void Thresholds_AreIncreasing_AndLevelForIsConsistent()
        {
            for (int l = 2; l <= PlayerProgress.MaxLevel; l++)
            {
                Assert.Greater(PlayerProgress.XpForLevel(l), PlayerProgress.XpForLevel(l - 1));
                Assert.AreEqual(l, PlayerProgress.LevelFor(PlayerProgress.XpForLevel(l)));
                Assert.AreEqual(l - 1, PlayerProgress.LevelFor(PlayerProgress.XpForLevel(l) - 1));
            }
        }

        [Test]
        public void Add_ReportsEveryLevelGained_AndIgnoresNonPositive()
        {
            var p = new PlayerProgress(); var got = new System.Collections.Generic.List<int>();
            p.LevelReached += l => got.Add(l);
            Assert.AreEqual(0, p.Add(0)); Assert.AreEqual(0, p.Add(-5));
            Assert.AreEqual(3, p.Add(PlayerProgress.XpForLevel(4)));
            CollectionAssert.AreEqual(new[] { 2, 3, 4 }, got);
        }

        [Test]
        public void Progress01_IsTheFractionInsideTheCurrentLevel()
        {
            var p = new PlayerProgress();
            Assert.AreEqual(0f, p.Progress01, 1e-5f);
            p.Add(30); Assert.AreEqual(0.5f, p.Progress01, 1e-4f);
            Assert.AreEqual(30, p.XpToNext);
        }

        [Test]
        public void Restore_DoesNotAnnounceLevelUps()
        {
            var p = new PlayerProgress(); int calls = 0; p.LevelReached += _ => calls++; p.LevelUp += _ => calls++;
            p.Restore(1000);
            Assert.AreEqual(0, calls);
            Assert.AreEqual(PlayerProgress.LevelFor(1000), p.ReachedLevel);
            Assert.AreEqual(PlayerProgress.LevelFor(1000), p.Level);          // sin nivel guardado se reclama todo lo alcanzado
            p.Restore(-4); Assert.AreEqual(0, p.Xp);
        }

        [Test]
        public void XpRewards_GrowWithRarity_FirstTimeAndRelicPayMore()
        {
            int last = 0;
            foreach (Rarity r in System.Enum.GetValues(typeof(Rarity)))
            {
                int x = PlayerProgress.XpForFind(r, false, false);
                Assert.Greater(x, last); last = x;
                Assert.Greater(PlayerProgress.XpForFind(r, true, false), x);
            }
            Assert.AreEqual(PlayerProgress.XpForFind(Rarity.Rare, false, false) + 120, PlayerProgress.XpForFind(Rarity.Rare, false, true));
            Assert.AreEqual(12, PlayerProgress.XpForSale(125));
            Assert.AreEqual(0, PlayerProgress.XpForSale(-5));
        }

        [Test]
        public void Estimate_FromAnOldCollectionKeepsTheLevelAboveOne()
        {
            Assert.AreEqual(0, PlayerProgress.EstimateFromCollection(null));
            int xp = PlayerProgress.EstimateFromCollection(new[] { 4, 3, 2, 1, 0 });
            Assert.Greater(PlayerProgress.LevelFor(xp), 1);
        }

        [Test]
        public void Level_IsClaimedAtHome_NotJustReachedInTheField()
        {
            var p = new PlayerProgress(); var up = new System.Collections.Generic.List<int>();
            p.LevelUp += l => up.Add(l);
            p.Add(PlayerProgress.XpForLevel(3));
            Assert.AreEqual(3, p.ReachedLevel);
            Assert.AreEqual(1, p.Level);                                       // todavia no subio: tiene que ir a la mesa
            Assert.AreEqual(2, p.PendingLevels);
            Assert.IsTrue(p.ClaimLevel()); Assert.AreEqual(2, p.Level);
            Assert.IsTrue(p.ClaimLevel()); Assert.AreEqual(3, p.Level);
            Assert.IsFalse(p.ClaimLevel());                                    // nada pendiente
            CollectionAssert.AreEqual(new[] { 2, 3 }, up);
            Assert.AreEqual(0, p.PendingLevels);
        }

        [Test]
        public void Restore_KeepsTheClaimedLevelSeparateFromTheXp()
        {
            var p = new PlayerProgress();
            p.Restore(PlayerProgress.XpForLevel(5), 3);
            Assert.AreEqual(5, p.ReachedLevel); Assert.AreEqual(3, p.Level); Assert.AreEqual(2, p.PendingLevels);
            p.Restore(PlayerProgress.XpForLevel(2), 9);                         // un nivel guardado imposible se acota
            Assert.AreEqual(2, p.Level);
        }

        // ---------- Mochilas ----------
        static (BackpackService b, PlayerProgress p, Wallet w) Make(int money, int xp = 0)
        {
            var p = new PlayerProgress(); p.Restore(xp); var w = new Wallet(money);        // sin nivel guardado: todo lo alcanzado esta reclamado
            return (new BackpackService(p, w), p, w);
        }

        [Test]
        public void Catalog_GrowsInCapacitySlotsCostAndLevel()
        {
            var all = Backpacks.All;
            Assert.AreEqual(5, all.Count);
            for (int i = 1; i < all.Count; i++)
            {
                Assert.Greater(all[i].CapacityKg, all[i - 1].CapacityKg);
                Assert.Greater(all[i].Slots, all[i - 1].Slots);
                Assert.Greater(all[i].Cost, all[i - 1].Cost);
                Assert.Greater(all[i].MinLevel, all[i - 1].MinLevel);
            }
            Assert.AreEqual(8f, all[0].CapacityKg);       // la de partida es la capacidad base de siempre
            Assert.AreEqual(0, all[0].Cost);
        }

        [Test]
        public void Start_OwnsTheFirstBackpack_AndNextIsLockedByLevelThenMoney()
        {
            var (b, p, w) = Make(1000);
            Assert.AreEqual(0, b.Tier);
            Assert.AreEqual(8f, b.CapacityKg); Assert.AreEqual(12, b.Slots);
            Assert.AreEqual(BackpackState.NeedsLevel, b.StateOf(1));
            Assert.IsFalse(b.BuyNext());
            Assert.AreEqual(1000, w.Money);
            p.Restore(PlayerProgress.XpForLevel(2));
            Assert.AreEqual(BackpackState.Available, b.StateOf(1));
            p.Restore(PlayerProgress.XpForLevel(2), 1);                       // alcanzo el nivel 2 pero no lo reclamo: sigue bloqueada
            Assert.AreEqual(BackpackState.NeedsLevel, b.StateOf(1));
            p.Restore(PlayerProgress.XpForLevel(2));
            w.TrySpend(900);
            Assert.AreEqual(BackpackState.NeedsMoney, b.StateOf(1));
        }

        [Test]
        public void BuyNext_SpendsMoneyAndRaisesCapacityAndSlots_OneAtATime()
        {
            var (b, p, w) = Make(5000, PlayerProgress.XpForLevel(10));
            Assert.IsTrue(b.BuyNext());
            Assert.AreEqual(1, b.Tier); Assert.AreEqual(14f, b.CapacityKg); Assert.AreEqual(18, b.Slots);
            Assert.AreEqual(4850, w.Money);
            Assert.AreEqual(BackpackState.Later, b.StateOf(3));
            for (int i = 0; i < 10; i++) b.BuyNext();
            Assert.AreEqual(Backpacks.MaxTier, b.Tier);
            Assert.IsNull(b.Next);
            Assert.IsFalse(b.BuyNext());
        }

        [Test]
        public void LegacyBonus_AddsToCapacityOnly_AndRowsListEveryTier()
        {
            var (b, _, _) = Make(0);
            b.SetLegacyBonus(8f);
            Assert.AreEqual(16f, b.CapacityKg, 1e-4f);
            Assert.AreEqual(12, b.Slots);
            Assert.AreEqual(5, b.Rows().Count);
            Assert.AreEqual(BackpackState.Owned, b.Rows()[0].State);
            b.Restore(99); Assert.AreEqual(Backpacks.MaxTier, b.Tier);
            b.Restore(-3); Assert.AreEqual(0, b.Tier);
        }

        // ---------- Ranuras del inventario ----------
        sealed class Lookup : IItemLookup
        {
            public bool TryGet(string id, out IItemInfo info) { info = DefaultItems.Specs().FirstOrDefault(s => s.Id == id); return info != null; }
        }

        static ItemInstance Item(string id, string uid) => new ItemInstance(uid, id, 0.5f);

        [Test]
        public void Slots_LimitHowManyItemsFit_EvenIfWeightAllows()
        {
            var inv = new InventoryModel("Mochila", 100f, new Lookup());
            inv.SetMaxSlots(3);
            Assert.IsTrue(inv.TryAdd(Item("flint_arrowhead", "a")));
            Assert.IsTrue(inv.TryAdd(Item("flint_arrowhead", "b")));
            Assert.IsTrue(inv.TryAdd(Item("flint_arrowhead", "c")));
            Assert.IsFalse(inv.CanAdd(Item("flint_arrowhead", "d")));
            Assert.IsFalse(inv.TryAdd(Item("flint_arrowhead", "d")));
            Assert.AreEqual(0, inv.FreeSlots);
        }

        [Test]
        public void Slots_Default_IsUnlimited_AndShrinkingBelowTheCountOnlyBlocksNewItems()
        {
            var inv = new InventoryModel("Baul", 100f, new Lookup());
            for (int i = 0; i < 20; i++) Assert.IsTrue(inv.TryAdd(Item("flint_arrowhead", "u" + i)));
            inv.SetMaxSlots(5);
            Assert.AreEqual(20, inv.Items.Count);
            Assert.IsFalse(inv.CanAdd(Item("flint_arrowhead", "z")));
        }

        [Test]
        public void Reorder_MovesAnItemToAnotherPosition_KeepingTheRest()
        {
            var inv = new InventoryModel("Mochila", 100f, new Lookup());
            foreach (var id in new[] { "a", "b", "c", "d" }) inv.TryAdd(Item("flint_arrowhead", id));
            Assert.IsTrue(inv.MoveToIndex("a", 2));
            CollectionAssert.AreEqual(new[] { "b", "c", "a", "d" }, inv.Items.Select(i => i.Uid).ToArray());
            Assert.IsTrue(inv.MoveToIndex("d", 0));
            CollectionAssert.AreEqual(new[] { "d", "b", "c", "a" }, inv.Items.Select(i => i.Uid).ToArray());
            Assert.IsTrue(inv.MoveToIndex("b", 99));                                  // mas alla del final = al final
            CollectionAssert.AreEqual(new[] { "d", "c", "a", "b" }, inv.Items.Select(i => i.Uid).ToArray());
            Assert.IsFalse(inv.MoveToIndex("zzz", 0));
        }

        [Test]
        public void Swap_ExchangesTwoItems()
        {
            var inv = new InventoryModel("Mochila", 100f, new Lookup());
            foreach (var id in new[] { "a", "b", "c" }) inv.TryAdd(Item("flint_arrowhead", id));
            Assert.IsTrue(inv.Swap("a", "c"));
            CollectionAssert.AreEqual(new[] { "c", "b", "a" }, inv.Items.Select(i => i.Uid).ToArray());
            Assert.IsFalse(inv.Swap("a", "nada"));
        }
    }
}
