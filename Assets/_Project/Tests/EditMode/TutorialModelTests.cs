using HuesoOxido.Core;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class TutorialModelTests
    {
        [Test]
        public void StartsInactive_UntilStarted_ThenAdvancesInOrder()
        {
            var t = new TutorialModel();
            Assert.IsFalse(t.Active);
            Assert.IsFalse(t.Report(TutorialStep.Move));            // sin empezar no avanza
            t.Start();
            Assert.AreEqual(TutorialStep.Move, t.Current); Assert.AreEqual(1, t.Number);
            Assert.IsFalse(t.Report(TutorialStep.Dig));              // fuera de orden no cuenta
            Assert.IsTrue(t.Report(TutorialStep.Move));
            Assert.AreEqual(TutorialStep.Detector, t.Current); Assert.AreEqual(2, t.Number);
        }

        [Test]
        public void CompletesAfterAllSteps_AndFiresChanged()
        {
            var t = new TutorialModel(); int changes = 0; t.Changed += () => changes++;
            t.Start();
            for (var s = TutorialStep.Move; s != TutorialStep.Done; s++) Assert.IsTrue(t.Report(s), s.ToString());
            Assert.IsFalse(t.Active); Assert.AreEqual(TutorialModel.Total + 1, changes);
        }

        [Test]
        public void Skip_EndsItAtAnyStep()
        {
            var t = new TutorialModel(); t.Start(); t.Report(TutorialStep.Move);
            t.Skip();
            Assert.IsFalse(t.Active); Assert.IsFalse(t.Report(TutorialStep.Detector));
        }

        [Test]
        public void EveryStepHasAHintMentioningTheKeyWhenNeeded()
        {
            for (var s = TutorialStep.Move; s != TutorialStep.Done; s++) Assert.IsNotEmpty(TutorialModel.Hint(s, 3), s.ToString());
            StringAssert.Contains("3", TutorialModel.Hint(TutorialStep.Detector, 3));
        }
    }
}
