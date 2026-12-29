using System;
using System.Linq;
using HuesoOxido.Core;
using HuesoOxido.Discovery;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class ExcavationTests
    {
        [Test]
        public void SoftSoil_MatchesTheCurrentDigTimeFormulaRoughly_AndHarderSoilTakesLonger()
        {
            var soft = SoilProfile.For(SoilKind.Soft);
            float legacy = 2.8f + 0.5f * 3.2f;          // WorldBuilder: 2.8 + depth*3.2
            Assert.AreEqual(legacy, soft.SecondsToReach(0.5f), 0.4f);
            foreach (var k in new[] { SoilKind.Hard, SoilKind.Rooty, SoilKind.Rocky }) Assert.Greater(SoilProfile.For(k).SecondsToReach(1f), soft.SecondsToReach(1f), k.ToString());
            Assert.Greater(soft.SecondsToReach(1f), soft.SecondsToReach(0.3f));
        }

        [Test]
        public void Layers_AreCrossedByDepth()
        {
            var p = SoilProfile.For(SoilKind.Soft);
            Assert.AreEqual("humus", p.LayerAt(0.05f).Name); Assert.AreEqual("tierra", p.LayerAt(0.4f).Name); Assert.AreEqual("arcilla suelta", p.LayerAt(5f).Name);
        }

        [Test]
        public void Reveal_IsGradual_AndMonotonic()
        {
            ExcavationStage prev = ExcavationStage.Soil; var seen = new System.Collections.Generic.HashSet<ExcavationStage>();
            for (int i = 0; i <= 100; i++)
            {
                var s = ExcavationStages.At(i / 100f, 0.8f, 0.6f);
                Assert.GreaterOrEqual((int)s, (int)prev); prev = s; seen.Add(s);
            }
            Assert.AreEqual(5, seen.Count); Assert.AreEqual(ExcavationStage.Extractable, prev);
            Assert.AreEqual(ExcavationStage.Soil, ExcavationStages.At(0f, 0.8f, 0.6f));
        }

        [Test]
        public void PartlyBuried_ShowsBeforeDigging()
        {
            Assert.GreaterOrEqual((int)ExcavationStages.At(0.05f, 0.5f, 0.03f), (int)ExcavationStage.EdgeVisible);
            Assert.AreEqual(ExcavationStage.Soil, ExcavationStages.At(0.05f, 0.5f, 0.4f));
        }

        static DiscoveredSite Site(string id, int count = 1, int frags = 1)
            => new DiscoveredSite { Entry = new DiscoveryEntry { ItemId = id, Fragments = frags }, Count = count };

        [Test]
        public void Group_PlacesAllObjects_SeparatedAndDeterministic()
        {
            var a = SiteLayout.Build(Site("iron_nail", 4), 1337, "s1", 0.5f, false); var b = SiteLayout.Build(Site("iron_nail", 4), 1337, "s1", 0.5f, false);
            Assert.AreEqual(4, a.Count);
            for (int i = 0; i < a.Count; i++) { Assert.AreEqual(a[i].OffsetX, b[i].OffsetX); Assert.AreEqual(a[i].Depth, b[i].Depth); Assert.LessOrEqual(a[i].TopDepth, a[i].Depth); }
            for (int i = 0; i < a.Count; i++) for (int j = i + 1; j < a.Count; j++)
                Assert.Greater(Math.Sqrt(Math.Pow(a[i].OffsetX - a[j].OffsetX, 2) + Math.Pow(a[i].OffsetZ - a[j].OffsetZ, 2)), 0.1);
            Assert.AreNotEqual(a[1].OffsetX, SiteLayout.Build(Site("iron_nail", 4), 1337, "s2", 0.5f, false)[1].OffsetX);
        }

        [Test]
        public void Fragments_AreSpreadWithinAFewDecimetres_WithDistinctIndices()
        {
            var l = SiteLayout.Build(Site("pottery_shard", 1, 3), 7, "p", 0.6f, false);
            Assert.AreEqual(3, l.Count); CollectionAssert.AreEqual(new[] { 0, 1, 2 }, l.Select(o => o.FragmentIndex).ToArray());
            Assert.IsTrue(l.All(o => o.FragmentCount == 3)); Assert.IsTrue(l.All(o => Math.Sqrt(o.OffsetX * o.OffsetX + o.OffsetZ * o.OffsetZ) < 0.8));
        }

        [Test]
        public void SingleObjectSite_StaysAtCentre()
        {
            var l = SiteLayout.Build(Site("golden_torc"), 1, "t", 1f, false);
            Assert.AreEqual(1, l.Count); Assert.AreEqual(0f, l[0].OffsetX); Assert.AreEqual(0f, l[0].OffsetZ);
        }

        [Test]
        public void Breakage_GentlerToolsBreakLess_FragilePiecesBreakMore_AndIsDeterministic()
        {
            int Broken(float risk, float frag) { int c = 0; for (int i = 0; i < 4000; i++) if (Breakage.Evaluate(risk, frag, 1f, i, 0) != BreakOutcome.Intact) c++; return c; }
            Assert.Less(Broken(0.05f, 0.9f), Broken(0.40f, 0.9f));        // paleta vs pico
            Assert.Less(Broken(0.30f, 0.2f), Broken(0.30f, 0.9f));        // oro vs ceramica
            Assert.AreEqual(0, Broken(0f, 1f));
            Assert.AreEqual(Breakage.Evaluate(0.3f, 0.9f, 1f, 5, 2), Breakage.Evaluate(0.3f, 0.9f, 1f, 5, 2));
            Assert.Greater(Breakage.Fragility("pottery_shard"), Breakage.Fragility("golden_torc"));
            Assert.IsTrue(Enumerable.Range(0, 4000).Any(i => Breakage.Evaluate(0.4f, 0.9f, 1f, i, 0) == BreakOutcome.Broken));
        }

        [Test]
        public void Reconstruction_IsIdempotent_AndLimitsRestoredCondition()
        {
            var f = new FragmentSet(3);
            Assert.IsTrue(f.Add(0)); Assert.IsFalse(f.Add(0)); Assert.IsFalse(f.Add(9));
            Assert.AreEqual(1, f.Found); Assert.IsFalse(f.Complete);
            float partial = f.MaxRestoredCondition; f.Add(1); f.Add(2);
            Assert.IsTrue(f.Complete); Assert.Less(partial, f.MaxRestoredCondition); Assert.AreEqual(1f, f.MaxRestoredCondition, 1e-5f);
            var g = new FragmentSet(3); g.Restore(f.Snapshot()); Assert.IsTrue(g.Complete);
        }

        [Test]
        public void IntegratesWithTheDiscoveryGenerator_GroupAndFragmentsComeFromTheTable()
        {
            var t = DiscoveryTables.ForestRuins(); var c = new DiscoveryContext { Kind = SiteKind.Village, Era = Era.Ancient, DepthMeters = 0.8f, ArchaeologicalZone = true };
            bool grp = false, frag = false;
            for (int i = 0; i < 3000 && !(grp && frag); i++)
            {
                var s = DiscoveryGenerator.Roll(c, t, 3, "x" + i); var l = SiteLayout.Build(s, 3, "x" + i, 0.8f, false);
                Assert.AreEqual(s.Fragments > 1 ? s.Fragments : s.Count, l.Count);
                grp |= s.Count > 1; frag |= s.Fragments > 1;
            }
            Assert.IsTrue(grp && frag);
        }
    }
}
