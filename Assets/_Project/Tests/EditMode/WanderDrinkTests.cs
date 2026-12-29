using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class WanderDrinkTests
    {
        static bool Anywhere(float x, float z) => true;

        /// <summary>Simula un animal que avanza hacia su destino, con una orilla fija en (10, 0).</summary>
        static (bool drank, float x) Run(int seed, float playerX, int steps, float drinkChance = 1f)
        {
            var b = new WanderBrain(seed, 0f, 0f) { FindWater = (x, z) => (true, 10f, 0f), DrinkChance = drinkChance };
            float x0 = 0f, z0 = 0f; bool drank = false;
            for (int i = 0; i < steps; i++)
            {
                b.Update(0.1f, x0, z0, playerX, 500f, Anywhere);
                if (b.Mode == WanderMode.Drink) { drank = true; break; }
                if (b.Mode == WanderMode.Walk) { float dx = b.TargetX - x0, dz = b.TargetZ - z0, l = (float)System.Math.Sqrt(dx * dx + dz * dz); if (l > 0.05f) { float s = System.Math.Min(b.Speed * 0.1f, l); x0 += dx / l * s; z0 += dz / l * s; } }
            }
            return (drank, x0);
        }

        [Test]
        public void WithWaterNearby_TheAnimalWalksToTheShoreAndDrinks()
        {
            var r = Run(3, 900f, 6000);
            Assert.IsTrue(r.drank); Assert.AreEqual(10f, r.x, 1.3f);
        }

        [Test]
        public void WithoutWater_NeverDrinks()
        {
            var b = new WanderBrain(3, 0f, 0f) { FindWater = (x, z) => (false, 0f, 0f), DrinkChance = 1f };
            for (int i = 0; i < 3000; i++) { b.Update(0.1f, 0f, 0f, 900f, 900f, Anywhere); Assert.AreNotEqual(WanderMode.Drink, b.Mode); }
        }

        [Test]
        public void ThePlayerApproaching_InterruptsDrinking_AndItFlees()
        {
            var b = new WanderBrain(3, 0f, 0f) { FindWater = (x, z) => (true, 10f, 0f), DrinkChance = 1f };
            float x = 0f, z = 0f;
            for (int i = 0; i < 6000 && b.Mode != WanderMode.Drink; i++)
            {
                b.Update(0.1f, x, z, 900f, 900f, Anywhere);
                if (b.Mode == WanderMode.Walk) { float dx = b.TargetX - x, dz = b.TargetZ - z, l = (float)System.Math.Sqrt(dx * dx + dz * dz); if (l > 0.05f) { float s = System.Math.Min(b.Speed * 0.1f, l); x += dx / l * s; z += dz / l * s; } }
            }
            Assert.AreEqual(WanderMode.Drink, b.Mode);
            b.Update(0.1f, x, z, x + 3f, z, Anywhere);
            Assert.AreEqual(WanderMode.Flee, b.Mode);
        }

        [Test]
        public void DrinkingEnds_AndIsStillCountsAsStill()
        {
            var b = new WanderBrain(3, 0f, 0f) { FindWater = (x, z) => (true, 0.5f, 0f), DrinkChance = 1f, DrinkMin = 1f, DrinkMax = 1f };
            bool sawDrink = false, ended = false;
            for (int i = 0; i < 6000 && !ended; i++)
            {
                b.Update(0.1f, 0.5f, 0f, 900f, 900f, Anywhere);
                if (b.Mode == WanderMode.Drink) { sawDrink = true; Assert.IsTrue(b.IsStill); Assert.AreEqual(0f, b.Speed); }
                else if (sawDrink) ended = true;
            }
            Assert.IsTrue(sawDrink && ended);
        }
    }
}
