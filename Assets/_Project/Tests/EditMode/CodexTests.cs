using System.Collections.Generic;
using System.Linq;
using HuesoOxido.Collection;
using HuesoOxido.Core;
using HuesoOxido.Discovery;
using HuesoOxido.SaveSystem;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class CodexTests
    {
        static readonly HistoricalCatalog Cat = HistoricalCatalog.Default();
        static CodexFind F(string uid, string item, int day = 1, DiscoveryTier t = DiscoveryTier.Common, string finder = "a")
            => new CodexFind { Uid = uid, ItemId = item, Day = day, Tier = t, Territory = "forest_ruins", SiteId = "s_" + uid, Depth = 0.5f, Finder = finder };

        [Test]
        public void Register_IsIdempotentByUid_AndKeepsFirstProvenance()
        {
            var c = new Codex(Cat);
            Assert.IsTrue(c.Register(F("u2", "medieval_key", 5))); Assert.IsFalse(c.Register(F("u2", "medieval_key", 5)));
            Assert.IsTrue(c.Register(F("u1", "medieval_key", 3)));
            Assert.AreEqual(2, c.TimesFound("medieval_key")); Assert.AreEqual("u1", c.FirstFind("medieval_key").Uid);
            Assert.IsFalse(c.Register(new CodexFind { Uid = "", ItemId = "x" }));
        }

        [Test]
        public void Story_IsHiddenUntilIdentified()
        {
            var c = new Codex(Cat); c.Register(F("u1", "roman_denarius"));
            Assert.AreEqual("???", c.StoryFor("roman_denarius"));
            c.NoteStage("roman_denarius", ResearchStage.Identified);
            Assert.AreNotEqual("???", c.StoryFor("roman_denarius")); Assert.AreEqual("???", c.StoryFor("golden_torc"));
            c.NoteStage("roman_denarius", ResearchStage.Cleaned); Assert.AreEqual(ResearchStage.Identified, c.BestStage("roman_denarius"), "la etapa solo sube");
        }

        [Test]
        public void Collections_TrackProgress_AndCompletion()
        {
            var c = new Codex(Cat);
            var lit = c.Sets().First(s => s.Set == "modern_litter"); Assert.AreEqual(0, lit.Found); Assert.AreEqual(3, lit.Total);
            c.Register(F("1", "junk_tin_can")); c.Register(F("2", "junk_tin_can")); c.Register(F("3", "junk_bottle_cap")); c.Register(F("4", "junk_shell_casing"));
            lit = c.Sets().First(s => s.Set == "modern_litter"); Assert.AreEqual(3, lit.Found); Assert.IsTrue(lit.Complete);
            Assert.IsFalse(c.Sets().First(s => s.Set == "fossils").Complete);
        }

        [Test]
        public void SpecialDiscoveries_AreExceptionalOrAbove_AndComparisonCountsSetMates()
        {
            var c = new Codex(Cat);
            c.Register(F("a", "iron_nail")); c.Register(F("b", "golden_torc", 4, DiscoveryTier.Legendary)); c.Register(F("c", "relic_jade_pendant", 2, DiscoveryTier.Exceptional));
            CollectionAssert.AreEqual(new[] { "c", "b" }, c.SpecialDiscoveries().Select(f => f.Uid).ToArray());
            c.Register(F("d", "bronze_fibula")); c.Register(F("e", "bronze_axe"));
            Assert.AreEqual(2, c.DocumentedInSameSet("golden_torc"));      // fibula + hacha (mismo conjunto bronze_age), sin contarse a si misma
            Assert.AreEqual(0, c.DocumentedInSameSet("relic_gold_tunjo"));
        }

        [Test]
        public void Merge_IsCommutativeAssociativeAndIdempotent_ForOfflineAndMultiplayer()
        {
            Codex Make(params CodexFind[] f) { var c = new Codex(Cat); foreach (var x in f) c.Register(x); return c; }
            string Sig(Codex c) => string.Join(";", c.SnapshotFinds().Select(f => f.Uid + f.ItemId + f.Day)) + "|" + string.Join(";", c.SnapshotStages().Select(s => s.itemId + s.stage));
            var A = Make(F("1", "iron_nail"), F("2", "ammonite")); A.NoteStage("ammonite", ResearchStage.Cleaned);
            var B = Make(F("2", "ammonite"), F("3", "golden_torc", 2, DiscoveryTier.Legendary)); B.NoteStage("ammonite", ResearchStage.Restored);
            var C = Make(F("4", "shark_tooth"));
            var ab = Make(); ab.Merge(A); ab.Merge(B); var ba = Make(); ba.Merge(B); ba.Merge(A);
            Assert.AreEqual(Sig(ab), Sig(ba));
            var abc1 = Make(); abc1.Merge(A); abc1.Merge(B); abc1.Merge(C); var abc2 = Make(); abc2.Merge(C); abc2.Merge(B); abc2.Merge(A);
            Assert.AreEqual(Sig(abc1), Sig(abc2));
            var before = Sig(abc1); abc1.Merge(abc1); abc1.Merge(A); Assert.AreEqual(before, Sig(abc1));
            Assert.AreEqual(4, abc1.TotalFinds); Assert.AreEqual(ResearchStage.Restored, abc1.BestStage("ammonite"));
        }

        static LeadBook Leads;
        static SaveBundle Bundle(Codex cx, ResearchLog rl)
        {
            var l = new TestLookup();
            return new SaveBundle
            {
                Wallet = new HuesoOxido.Economy.Wallet(0), Backpack = new HuesoOxido.Inventory.InventoryModel("m", 8f, l), Trunk = new HuesoOxido.Inventory.InventoryModel("b", 40f, l),
                Upgrades = new HuesoOxido.Economy.UpgradeService(HuesoOxido.Economy.DefaultUpgrades.Create()),
                Permits = new HuesoOxido.Economy.PermitService(new[] { HuesoOxido.Economy.PermitService.ForestRuins }),
                Collection = new CollectionLog(), Energy = new HuesoOxido.Survival.EnergyModel(100f),
                Clock = new HuesoOxido.Survival.GameClock(17f, 1), Weather = new HuesoOxido.Survival.WeatherModel(7), Fuel = new FuelTank(40f),
                Quests = new QuestManager(), Codex = cx, Research = rl, Leads = Leads,
            };
        }

        [Test]
        public void SaveRoundTrip_KeepsCodexAndResearch_ThroughTheRealCodec()
        {
            var cx = new Codex(Cat); var rl = new ResearchLog(Cat);
            cx.Register(F("u1", "medieval_key", 7, DiscoveryTier.Uncommon, "ana")); cx.NoteStage("medieval_key", ResearchStage.Identified);
            var k = new ItemInstance("u1", "medieval_key", 0.5f); rl.MarkCleaned(k, 1f); rl.MarkIdentified(k); rl.ReadInscription(k, out _);
            var data = new SaveData(); GameSaveCodec.Capture(data, Bundle(cx, rl));
            var back = SaveMigrator.Migrate(data);
            var cx2 = new Codex(Cat); var rl2 = new ResearchLog(Cat); GameSaveCodec.Restore(back, Bundle(cx2, rl2));
            Assert.AreEqual("ana", cx2.FirstFind("medieval_key").Finder); Assert.AreEqual(7, cx2.FirstFind("medieval_key").Day);
            Assert.AreEqual(ResearchStage.Identified, cx2.BestStage("medieval_key")); Assert.IsTrue(rl2.Get("u1").InscriptionRead);
        }

        [Test]
        public void SaveRoundTrip_KeepsLeadsZonesAndZoneFinds()
        {
            var cat = LeadCatalog.Default(); var a = new LeadBook(cat); a.Unlock("lead_roman_road"); a.StartInvestigation("lead_roman_road", 2); a.Advance(5); a.NoteZoneFind("roman_road", "u9"); a.Unlock("lead_smith_av");
            var d = new SaveData(); Leads = a; GameSaveCodec.Capture(d, Bundle(new Codex(Cat), new ResearchLog(Cat)));
            var b = new LeadBook(cat); Leads = b; GameSaveCodec.Restore(SaveMigrator.Migrate(d), Bundle(new Codex(Cat), new ResearchLog(Cat))); Leads = null;
            Assert.IsTrue(b.ZoneOpen("roman_road")); Assert.AreEqual(1, b.ZoneFinds("roman_road"));
            Assert.AreEqual(LeadState.Completed, b.StateOf("lead_roman_road")); Assert.AreEqual(LeadState.Unlocked, b.StateOf("lead_smith_av"));
        }

        [Test]
        public void V1Save_MigratesItsCollectionIntoTheCodex_WithoutLosingAnything()
        {
            var old = new SaveData { Version = 1 };
            old.Collection.Add(new CollectionEntryDto { Id = "ammonite", TimesFound = 3, Displayed = true });
            old.Collection.Add(new CollectionEntryDto { Id = "iron_nail", TimesFound = 1 });
            old.Codex = null;
            var m = SaveMigrator.Migrate(old);
            Assert.AreEqual(2, m.Version); Assert.IsTrue(m.Codex.Has); Assert.AreEqual(4, m.Codex.Finds.Count);
            var cx = new Codex(Cat); GameSaveCodec.Restore(m, Bundle(cx, new ResearchLog(Cat)));
            Assert.AreEqual(3, cx.TimesFound("ammonite")); Assert.AreEqual(2, cx.DistinctItems);
            // migrar dos veces no duplica
            var again = SaveMigrator.Migrate(m); Assert.AreEqual(4, again.Codex.Finds.Count);
        }

        [Test]
        public void FutureVersion_IsStillRejected_AndBundleWithoutCodexStillSaves()
        {
            Assert.IsNull(SaveMigrator.Migrate(new SaveData { Version = SaveData.CurrentVersion + 1 }));
            var d = new SaveData(); GameSaveCodec.Capture(d, Bundle(null, null)); Assert.IsFalse(d.Codex.Has);
            GameSaveCodec.Restore(SaveMigrator.Migrate(d), Bundle(null, null));
        }

        [Test]
        public void CorruptCodexRows_AreDropped()
        {
            var c = new Codex(Cat);
            c.Restore(new[] { F("ok", "ammonite"), new CodexFind { Uid = "", ItemId = "x" }, F("ok", "ammonite"), null }, new[] { ("ammonite", 9), ("shark_tooth", 2), ("", 1) });
            Assert.AreEqual(1, c.TotalFinds); Assert.AreEqual(ResearchStage.Identified, c.BestStage("shark_tooth")); Assert.AreEqual(ResearchStage.Found, c.BestStage("ammonite"));
        }
    }
}
