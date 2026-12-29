using System.Linq;
using HuesoOxido.Core;
using HuesoOxido.Discovery;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class LeadsTests
    {
        static readonly LeadCatalog Cat = LeadCatalog.Default();

        [Test]
        public void Catalog_IsConsistent_AllReferencesExist_NoCycles()
        {
            foreach (var l in Cat.Leads)
            {
                if (l.RequiresLead != null) Assert.IsTrue(Cat.TryGet(l.RequiresLead, out _), l.Id);
                if (l.RequiresZone != null) Assert.IsTrue(Cat.TryZone(l.RequiresZone, out _), l.Id);
                if (l.UnlocksZone != null) Assert.IsTrue(Cat.TryZone(l.UnlocksZone, out _), l.Id);
                foreach (var n in l.UnlocksLeads) Assert.IsTrue(Cat.TryGet(n, out _), l.Id + "->" + n);
                Assert.GreaterOrEqual(l.InvestigationDays, 1);
            }
            // la cadena avanza: ninguna pista se desbloquea a si misma ni hay ciclos
            foreach (var l in Cat.Leads) { var seen = new System.Collections.Generic.HashSet<string>(); var cur = l; while (cur.RequiresLead != null) { Assert.IsTrue(seen.Add(cur.Id)); Cat.TryGet(cur.RequiresLead, out cur); } }
        }

        [Test]
        public void ResearchInscription_FeedsTheLeadBook_AndLeadIdsMatchTheHistoricalCatalog()
        {
            var hist = HistoricalCatalog.Default(); var log = new ResearchLog(hist); var book = new LeadBook(Cat);
            log.LeadUnlocked += id => book.Unlock(id);
            foreach (var p in hist.All.Where(p => p.LeadId != null)) Assert.IsTrue(Cat.TryGet(p.LeadId, out _), p.LeadId);
            var key = new ItemInstance("k", "medieval_key", 0.5f); log.MarkCleaned(key, 1f); log.ReadInscription(key, out _);
            Assert.AreEqual(LeadState.Unlocked, book.StateOf("lead_smith_av"));
        }

        [Test]
        public void ChainAcrossExpeditions_UnlocksZonesStepByStep()
        {
            var b = new LeadBook(Cat); string opened = null; b.ZoneOpened += z => opened = z;
            Assert.IsFalse(b.StartInvestigation("lead_smith_av", 1).Ok, "no se conoce aun");
            b.Unlock("lead_smith_av");
            Assert.IsTrue(b.StartInvestigation("lead_smith_av", 1).Ok);
            Assert.IsFalse(b.StartInvestigation("lead_smith_av", 1).Ok, "ya en marcha");
            Assert.AreEqual(0, b.Advance(1).Count, "falta tiempo");
            var done = b.Advance(2); Assert.AreEqual(1, done.Count); Assert.AreEqual("smithy_ruins", done[0].Zone); Assert.AreEqual("smithy_ruins", opened);
            CollectionAssert.Contains(done[0].NewLeads, "lead_smith_hoard");
            Assert.AreEqual(0, b.Advance(5).Count, "no se completa dos veces");
            // la siguiente exige hallazgos en la zona nueva
            var r = b.StartInvestigation("lead_smith_hoard", 3); Assert.IsFalse(r.Ok); StringAssert.Contains("2 hallazgo", r.Reason);
            Assert.IsTrue(b.NoteZoneFind("smithy_ruins", "a")); Assert.IsFalse(b.NoteZoneFind("smithy_ruins", "a")); b.NoteZoneFind("smithy_ruins", "b");
            Assert.IsTrue(b.StartInvestigation("lead_smith_hoard", 3).Ok);
            Assert.AreEqual(1, b.Advance(5).Count); Assert.IsTrue(b.ZoneOpen("smith_cellar"));
        }

        [Test]
        public void ZoneFinds_OnlyCountInOpenZones()
        {
            var b = new LeadBook(Cat); Assert.IsFalse(b.NoteZoneFind("roman_road", "x")); Assert.AreEqual(0, b.ZoneFinds("roman_road"));
        }

        [Test]
        public void OpenZone_GeneratesItsOwnFinds_FromTheSameTableAndSeed()
        {
            var b = new LeadBook(Cat); b.Unlock("lead_roman_road"); b.StartInvestigation("lead_roman_road", 1); b.Advance(2);
            Assert.IsTrue(b.TryZoneContext("roman_road", 0.8f, out var road)); Assert.IsFalse(b.TryZoneContext("roman_fort", 0.8f, out _));
            var t = DiscoveryTables.ForestRuins();
            var open = new DiscoveryContext { TerritoryId = "forest_ruins", Kind = SiteKind.Wilderness, Era = Era.Modern, DepthMeters = 0.4f };
            double Interesting(DiscoveryContext c) { var o = DistributionCheck.Simulate(c, t, 20000, 5); return o.Where(kv => kv.Key >= DiscoveryTier.Interesting).Sum(kv => kv.Value); }
            Assert.Greater(Interesting(road), Interesting(open) + 0.2);
            Assert.AreEqual(DiscoveryGenerator.Roll(road, t, 9, "z1").Entry.ItemId, DiscoveryGenerator.Roll(road, t, 9, "z1").Entry.ItemId);
            for (int i = 0; i < 500; i++) Assert.IsTrue(DiscoveryGenerator.Roll(road, t, 9, "q" + i).Entry.Matches(road));
        }

        [Test]
        public void EveryZone_HasSomethingToFind()
        {
            var t = DiscoveryTables.ForestRuins(); var b = new LeadBook(Cat);
            foreach (var z in Cat.Zones) for (int i = 0; i < 20; i++) Assert.IsNotNull(DiscoveryGenerator.Roll(z.Context(0.8f), t, 1, z.Id + i), z.Id);
        }

        [Test]
        public void Merge_TakesTheFurthestProgress_Commutatively_AndSnapshotRoundTrips()
        {
            var a = new LeadBook(Cat); a.Unlock("lead_roman_road"); a.StartInvestigation("lead_roman_road", 4);
            var b = new LeadBook(Cat); b.Unlock("lead_roman_road"); b.StartInvestigation("lead_roman_road", 2); b.Advance(9); b.NoteZoneFind("roman_road", "u1");
            var ab = new LeadBook(Cat); ab.Merge(a); ab.Merge(b); var ba = new LeadBook(Cat); ba.Merge(b); ba.Merge(a);
            Assert.AreEqual(LeadState.Completed, ab.StateOf("lead_roman_road"));
            CollectionAssert.AreEqual(ab.SnapshotLeads(), ba.SnapshotLeads()); CollectionAssert.AreEqual(ab.SnapshotZones(), ba.SnapshotZones());
            var c = new LeadBook(Cat); c.Restore(ab.SnapshotLeads(), ab.SnapshotZones(), ab.SnapshotZoneFinds());
            Assert.IsTrue(c.ZoneOpen("roman_road")); Assert.AreEqual(1, c.ZoneFinds("roman_road"));
            var bad = new LeadBook(Cat); bad.Restore(new[] { ("nope", 2, 0), ("lead_roman_road", 9, 0) }, new[] { "ghost" }, new[] { ("ghost", "u") });
            Assert.AreEqual(LeadState.Unknown, bad.StateOf("lead_roman_road")); Assert.IsFalse(bad.ZoneOpen("ghost"));
        }
    }
}
