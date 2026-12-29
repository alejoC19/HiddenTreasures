using System.Linq;
using HuesoOxido.Core;
using HuesoOxido.Discovery;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class ResearchTests
    {
        static readonly HistoricalCatalog Cat = HistoricalCatalog.Default();
        static ItemInstance Key(float cond = 0.4f) => new ItemInstance("k1", "medieval_key", cond);

        [Test]
        public void Steps_MustFollowTheOrder_AndAreIdempotent()
        {
            var log = new ResearchLog(Cat); var k = Key();
            Assert.AreEqual(ResearchResult.NotReady, log.MarkIdentified(k));
            Assert.AreEqual(ResearchResult.NotReady, log.MarkCleaned(k, 0.3f));
            Assert.AreEqual(ResearchResult.Done, log.MarkCleaned(k, 0.9f)); Assert.AreEqual(ResearchResult.AlreadyDone, log.MarkCleaned(k, 0.9f));
            Assert.AreEqual(ResearchResult.Done, log.MarkIdentified(k)); Assert.AreEqual(ResearchResult.AlreadyDone, log.MarkIdentified(k));
            Assert.AreEqual(ResearchStage.Identified, log.StageOf("k1"));
        }

        [Test]
        public void ReadingAnInscription_NeedsCleaning_AndUnlocksTheLeadOnce()
        {
            var log = new ResearchLog(Cat); var k = Key(); int leads = 0; string lead = null;
            log.LeadUnlocked += l => { leads++; lead = l; };
            Assert.AreEqual(ResearchResult.NotReady, log.ReadInscription(k, out _));
            log.MarkCleaned(k, 1f);
            Assert.AreEqual(ResearchResult.Done, log.ReadInscription(k, out var txt)); StringAssert.Contains("herrero", txt);
            Assert.AreEqual(ResearchResult.AlreadyDone, log.ReadInscription(k, out _));
            Assert.AreEqual(1, leads); Assert.AreEqual("lead_smith_av", lead);
            Assert.AreEqual(ResearchResult.Unknown, log.ReadInscription(new ItemInstance("n", "iron_nail", 1f), out _));
        }

        [Test]
        public void Research_OfValuablePieces_NeedsAnInscriptionOrAComparison()
        {
            var log = new ResearchLog(Cat); var k = Key(); log.MarkCleaned(k, 1f); log.MarkIdentified(k);
            Assert.AreEqual(ResearchResult.NotReady, log.Research(k));
            Assert.AreEqual(ResearchResult.NotReady, log.Compare(k, 0), "sin referencias no hay con que comparar");
            Assert.AreEqual(ResearchResult.Done, log.Compare(k, 2));
            Assert.AreEqual(ResearchResult.Done, log.Research(k)); Assert.AreEqual(ResearchResult.AlreadyDone, log.Research(k));
            // una pieza de poco valor historico se investiga directamente
            var n = new ItemInstance("n", "iron_nail", 1f); log.MarkCleaned(n, 1f); log.MarkIdentified(n);
            Assert.AreEqual(ResearchResult.Done, log.Research(n));
        }

        [Test]
        public void Comparison_ImprovesAppraisalConfidence_ThroughTheExistingReferenceBonus()
        {
            var clues = new[] { new Clue { Kind = ClueKind.Patina, Tone = ClueTone.Consistent, Text = "p" }, new Clue { Kind = ClueKind.Wear, Tone = ClueTone.Neutral, Text = "w" } };
            float without = Appraisal.From(clues, ResearchLog.ReferenceBonus(0)).Confidence, with = Appraisal.From(clues, ResearchLog.ReferenceBonus(4)).Confidence;
            Assert.Greater(with, without); Assert.LessOrEqual(ResearchLog.ReferenceBonus(99), 0.25f);
        }

        [Test]
        public void Restoration_IsLimitedByMissingFragments()
        {
            var log = new ResearchLog(Cat);
            var full = new ItemInstance("v1", "relic_ceramic_vessel", 0.3f); var part = new ItemInstance("v2", "relic_ceramic_vessel", 0.3f);
            foreach (var i in new[] { full, part }) { log.MarkCleaned(i, 1f); log.MarkIdentified(i); }
            var f1 = new FragmentSet(4); for (int i = 0; i < 4; i++) f1.Add(i); var f2 = new FragmentSet(4); f2.Add(0);
            Assert.AreEqual(ResearchResult.Done, log.Restore(full, f1, 1f)); Assert.AreEqual(ResearchResult.Done, log.Restore(part, f2, 1f));
            Assert.Greater(full.Condition, part.Condition); Assert.LessOrEqual(part.Condition, f2.MaxRestoredCondition + 1e-4f);
            Assert.AreEqual(ResearchResult.AlreadyDone, log.Restore(full, f1, 1f));
            Assert.AreEqual(ResearchResult.NotReady, log.Restore(new ItemInstance("z", "iron_nail", 0.2f), null, 1f));
        }

        [Test]
        public void HistoricalValue_IsIndependentOfMarketValue_AndGrowsWithResearch()
        {
            var log = new ResearchLog(Cat);
            // un clavo vale casi nada en el mercado y poco en historia; una fibula, al reves en historia
            var nail = new ItemInstance("n", "iron_nail", 1f); var fib = new ItemInstance("f", "bronze_fibula", 0.5f);
            Assert.Less(log.HistoricalValue(nail, true), log.HistoricalValue(fib, true));
            float before = log.HistoricalValue(fib, true);
            log.MarkCleaned(fib, 1f); log.MarkIdentified(fib); log.Compare(fib, 3); log.Research(fib);
            Assert.Greater(log.HistoricalValue(fib, true), before);
            Assert.AreEqual(0f, log.HistoricalValue(fib, false), "una falsificacion no tiene valor historico");
            var half = new FragmentSet(2); half.Add(0);
            Assert.Less(log.HistoricalValue(fib, true, half), log.HistoricalValue(fib, true));
        }

        [Test]
        public void ModernLitter_IsHistoricallyMinorButCollectable()
        {
            Cat.TryGet("junk_tin_can", out var can); Assert.Less(can.HistoricalValue, 10); Assert.AreEqual("modern_litter", can.CollectionSet);
            Assert.IsTrue(Cat.All.All(p => p.HistoricalValue >= 0 && p.HistoricalValue <= 100));
        }

        [Test]
        public void SnapshotRestore_RoundTrips_AndDropsInvalidRows()
        {
            var a = new ResearchLog(Cat); var k = Key(); a.MarkCleaned(k, 1f); a.MarkIdentified(k); a.ReadInscription(k, out _);
            var b = new ResearchLog(Cat); b.Restore(a.Snapshot());
            Assert.AreEqual(ResearchStage.Identified, b.StageOf("k1")); Assert.IsTrue(b.Get("k1").InscriptionRead);
            var c = new ResearchLog(Cat); c.Restore(new[] { ("", "x", 1, false, false, -1f), ("u", "x", 9, false, false, -1f), ("ok", "x", 2, false, false, -1f) });
            Assert.AreEqual(ResearchStage.Identified, c.StageOf("ok")); Assert.AreEqual(ResearchStage.Found, c.StageOf("u"));
        }

        [Test]
        public void CatalogItems_AreKnownToTheGame()
        {
            var known = DefaultItems.Specs().Select(s => s.Id).Concat(JunkItems.Specs().Select(s => s.Id)).ToHashSet();
            foreach (var p in Cat.All) Assert.IsTrue(known.Contains(p.ItemId), p.ItemId);
        }
    }
}
