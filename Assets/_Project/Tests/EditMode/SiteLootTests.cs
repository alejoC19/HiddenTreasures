using System;
using System.Collections.Generic;
using System.Linq;
using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class SiteLootTests
    {
        static readonly List<IItemInfo> Treasures = DefaultItems.Specs().Cast<IItemInfo>().ToList();
        static readonly List<IItemInfo> Junk = JunkItems.Specs().Cast<IItemInfo>().ToList();

        [Test]
        public void JunkSpecs_AreCheapUniqueAndOutsideTheCatalog()
        {
            var ids = Junk.Select(j => j.Id).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
            var treasureIds = new HashSet<string>(Treasures.Select(t => t.Id));
            foreach (var j in Junk)
            {
                StringAssert.StartsWith(JunkItems.Prefix, j.Id);
                Assert.IsFalse(treasureIds.Contains(j.Id), j.Id);
                Assert.AreEqual(Rarity.Common, j.Rarity);
                Assert.LessOrEqual(j.BaseValue, 2, j.Id);
                Assert.IsTrue(SiteLoot.IsJunk(j));
            }
            Assert.IsFalse(Treasures.Any(SiteLoot.IsJunk));
        }

        [Test]
        public void Roll_SameSeedSameSequence()
        {
            var a = new Random(42); var b = new Random(42);
            for (int i = 0; i < 200; i++) Assert.AreEqual(SiteLoot.Roll(a, Treasures, Junk).Id, SiteLoot.Roll(b, Treasures, Junk).Id);
        }

        [Test]
        public void Roll_DifferentSeedsGiveDifferentLayouts()
        {
            var a = new Random(1); var b = new Random(2);
            int same = 0;
            for (int i = 0; i < 60; i++) if (SiteLoot.Roll(a, Treasures, Junk).Id == SiteLoot.Roll(b, Treasures, Junk).Id) same++;
            Assert.Less(same, 60);
        }

        [Test]
        public void Roll_MostSignalsAreJunk_AboutSeventyPercent()
        {
            var rng = new Random(7);
            int junk = 0; const int n = 20000;
            for (int i = 0; i < n; i++) if (SiteLoot.IsJunk(SiteLoot.Roll(rng, Treasures, Junk))) junk++;
            Assert.AreEqual(SiteLoot.DefaultJunkChance, junk / (float)n, 0.02f);
        }

        [Test]
        public void Roll_NeverJunkAtZero_AlwaysJunkAtOne()
        {
            var rng = new Random(3);
            for (int i = 0; i < 300; i++) Assert.IsFalse(SiteLoot.IsJunk(SiteLoot.Roll(rng, Treasures, Junk, 0f)));
            for (int i = 0; i < 300; i++) Assert.IsTrue(SiteLoot.IsJunk(SiteLoot.Roll(rng, Treasures, Junk, 1f)));
        }

        [Test]
        public void Roll_ClampsOutOfRangeChance()
        {
            var rng = new Random(5);
            Assert.IsTrue(SiteLoot.IsJunk(SiteLoot.Roll(rng, Treasures, Junk, 5f)));
            Assert.IsFalse(SiteLoot.IsJunk(SiteLoot.Roll(rng, Treasures, Junk, -3f)));
        }

        [Test]
        public void Roll_RejectsMissingInputs()
        {
            var rng = new Random(1);
            Assert.Throws<ArgumentNullException>(() => SiteLoot.Roll(null, Treasures, Junk));
            Assert.Throws<ArgumentException>(() => SiteLoot.Roll(rng, new List<IItemInfo>(), Junk));
            Assert.Throws<ArgumentException>(() => SiteLoot.Roll(rng, Treasures, new List<IItemInfo>()));
        }

        [Test]
        public void IsJunkId_AndNameOf_RecognizeOnlyJunk()
        {
            Assert.IsTrue(SiteLoot.IsJunkId("junk_tin_can"));
            Assert.IsFalse(SiteLoot.IsJunkId("flint_arrowhead"));
            Assert.IsFalse(SiteLoot.IsJunkId(null));
            Assert.AreEqual("Lata oxidada", JunkItems.NameOf("junk_tin_can"));
            Assert.IsNull(JunkItems.NameOf("flint_arrowhead"));
            Assert.IsNull(JunkItems.NameOf(null));
        }

        [Test]
        public void Journal_IgnoresJunkSites()
        {
            var sites = new List<JournalSite>
            {
                new JournalSite { SiteId = "a", ItemId = "junk_tin_can", Excavated = true },
                new JournalSite { SiteId = "b", ItemId = "flint_arrowhead", Excavated = true },
                new JournalSite { SiteId = "c", ItemId = "junk_foil", Excavated = false },
            };
            var sum = FieldJournal.Build(sites, null);
            Assert.AreEqual(1, sum.Finds.Count);
            Assert.AreEqual(1, sum.FindsFound);
        }
    }
}
