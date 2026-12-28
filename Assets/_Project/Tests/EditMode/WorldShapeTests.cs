using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class WorldShapeTests
    {
        [Test]
        public void CampRuinsAndRoad_AreInsideThePlayableShape_ForManySeeds()
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                var f = HeightField.Generate(seed, WorldLayout.CampX, WorldLayout.CampZ, WorldLayout.RuinsX, WorldLayout.RuinsZ, null);
                Assert.Less(f.EdgeValue(WorldLayout.CampX, WorldLayout.CampZ), 0.80f, "campamento, semilla " + seed);
                Assert.Less(f.EdgeValue(WorldLayout.RuinsX, WorldLayout.RuinsZ), 0.80f, "ruinas, semilla " + seed);
            }
        }

        [Test]
        public void Shape_IsNotASquare_AndHasAReasonableRadius()
        {
            var f = HeightField.Generate(WorldLayout.Seed, WorldLayout.CampX, WorldLayout.CampZ, WorldLayout.RuinsX, WorldLayout.RuinsZ, null);
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < 72; i++)
            {
                float r = f.ShapeRadius(i * 2f * (float)System.Math.PI / 72f);
                min = System.Math.Min(min, r); max = System.Math.Max(max, r);
            }
            Assert.GreaterOrEqual(min, 0.79f); Assert.LessOrEqual(max, 1.09f);
            Assert.Greater(max - min, 0.05f, "la silueta debe variar (no es un circulo perfecto)");
            Assert.AreEqual(0f, f.EdgeValue(0f, 0f), 1e-4f);
            Assert.Greater(f.EdgeValue(HeightField.Half, HeightField.Half), 1f);               // las esquinas del cuadrado quedan afuera
        }
    }
}
