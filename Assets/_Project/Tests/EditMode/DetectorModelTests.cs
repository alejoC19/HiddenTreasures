using System;
using System.Linq;
using System.Reflection;
using HuesoOxido.Discovery;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class DetectorModelTests
    {
        static DetectorTarget T(int cond = 60, float depth = 0.4f, float size = 8f, int seed = 11, float x = 0f, float z = 0f)
            => new DetectorTarget { Seed = seed, X = x, Z = z, Depth = depth, Conductivity = cond, SizeCm = size, Orientation = 1f };
        static readonly DetectorEnvironment Clean = new DetectorEnvironment();

        [Test]
        public void Intensity_FallsWithDistanceAndDepth_AndIsZeroOutOfRange()
        {
            var s = DetectorSpec.For(DetectorClass.Standard);
            float near = DetectorModel.IntensityOf(s, Clean, T(), 0.1f, 0f), far = DetectorModel.IntensityOf(s, Clean, T(), 2f, 0f);
            Assert.Greater(near, far); Assert.Greater(far, 0f);
            Assert.Greater(DetectorModel.IntensityOf(s, Clean, T(depth: 0.2f), 0f, 0f), DetectorModel.IntensityOf(s, Clean, T(depth: 1.2f), 0f, 0f));
            Assert.AreEqual(0f, DetectorModel.IntensityOf(s, Clean, T(), 50f, 0f));
        }

        [Test]
        public void BiggerAndEdgeOnTargets_SoundStronger()
        {
            var s = DetectorSpec.For(DetectorClass.Standard);
            Assert.Greater(DetectorModel.IntensityOf(s, Clean, T(size: 20f), 1.5f, 0f), DetectorModel.IntensityOf(s, Clean, T(size: 2f), 1.5f, 0f));
            var flat = T(); flat.Orientation = 0f;
            Assert.Greater(DetectorModel.IntensityOf(s, Clean, T(), 0.5f, 0f), DetectorModel.IntensityOf(s, Clean, flat, 0.5f, 0f));
        }

        [Test]
        public void BetterEquipment_GivesMorePreciseDepth_AndLessNoise()
        {
            var env = new DetectorEnvironment { Mineralization = 0.6f, Interference = 0.6f };
            float errBasic = 0, errAdv = 0; int n = 400;
            for (int i = 0; i < n; i++)
            {
                var t = T(depth: 0.8f, seed: i);
                errBasic += Math.Abs(DetectorModel.Read(DetectorSpec.For(DetectorClass.Basic), env, t, 0f, 0f).DepthEstimate - 0.8f);
                errAdv += Math.Abs(DetectorModel.Read(DetectorSpec.For(DetectorClass.Advanced), env, t, 0f, 0f).DepthEstimate - 0.8f);
            }
            Assert.Less(errAdv / n, errBasic / n * 0.5f);
            Assert.Less(DetectorModel.NoiseLevel(DetectorSpec.For(DetectorClass.Advanced), env), DetectorModel.NoiseLevel(DetectorSpec.For(DetectorClass.Basic), env));
        }

        [Test]
        public void Practice_ReducesDepthError()
        {
            var s = DetectorSpec.For(DetectorClass.Standard);
            Assert.Less(DetectorModel.Read(s, Clean, T(depth: 1f), 0f, 0f, 1f).DepthError, DetectorModel.Read(s, Clean, T(depth: 1f), 0f, 0f, 0f).DepthError);
        }

        [Test]
        public void Interference_RaisesNoise_AndAmbiguity()
        {
            var s = DetectorSpec.For(DetectorClass.Basic);
            var calm = DetectorModel.Read(s, Clean, T(), 0f, 0f);
            var storm = DetectorModel.Read(s, new DetectorEnvironment { Interference = 1f }, T(), 0f, 0f);
            Assert.Greater(storm.Noise, calm.Noise); Assert.IsTrue(storm.Ambiguous); Assert.IsFalse(calm.Ambiguous);
        }

        [Test]
        public void AluminumLooksLikeGold_OnlyWithGoodEquipmentCanTheyBeTold()
        {
            var basic = DetectorSpec.For(DetectorClass.Basic); var adv = DetectorSpec.For(DetectorClass.Advanced);
            var foil = T(TargetProfiles.Aluminum, seed: 5); var gold = T(TargetProfiles.Gold, seed: 5);
            int dBasic = Math.Abs(DetectorModel.Read(basic, Clean, foil, 0f, 0f).TargetId - DetectorModel.Read(basic, Clean, gold, 0f, 0f).TargetId);
            int dAdv = Math.Abs(DetectorModel.Read(adv, Clean, foil, 0f, 0f).TargetId - DetectorModel.Read(adv, Clean, gold, 0f, 0f).TargetId);
            Assert.LessOrEqual(dBasic, 12); Assert.Greater(dAdv, 0);
            Assert.Less(Math.Abs(TargetProfiles.Aluminum - TargetProfiles.Gold), 6, "los ids solapan a proposito");
            Assert.Less(TargetProfiles.Iron, TargetProfiles.Silver);
        }

        [Test]
        public void Readings_AreDeterministic()
        {
            var s = DetectorSpec.For(DetectorClass.Standard); var env = new DetectorEnvironment { Mineralization = 0.5f };
            var a = DetectorModel.Read(s, env, T(seed: 77), 0.3f, 0f); var b = DetectorModel.Read(s, env, T(seed: 77), 0.3f, 0f);
            Assert.AreEqual(a.TargetId, b.TargetId); Assert.AreEqual(a.DepthEstimate, b.DepthEstimate); Assert.AreEqual(a.Intensity, b.Intensity);
        }

        [Test]
        public void BetterEquipment_NeverRevealsValueOrRarity_ByConstruction()
        {
            string[] banned = { "value", "rarity", "price", "tier", "name", "item", "worth" };
            foreach (var f in typeof(DetectorReading).GetFields(BindingFlags.Public | BindingFlags.Instance).Select(x => x.Name)
                     .Concat(typeof(DetectorTarget).GetFields(BindingFlags.Public | BindingFlags.Instance).Select(x => x.Name)))
                foreach (var b in banned) StringAssert.DoesNotContain(b, f.ToLowerInvariant());
        }

        [Test]
        public void MultipleTargets_AreSeparatedBySweep_AndFlaggedAmbiguousWhenOverlapping()
        {
            var s = DetectorSpec.For(DetectorClass.Standard);
            var list = new[] { T(seed: 1, x: 0f), T(seed: 2, x: 0.5f), T(seed: 3, x: 4f) };
            var r = DetectorModel.ReadStrongest(s, Clean, list, 0f, 0f, 0f, out int idx);
            Assert.AreEqual(0, idx); Assert.GreaterOrEqual(r.OverlappingTargets, 1); Assert.IsTrue(r.Ambiguous);
            var r2 = DetectorModel.ReadStrongest(s, Clean, list, 4f, 0f, 0f, out int idx2);
            Assert.AreEqual(2, idx2); Assert.AreEqual(0, r2.OverlappingTargets);
            DetectorModel.ReadStrongest(s, Clean, list, 80f, 0f, 0f, out int none); Assert.AreEqual(-1, none);
        }

        [Test]
        public void FalseSignals_AreDeterministic_AndScaleWithMineralization()
        {
            int Count(float m) { int c = 0; for (int i = 0; i < 4000; i++) if (DetectorModel.HasFalseSignal(1337, i % 63, i / 63, m)) c++; return c; }
            Assert.AreEqual(0, Count(0f));
            Assert.Greater(Count(1f), Count(0.3f)); Assert.Greater(Count(0.3f), 0);
            Assert.AreEqual(DetectorModel.HasFalseSignal(1, 4, 9, 0.8f), DetectorModel.HasFalseSignal(1, 4, 9, 0.8f));
            Assert.Less(Count(1f) / 4000f, 0.36f);
        }

        [Test]
        public void TargetProfiles_CoverAllRecyclableJunkAndKnownMetals()
        {
            foreach (var id in new[] { "junk_tin_can", "junk_foil", "junk_shell_casing", "golden_torc", "roman_denarius" }) Assert.Greater(TargetProfiles.For(id).conductivity, 0, id);
            Assert.AreEqual(0, TargetProfiles.For("ammonite").conductivity);
        }
    }
}
