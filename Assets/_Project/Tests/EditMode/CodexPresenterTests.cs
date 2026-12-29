using System.Linq;
using HuesoOxido.Discovery;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class CodexPresenterTests
    {
        static Codex NewCodex() => new Codex(HistoricalCatalog.Default());
        static string Nm(string id) => id == "bronze_axe" ? "Hacha de bronce" : null;

        [Test]
        public void Unidentified_ShowsHiddenAndNoStory_IdentifiedShowsStory()
        {
            var c = NewCodex();
            c.Register(new CodexFind { Uid = "u1", ItemId = "bronze_axe", Day = 3, Tier = DiscoveryTier.Rare });
            var before = CodexPresenter.BuildCodex(c, Nm).Single(l => l.Kind == CodexLineKind.Entry);
            StringAssert.Contains(CodexPresenter.Hidden, before.Title); Assert.IsFalse(before.Known); StringAssert.DoesNotContain("\n", before.Detail);
            c.NoteStage("bronze_axe", ResearchStage.Identified);
            var after = CodexPresenter.BuildCodex(c, Nm).Single(l => l.Kind == CodexLineKind.Entry);
            Assert.IsTrue(after.Known); StringAssert.Contains("Hacha de bronce", after.Title); StringAssert.DoesNotContain(CodexPresenter.Hidden, after.Title);
        }

        [Test]
        public void SpecialDiscoveries_AppearOnlyForExceptionalOrAbove_AndNoValuesAreShown()
        {
            var c = NewCodex();
            c.Register(new CodexFind { Uid = "a", ItemId = "iron_nail", Day = 1, Tier = DiscoveryTier.Common });
            Assert.IsFalse(CodexPresenter.BuildCodex(c, Nm).Any(l => l.Title == "DESCUBRIMIENTOS ESPECIALES"));
            c.Register(new CodexFind { Uid = "b", ItemId = "bronze_axe", Day = 2, Tier = DiscoveryTier.Exceptional });
            var lines = CodexPresenter.BuildCodex(c, Nm);
            Assert.IsTrue(lines.Any(l => l.Title == "DESCUBRIMIENTOS ESPECIALES"));
            Assert.IsFalse(lines.Any(l => (l.Detail ?? "").Contains("$") || (l.Detail ?? "").ToLower().Contains("valor")));
        }

        [Test]
        public void EmptyCodex_ShowsHint_AndLeadsHideUnknown()
        {
            Assert.IsTrue(CodexPresenter.BuildCodex(NewCodex(), Nm).Any(l => l.Kind == CodexLineKind.Note));
            var cat = LeadCatalog.Default(); var book = new LeadBook(cat);
            Assert.IsTrue(CodexPresenter.BuildLeads(cat, book).All(l => l.Kind == CodexLineKind.Note), "sin pistas descubiertas no se anticipa nada");
            var first = cat.Leads.First();
            book.Unlock(first.Id);
            var lines = CodexPresenter.BuildLeads(cat, book);
            Assert.IsTrue(lines.Any(l => l.Kind == CodexLineKind.Lead && l.Title == first.Title));
            Assert.AreEqual(1, lines.Count(l => l.Kind == CodexLineKind.Lead));
        }

        [Test]
        public void OpenZones_AreListed()
        {
            var cat = LeadCatalog.Default(); var book = new LeadBook(cat);
            var z = cat.Zones.First();
            book.Restore(new (string, int, int)[0], new[] { z.Id }, new (string, string)[0]);
            Assert.IsTrue(CodexPresenter.BuildLeads(cat, book).Any(l => l.Kind == CodexLineKind.Set && l.Title.StartsWith(z.Name)));
        }
    }
}
