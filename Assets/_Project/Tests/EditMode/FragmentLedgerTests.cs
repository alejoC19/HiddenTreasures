using System.Collections.Generic;
using HuesoOxido.Discovery;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class FragmentLedgerTests
    {
        [Test]
        public void Unregistered_IsComplete_AndCapIsOne()
        {
            var l = new FragmentLedger(); Assert.AreEqual(1f, l.CapFor("x")); Assert.AreEqual(1f, l.IntegrityFor("x")); Assert.IsFalse(l.IsIncomplete("x"));
        }

        [Test]
        public void MissingPieces_LowerTheCap_AndTheValue()
        {
            var l = new FragmentLedger(); l.Record("u", new[] { true, false, true, false });
            Assert.IsTrue(l.IsIncomplete("u")); Assert.AreEqual(0.35f + 0.65f * 0.5f, l.CapFor("u"), 1e-5f); Assert.AreEqual(0.7f, l.IntegrityFor("u"), 1e-5f);
            l.Record("c", new[] { true, true }); Assert.IsFalse(l.IsIncomplete("c")); Assert.AreEqual(1f, l.CapFor("c"), 1e-5f);
        }

        [Test]
        public void RollFound_AlwaysKeepsTheFirst_CarefulDiggingKeepsAll_RoughLosesSome()
        {
            var rng = new System.Random(4);
            var careful = FragmentLedger.RollFound(5, 0f, rng.NextDouble); foreach (var b in careful) Assert.IsTrue(b);
            int lost = 0; for (int k = 0; k < 50; k++) { var r = FragmentLedger.RollFound(5, 0.9f, rng.NextDouble); Assert.IsTrue(r[0]); foreach (var b in r) if (!b) lost++; }
            Assert.Greater(lost, 50);
        }

        [Test]
        public void SnapshotRoundTrip_AndCorruptRowsDropped()
        {
            var l = new FragmentLedger(); l.Record("u", new[] { true, false, true });
            var l2 = new FragmentLedger(); l2.Restore(l.Snapshot()); Assert.AreEqual(l.CapFor("u"), l2.CapFor("u"), 1e-6f);
            l2.Restore(new List<(string, string)> { ("", "11"), ("a", "1"), ("b", "1x1"), ("c", "000"), ("d", new string('1', 40)), ("e", "101") });
            Assert.IsNull(l2.Get("a")); Assert.IsNull(l2.Get("b")); Assert.IsNull(l2.Get("c")); Assert.IsNull(l2.Get("d")); Assert.IsNotNull(l2.Get("e"));
        }
    }
}

namespace HuesoOxido.Tests
{
    public sealed class FragmentTradeTests
    {
        [Test]
        public void IncompletePiece_RestoresOnlyToItsCap_PaysLessWhenSold_AndCannotRestoreFurther()
        {
            var lookup = new TestLookup().Add("vase", 1f, 400);
            var wallet = new HuesoOxido.Economy.Wallet(1000); var trade = new HuesoOxido.Economy.TradingService(lookup, wallet, new HuesoOxido.Collection.CollectionLog());
            var inv = new HuesoOxido.Inventory.InventoryModel("m", 20f, lookup);
            var ledger = new FragmentLedger(); trade.Fragments = ledger;
            var item = new HuesoOxido.Core.ItemInstance("u1", "vase", 0.4f); inv.TryAdd(item);
            var full = trade.PriceOf(item);
            ledger.Record("u1", new[] { true, false });                                    // 50%: tope 0.675
            Assert.Less(trade.PriceOf(item), full);
            Assert.IsTrue(trade.Restore(inv, "u1")); Assert.AreEqual(0.675f, item.Condition, 1e-4f);
            Assert.AreEqual(-1, trade.RestoreCost(item), "ya no se puede mejorar sin los trozos que faltan");
        }
    }
}
