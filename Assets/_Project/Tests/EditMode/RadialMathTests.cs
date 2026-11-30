using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class RadialMathTests
    {
        [Test]
        public void SlotAt_PicksTheSectorUnderTheCursor_FirstSlotOnTop_Clockwise()
        {
            Assert.AreEqual(0, RadialMath.SlotAt(0f, 100f, 9, 10f));      // arriba
            Assert.AreEqual(2, RadialMath.SlotAt(100f, 15f, 9, 10f));     // derecha un poco arriba: tercer sector (80 grados = 2 x 40)
            Assert.AreEqual(4, RadialMath.SlotAt(40f, -90f, 9, 10f));
            Assert.AreEqual(8, RadialMath.SlotAt(-60f, 100f, 9, 10f));    // arriba a la izquierda (329 grados): el ultimo
            Assert.AreEqual(0, RadialMath.SlotAt(-5f, 100f, 9, 10f));     // apenas a la izquierda del tope sigue siendo el primero
        }

        [Test]
        public void SlotAt_DeadZoneAndBadCounts()
        {
            Assert.AreEqual(-1, RadialMath.SlotAt(3f, 4f, 9, 10f));
            Assert.AreEqual(0, RadialMath.SlotAt(0f, 0f, 9, 0f));            // sin zona muerta el centro cae en el primero
            Assert.AreEqual(-1, RadialMath.SlotAt(50f, 50f, 0, 5f));
        }

        [Test]
        public void SlotAt_EverySectorCenterMapsBackToItself()
        {
            foreach (int count in new[] { 4, 9, 11 })
                for (int i = 0; i < count; i++)
                    Assert.AreEqual(i, RadialMath.SlotAt(RadialMath.X(i, count, 100f), RadialMath.Y(i, count, 100f), count, 10f), "count " + count + " slot " + i);
        }

        [Test]
        public void Positions_StartOnTopAndGoClockwise()
        {
            Assert.AreEqual(0f, RadialMath.X(0, 8, 100f), 1e-3f);
            Assert.AreEqual(100f, RadialMath.Y(0, 8, 100f), 1e-3f);
            Assert.AreEqual(100f, RadialMath.X(2, 8, 100f), 1e-3f);       // un cuarto de vuelta: a la derecha
            Assert.AreEqual(0f, RadialMath.Y(2, 8, 100f), 1e-3f);
            Assert.AreEqual(-100f, RadialMath.Y(4, 8, 100f), 1e-3f);
        }

        [Test]
        public void EveryAssignableToolHasAnIcon_AndSlotsHaveKeyImages()
        {
            foreach (var k in ToolBelt.Assignable) Assert.IsNotEmpty(ToolIcons.Of(k), k.ToString());
            Assert.IsNull(ToolIcons.Of(EquipmentKind.Radio));
            Assert.AreEqual("key_1", ToolIcons.KeyOf(0));
            Assert.AreEqual("key_9", ToolIcons.KeyOf(8));
            Assert.IsNull(ToolIcons.KeyOf(9));
        }

        [Test]
        public void EveryCatalogItemHasAnIcon_AndUnknownOnesGetTheGenericRock()
        {
            foreach (var spec in DefaultItems.Specs()) Assert.IsNotEmpty(ToolIcons.OfItem(spec.Id), spec.Id);
            Assert.AreEqual("rock", ToolIcons.OfItem("cosa_rara"));
            Assert.AreEqual("rock", ToolIcons.OfItem(null));
        }
    }
}
