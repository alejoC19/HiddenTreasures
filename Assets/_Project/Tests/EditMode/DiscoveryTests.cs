using System;
using System.Collections.Generic;
using System.Linq;
using HuesoOxido.Core;
using HuesoOxido.Discovery;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class DiscoveryTests
    {
        static DiscoveryContext Ctx(SiteKind k, Era e, float depth, bool zone = false)
            => new DiscoveryContext { TerritoryId = "forest_ruins", Kind = k, Era = e, DepthMeters = depth, ArchaeologicalZone = zone };

        [Test]
        public void SameSiteAndSeed_AlwaysGivesTheSameResult()
        {
            var t = DiscoveryTables.ForestRuins(); var c = Ctx(SiteKind.Village, Era.Ancient, 0.8f, true);
            for (int i = 0; i < 200; i++)
            {
                var a = DiscoveryGenerator.Roll(c, t, 1337, "s" + i); var b = DiscoveryGenerator.Roll(c, t, 1337, "s" + i);
                Assert.AreEqual(a.Entry.ItemId, b.Entry.ItemId); Assert.AreEqual(a.Count, b.Count);
            }
            Assert.AreNotEqual(DiscoveryGenerator.SeedFor(1, "a"), DiscoveryGenerator.SeedFor(2, "a"));
            Assert.AreNotEqual(DiscoveryGenerator.SeedFor(1, "a"), DiscoveryGenerator.SeedFor(1, "b"));
        }

        [Test]
        public void SimulatedDistribution_MatchesTheConfiguredWeights()
        {
            var t = DiscoveryTables.ForestRuins();
            foreach (var c in new[] { Ctx(SiteKind.Dump, Era.Modern, 0.2f), Ctx(SiteKind.Village, Era.Ancient, 0.8f, true), Ctx(SiteKind.Burial, Era.Ancient, 1.0f, true), Ctx(SiteKind.Wilderness, Era.Prehistoric, 1.0f) })
            {
                var exp = DistributionCheck.Expected(c, t);
                var obs = DistributionCheck.Simulate(c, t, 100000, 4242);
                Assert.Less(DistributionCheck.MaxDeviation(exp, obs), 0.01, "kind=" + c.Kind);       // tolerancia 1 punto con 100 000 sorteos
            }
        }

        [Test]
        public void Probability_DoesNotDependOnPreviousResults_NoHiddenPity()
        {
            // Tras una racha larga de basura, la probabilidad del siguiente sorteo es la misma que sin racha.
            var t = DiscoveryTables.ForestRuins(); var c = Ctx(SiteKind.Burial, Era.Ancient, 1.1f, true);
            int after = 0, total = 0, rarePlus = 0, rarePlusAfter = 0;
            DiscoveryTier prev = DiscoveryTier.Common;
            for (int i = 0; i < 200000; i++)
            {
                var r = DiscoveryGenerator.Roll(c, t, 99, "x" + i);
                bool high = r.Entry.Tier >= DiscoveryTier.Rare;
                rarePlus += high ? 1 : 0; total++;
                if (prev == DiscoveryTier.Junk || prev == DiscoveryTier.Common) { after++; rarePlusAfter += high ? 1 : 0; }
                prev = r.Entry.Tier;
            }
            Assert.AreEqual(rarePlus / (double)total, rarePlusAfter / (double)after, 0.01);
        }

        [Test]
        public void HistoricalConsistency_NoEntryAppearsOutsideItsConditions()
        {
            var t = DiscoveryTables.ForestRuins();
            var kinds = (SiteKind[])Enum.GetValues(typeof(SiteKind)); var eras = (Era[])Enum.GetValues(typeof(Era));
            foreach (var k in kinds) foreach (var e in eras) foreach (var d in new[] { 0.1f, 0.5f, 1.0f }) foreach (var z in new[] { false, true })
            {
                var c = Ctx(k, e, d, z);
                for (int i = 0; i < 60; i++)
                {
                    var r = DiscoveryGenerator.Roll(c, t, 5, "h" + i);
                    if (r == null) continue;
                    Assert.IsTrue(r.Entry.Matches(c), r.Entry.ItemId + " fuera de contexto");
                }
            }
            // Casos concretos: ni denarios romanos en un vertedero moderno ni tesoros legendarios fuera de zona arqueologica
            var modernDump = Ctx(SiteKind.Dump, Era.Modern, 0.3f);
            for (int i = 0; i < 2000; i++) Assert.AreEqual(DiscoveryTier.Junk, DiscoveryGenerator.Roll(modernDump, t, 3, "d" + i).Entry.Tier);
            var open = Ctx(SiteKind.Burial, Era.Ancient, 1.2f, false);
            for (int i = 0; i < 2000; i++) Assert.Less(DiscoveryGenerator.Roll(open, t, 3, "o" + i).Entry.Tier, DiscoveryTier.Exceptional);
        }

        [Test]
        public void MostSignalsInAnOrdinaryPlaceAreOrdinary_AndLegendaryIsVeryRare()
        {
            var t = DiscoveryTables.ForestRuins();
            var obs = DistributionCheck.Simulate(Ctx(SiteKind.Village, Era.Ancient, 0.9f, true), t, 100000, 1);
            double commonish = obs.Where(kv => kv.Key <= DiscoveryTier.Uncommon).Sum(kv => kv.Value);
            Assert.Greater(commonish, 0.5, "lo comun debe ser lo mas frecuente");
            obs.TryGetValue(DiscoveryTier.Legendary, out var leg);
            Assert.Less(leg, 0.02);
        }

        [Test]
        public void TableItemIds_ExistInTheCatalogOrJunkLibrary()
        {
            var known = new HashSet<string>(DefaultItems.Specs().Select(s => s.Id)); foreach (var j in JunkItems.Specs()) known.Add(j.Id);
            foreach (var e in DiscoveryTables.ForestRuins().Entries) Assert.IsTrue(known.Contains(e.ItemId), e.ItemId);
        }

        [Test]
        public void TableHash_IsStable_AndChangesWhenAProbabilityChanges()
        {
            var a = DiscoveryTables.ForestRuins(); var b = DiscoveryTables.ForestRuins();
            Assert.AreEqual(a.Hash(), b.Hash());
            b.Entries[0].Weight += 0.01f;
            Assert.AreNotEqual(a.Hash(), b.Hash());
        }

        [Test]
        public void Groups_AndFragments_AreReportedWithinTheirBounds()
        {
            var t = DiscoveryTables.ForestRuins(); var c = Ctx(SiteKind.Village, Era.Medieval, 0.5f);
            bool sawGroup = false;
            for (int i = 0; i < 4000; i++)
            {
                var r = DiscoveryGenerator.Roll(c, t, 8, "g" + i);
                Assert.GreaterOrEqual(r.Count, r.Entry.GroupMin); Assert.LessOrEqual(r.Count, Math.Max(r.Entry.GroupMin, r.Entry.GroupMax));
                if (r.Count > 1) sawGroup = true;
            }
            Assert.IsTrue(sawGroup);
            Assert.AreEqual(3, t.Entries.First(e => e.ItemId == "pottery_shard").Fragments);
        }

        [Test]
        public void TierMapping_KeepsTheCurrentRarityScaleAndDoesNotTouchIt()
        {
            Assert.AreEqual(DiscoveryTier.Common, TierMap.FromRarity(Rarity.Common));
            Assert.AreEqual(DiscoveryTier.Exceptional, TierMap.FromRarity(Rarity.Epic));
            Assert.AreEqual(DiscoveryTier.Legendary, TierMap.FromRarity(Rarity.Legendary));
            Assert.AreEqual(0, (int)Rarity.Common); Assert.AreEqual(4, (int)Rarity.Legendary);      // el enum original sigue igual
            Assert.AreEqual("Excepcional", TierMap.NameOf(DiscoveryTier.Exceptional));
        }

        [Test]
        public void NoPlausibleEntry_ReturnsNull_InsteadOfInventingOne()
        {
            var t = new DiscoveryTable { Id = "t", TerritoryId = "t" };
            t.Entries.Add(new DiscoveryEntry { ItemId = "x", Tier = DiscoveryTier.Common, Weight = 1f, Kinds = new[] { SiteKind.Burial } });
            Assert.IsNull(DiscoveryGenerator.Roll(Ctx(SiteKind.Road, Era.Modern, 0.2f), t, 1, "s"));
        }
    }
}
