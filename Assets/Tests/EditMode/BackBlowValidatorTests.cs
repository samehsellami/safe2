using NUnit.Framework;
using SafeGestures.Evaluation;

namespace SafeGestures.Tests
{
    public sealed class BackBlowValidatorTests
    {
        private static BackBlowValidator Create() => TestData.Scenario().CreateBackBlowValidator();

        [Test]
        public void FirmBlowBetweenShoulderBlades_IsValid()
        {
            var v = Create().Validate(new GestureSample(ZoneType.Back, 0.6f, 0.9f, 1f));
            Assert.IsTrue(v.Valid);
            Assert.AreEqual(1f, v.Force01, 0.0001f);
            Assert.AreEqual(1, v.SeriesCount);
        }

        [Test]
        public void ShortPress_IsTooWeak()
        {
            var v = Create().Validate(new GestureSample(ZoneType.Back, 0.1f, 0.9f, 1f));
            Assert.IsFalse(v.ForceOk);
            Assert.IsFalse(v.Valid);
        }

        [Test]
        public void OffCentreOrWrongZone_IsBadPlacement()
        {
            var validator = Create();
            Assert.IsFalse(validator.Validate(new GestureSample(ZoneType.Back, 0.5f, 0.1f, 1f)).PlacementOk);
            Assert.IsFalse(validator.Validate(new GestureSample(ZoneType.Shoulder, 0.5f, 1f, 2f)).PlacementOk);
        }

        [Test]
        public void SixthBlow_ExceedsTheSeries()
        {
            var validator = Create();
            for (int i = 0; i < 5; i++) Assert.IsFalse(validator.Validate(new GestureSample(ZoneType.Back, 0.5f, 1f, i)).CountExceeded);
            Assert.IsTrue(validator.SeriesComplete);
            var sixth = validator.Validate(new GestureSample(ZoneType.Back, 0.5f, 1f, 6f));
            Assert.IsTrue(sixth.CountExceeded);
            Assert.IsFalse(sixth.Valid);
        }

        [Test]
        public void ResetSeries_StartsANewSeriesButKeepsTotal()
        {
            var validator = Create();
            for (int i = 0; i < 5; i++) validator.Validate(new GestureSample(ZoneType.Back, 0.5f, 1f, i));
            validator.ResetSeries();
            Assert.AreEqual(0, validator.SeriesCount);
            Assert.AreEqual(5, validator.TotalCount);
            Assert.IsFalse(validator.Validate(new GestureSample(ZoneType.Back, 0.5f, 1f, 9f)).CountExceeded);
        }
    }
}
