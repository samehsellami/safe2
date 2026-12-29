using NUnit.Framework;
using SafeGestures.Evaluation;

namespace SafeGestures.Tests
{
    public sealed class HeimlichValidatorTests
    {
        private static HeimlichValidator Create() => TestData.Scenario().CreateHeimlichValidator();

        /// <summary>Appui de <paramref name="hold"/> s qui commence à <paramref name="start"/>.</summary>
        private static GestureSample Thrust(float start, float hold = 0.6f, float placement = 0.9f, ZoneType zone = ZoneType.Abdomen) =>
            new GestureSample(zone, hold, placement, start + hold);

        [Test]
        public void OneThrustEveryTwoSeconds_IsValid()
        {
            var validator = Create();
            for (int i = 0; i < 5; i++)
            {
                var v = validator.Validate(Thrust(10f + 2f * i));
                Assert.IsTrue(v.Valid, $"compression {i + 1}");
            }
            Assert.IsTrue(validator.SeriesComplete);
        }

        [Test]
        public void ThrustsOneSecondApart_AreTooFast()
        {
            var validator = Create();
            validator.Validate(Thrust(0f, 0.5f));
            var v = validator.Validate(Thrust(1f, 0.5f));
            Assert.IsTrue(v.TooFast);
            Assert.IsFalse(v.RhythmOk);
            Assert.Less(v.Rhythm01, 1f);
        }

        [Test]
        public void ThrustsThreeSecondsApart_AreTooSlow()
        {
            var validator = Create();
            validator.Validate(Thrust(0f));
            Assert.IsTrue(validator.Validate(Thrust(3f)).TooSlow);
        }

        [Test]
        public void NoReleaseBetweenThrusts_IsDetected()
        {
            var validator = Create();
            validator.Validate(Thrust(0f, 1.8f));                // relâché à 1,8 s
            var v = validator.Validate(Thrust(2f, 0.6f));         // ré-appuyé 0,2 s après
            Assert.IsTrue(v.RhythmOk);
            Assert.IsFalse(v.ReleaseOk);
            Assert.IsFalse(v.Valid);
        }

        [Test]
        public void ShallowThrust_AndWrongZone_AreInvalid()
        {
            var validator = Create();
            Assert.IsFalse(validator.Validate(Thrust(0f, 0.2f)).ForceOk);
            Assert.IsFalse(validator.Validate(Thrust(2f, 0.6f, 0.9f, ZoneType.Back)).PlacementOk);
        }

        [Test]
        public void SixthThrust_ExceedsAndResetClearsRhythm()
        {
            var validator = Create();
            for (int i = 0; i < 5; i++) validator.Validate(Thrust(2f * i));
            Assert.IsTrue(validator.Validate(Thrust(10f)).CountExceeded);
            validator.ResetSeries();
            var first = validator.Validate(Thrust(60f));
            Assert.IsTrue(first.RhythmOk, "le premier geste d'une nouvelle série n'a pas de rythme imposé");
            Assert.AreEqual(1, first.SeriesCount);
        }
    }
}
