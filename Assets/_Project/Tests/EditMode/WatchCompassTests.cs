using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class WatchCompassTests
    {
        [TestCase(0f, DayPhase.Madrugada)]
        [TestCase(4.99f, DayPhase.Madrugada)]
        [TestCase(5f, DayPhase.Amanecer)]
        [TestCase(7f, DayPhase.Manana)]
        [TestCase(11.5f, DayPhase.Mediodia)]
        [TestCase(14f, DayPhase.Tarde)]
        [TestCase(17.99f, DayPhase.Tarde)]
        [TestCase(18f, DayPhase.Tardecita)]
        [TestCase(20.5f, DayPhase.Noche)]
        [TestCase(23.9f, DayPhase.Noche)]
        public void Phase_FollowsTheHour(float hour, DayPhase expected) => Assert.AreEqual(expected, DayPhases.Of(hour));

        [Test]
        public void Phase_WrapsOutOfRangeHours_AndEveryPhaseHasAName()
        {
            Assert.AreEqual(DayPhase.Noche, DayPhases.Of(-1f));
            Assert.AreEqual(DayPhase.Madrugada, DayPhases.Of(24f));
            foreach (DayPhase p in System.Enum.GetValues(typeof(DayPhase))) Assert.IsNotEmpty(DayPhases.NameOf(p));
            Assert.AreEqual("Tardecita", DayPhases.NameOf(DayPhase.Tardecita));
        }

        [Test]
        public void Clock_FormatsLikeAWatch()
        {
            Assert.AreEqual("17:42", DayPhases.Clock(17.7f));
            Assert.AreEqual("00:00", DayPhases.Clock(0f));
            Assert.AreEqual("23:59", DayPhases.Clock(23.9999f));
            Assert.AreEqual("01:00", DayPhases.Clock(25f));
            Assert.AreEqual("DÍA 03", DayPhases.Day(3));
            Assert.AreEqual("DÍA 01", DayPhases.Day(0));
        }

        [Test]
        public void Clock_MatchesTheGameClockFormat()
        {
            var c = new HuesoOxido.Survival.GameClock(9.5f, 2);
            Assert.AreEqual(c.Format(), DayPhases.Clock(c.Hour));
        }

        [TestCase(0f, "N")] [TestCase(22f, "N")] [TestCase(23f, "NE")] [TestCase(90f, "E")] [TestCase(135f, "SE")]
        [TestCase(180f, "S")] [TestCase(225f, "SO")] [TestCase(270f, "O")] [TestCase(315f, "NO")] [TestCase(359f, "N")]
        [TestCase(-90f, "O")] [TestCase(450f, "E")]
        public void Cardinal_EightWinds(float heading, string expected) => Assert.AreEqual(expected, Bearing.Cardinal(heading));

        [Test]
        public void Normalize_AndOffset_WrapAroundNorth()
        {
            Assert.AreEqual(350f, Bearing.Normalize(-10f), 1e-3f);
            Assert.AreEqual(10f, Bearing.Normalize(370f), 1e-3f);
            Assert.AreEqual(20f, Bearing.Offset(350f, 10f), 1e-3f);      // el norte esta 20 grados a la derecha
            Assert.AreEqual(-20f, Bearing.Offset(10f, 350f), 1e-3f);
            Assert.AreEqual(-90f, Bearing.Offset(90f, 0f), 1e-3f);
            Assert.AreEqual(180f, Mathf180(Bearing.Offset(0f, 180f)), 1e-3f);
        }

        static float Mathf180(float v) => System.Math.Abs(v);

        [Test]
        public void Label_ShowsCardinalAndThreeDigitDegrees()
        {
            Assert.AreEqual("NE 047°", Bearing.Label(47f));
            Assert.AreEqual("N 000°", Bearing.Label(0f));
            Assert.AreEqual("N 000°", Bearing.Label(359.6f));
            Assert.AreEqual("O 270°", Bearing.Label(-90f));
        }
    }
}
