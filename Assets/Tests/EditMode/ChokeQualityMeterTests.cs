using NUnit.Framework;
using SafeGestures.Evaluation;

namespace SafeGestures.Tests
{
    public sealed class ChokeQualityMeterTests
    {
        [Test]
        public void Empty_QualityIsZero()
        {
            Assert.AreEqual(0f, new ChokeQualityMeter().Quality);
        }

        [Test]
        public void PerfectGestures_QualityIsOne()
        {
            var meter = new ChokeQualityMeter();
            for (int i = 0; i < 5; i++) meter.Add(GestureKind.AbdominalThrust, i * 2f, 1f, 1f, 1f, QualityFeedback.Good);
            Assert.AreEqual(1f, meter.Quality, 0.0001f);
        }

        [Test]
        public void SlidingWindow_KeepsOnlyLastSamples()
        {
            var meter = new ChokeQualityMeter(window: 3);
            meter.Add(GestureKind.BackBlow, 0f, 0f, 0f, 0f, QualityFeedback.BadPlacement);
            for (int i = 1; i <= 3; i++) meter.Add(GestureKind.BackBlow, i, 1f, 1f, 1f, QualityFeedback.Good);
            Assert.AreEqual(3, meter.SampleCount);
            Assert.AreEqual(1f, meter.Quality, 0.0001f);
        }

        [Test]
        public void ThrustEveryTwoSeconds_IsThirtyPerMinute()
        {
            var meter = new ChokeQualityMeter();
            for (int i = 0; i < 4; i++) meter.Add(GestureKind.AbdominalThrust, 10f + 2f * i, 1f, 1f, 1f, QualityFeedback.Good);
            Assert.AreEqual(30f, meter.ThrustFrequencyPerMinute, 0.01f);
        }

        [Test]
        public void WeightsCombinePartialScores()
        {
            var meter = new ChokeQualityMeter(5, 0.35f, 0.35f, 0.30f);
            meter.Add(GestureKind.AbdominalThrust, 0f, 1f, 0f, 1f, QualityFeedback.TooWeak);
            Assert.AreEqual(0.65f, meter.Quality, 0.0001f);
            Assert.AreEqual(QualityFeedback.TooWeak, meter.LastFeedback);
        }

        [Test]
        public void VerdictOverload_ScoresBackBlowWithoutRhythm()
        {
            var meter = new ChokeQualityMeter();
            var sample = new GestureSample(ZoneType.Back, 0.5f, 0.8f, 3f);
            var verdict = new GestureVerdict { PlacementOk = true, ForceOk = true, ReleaseOk = true, RhythmOk = true, Rhythm01 = 0.1f, Valid = true };
            meter.Add(GestureKind.BackBlow, sample, verdict, 0.25f);
            Assert.AreEqual(1f, meter.RhythmScore, 0.0001f);
            Assert.AreEqual(0.8f, meter.PlacementScore, 0.0001f);
        }

        [Test]
        public void Classify_PrioritisesPlacementOverForce()
        {
            var v = new GestureVerdict { PlacementOk = false, ForceOk = false, ReleaseOk = true };
            Assert.AreEqual(QualityFeedback.BadPlacement, ChokeQualityMeter.Classify(v));
            v.PlacementOk = true;
            Assert.AreEqual(QualityFeedback.TooWeak, ChokeQualityMeter.Classify(v));
            v.ForceOk = true;
            v.TooFast = true;
            Assert.AreEqual(QualityFeedback.TooFast, ChokeQualityMeter.Classify(v));
        }
    }
}
