using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class VehicleChoiceTests
    {
        [TestCase(null, VehicleChoice.Silverado)]
        [TestCase("", VehicleChoice.Silverado)]
        [TestCase("silverado", VehicleChoice.Silverado)]
        [TestCase("basura", VehicleChoice.Silverado)]
        [TestCase("old_pickup", VehicleChoice.OldPickup)]
        [TestCase("OLD", VehicleChoice.OldPickup)]
        [TestCase("  Vieja ", VehicleChoice.OldPickup)]
        public void Normalize_AcceptsVariantsAndDefaultsToSilverado(string raw, string expected) => Assert.AreEqual(expected, VehicleChoice.Normalize(raw));

        [Test]
        public void Next_TogglesBetweenTheTwo()
        {
            Assert.AreEqual(VehicleChoice.OldPickup, VehicleChoice.Next(VehicleChoice.Silverado));
            Assert.AreEqual(VehicleChoice.Silverado, VehicleChoice.Next(VehicleChoice.OldPickup));
            Assert.AreEqual(VehicleChoice.OldPickup, VehicleChoice.Next(null));
        }
    }
}
