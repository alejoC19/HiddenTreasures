using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class HandToolSpecTests
    {
        [Test]
        public void DigToolsHaveARealModel_HandsDoNot()
        {
            foreach (var t in new[] { DigTool.Shovel, DigTool.Pick, DigTool.Trowel })
            {
                var s = HandToolSpecs.For(t);
                Assert.IsNotNull(s, t.ToString());
                Assert.IsNotEmpty(s.Asset);
            }
            Assert.IsNull(HandToolSpecs.For(DigTool.Hands));
        }

        [Test]
        public void EachToolUsesADifferentModel()
        {
            Assert.AreNotEqual(HandToolSpecs.For(DigTool.Shovel).Asset, HandToolSpecs.For(DigTool.Pick).Asset);
            Assert.AreNotEqual(HandToolSpecs.For(DigTool.Pick).Asset, HandToolSpecs.For(DigTool.Trowel).Asset);
        }
    }
}
