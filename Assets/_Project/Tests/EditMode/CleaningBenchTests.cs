using System;
using System.Linq;
using HuesoOxido.Core;
using HuesoOxido.Discovery;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class CleaningBenchTests
    {
        static (CleaningBench b, FindWorkbook wb, ResearchLog r, Codex c, ItemInstance item) Setup(string id = "medieval_key")
        {
            var h = HistoricalCatalog.Default(); var wb = new FindWorkbook(7); var r = new ResearchLog(h); var c = new Codex(h);
            return (new CleaningBench(wb, r, c), wb, r, c, new ItemInstance("uid1", id, 0.6f));
        }
        static CleaningReport ScrubAll(CleaningBench b, ItemInstance item, out CleaningSession s)
        {
            s = b.Begin(item, CleaningBench.BrushQuality);
            for (int pass = 0; pass < 12; pass++) for (int i = 0; i < CleaningSession.Sectors; i++) s.Brush(i, 0.3f, 1f);
            return b.Finish(s, item);
        }

        [Test]
        public void JunkAndIdentifiedItems_CannotBeCleaned()
        {
            var t = Setup(); Assert.IsTrue(t.b.CanClean(t.item));
            Assert.IsFalse(t.b.CanClean(new ItemInstance("j", "junk_tin_can", 0.5f)));
            ScrubAll(t.b, t.item, out var s); t.b.Identify(t.item, s.RevealedClues());
            Assert.IsFalse(t.b.CanClean(t.item));
        }

        [Test]
        public void FullCleaning_AllowsIdentifying_AndRegistersStagesAndLead()
        {
            var t = Setup();
            t.c.Register(new CodexFind { Uid = "uid1", ItemId = "medieval_key", Tier = DiscoveryTier.Rare, Day = 1 });
            string lead = null; t.r.LeadUnlocked += id => lead = id;
            var rep = ScrubAll(t.b, t.item, out var s);
            Assert.GreaterOrEqual(rep.CleanFraction, 0.65f); Assert.IsTrue(rep.ReadyToIdentify);
            Assert.AreEqual(ResearchStage.Cleaned, t.r.StageOf("uid1")); Assert.AreEqual(ResearchStage.Cleaned, t.c.BestStage("medieval_key"));
            var id = t.b.Identify(t.item, s.RevealedClues());
            Assert.IsTrue(id.Ok); Assert.AreEqual(ResearchStage.Identified, t.c.BestStage("medieval_key"));
            Assert.IsNotNull(id.Inscription); Assert.IsTrue(id.InscriptionNew); Assert.IsNotNull(lead, "la inscripcion desbloquea una pista");
            Assert.IsFalse(t.b.Identify(t.item, null).Ok, "no se puede identificar dos veces");
        }

        [Test]
        public void ReadingTheInscriptionTwice_UnlocksOnlyOneLead()
        {
            var t = Setup(); int n = 0; t.r.LeadUnlocked += _ => n++;
            ScrubAll(t.b, t.item, out var s); t.b.Identify(t.item, s.RevealedClues());
            t.r.ReadInscription(t.item, out _); Assert.AreEqual(1, n);
        }

        [Test]
        public void NotCleanEnough_CannotIdentify_AndSessionsOnlyImprove()
        {
            var t = Setup(); var s = t.b.Begin(t.item, CleaningBench.HandQuality);
            s.Brush(0, 0.2f, 0.5f); var r1 = t.b.Finish(s, t.item);
            Assert.IsFalse(r1.ReadyToIdentify); Assert.IsFalse(t.b.Identify(t.item, null).Ok);
            float dirt1 = t.wb.State(t.item).Dirt;
            var s2 = t.b.Begin(t.item, CleaningBench.HandQuality); t.b.Finish(s2, t.item);       // sesion sin cepillar: no ensucia de nuevo
            Assert.AreEqual(dirt1, t.wb.State(t.item).Dirt, 1e-5f);
        }

        [Test]
        public void HeavyPressure_DamagesCondition_ButBrushedGentlyDoesNot()
        {
            var t = Setup(); var s = t.b.Begin(t.item, CleaningBench.BrushQuality);
            for (int i = 0; i < 6; i++) s.Brush(i, 1f, 1f);
            var rep = t.b.Finish(s, t.item);
            Assert.Greater(rep.ConditionLost, 0f); Assert.Less(t.item.Condition, 0.6f);
            var g = Setup(); ScrubAll(g.b, g.item, out _); Assert.AreEqual(0.6f, g.item.Condition, 1e-5f);
        }

        [Test]
        public void Opinion_NeverRevealsAuthenticityDirectly_ConfidenceBelowCertainty()
        {
            var t = Setup(); ScrubAll(t.b, t.item, out var s);
            var id = t.b.Identify(t.item, s.RevealedClues());
            Assert.LessOrEqual(id.Opinion.Confidence, 0.95f);
        }
    }
}
