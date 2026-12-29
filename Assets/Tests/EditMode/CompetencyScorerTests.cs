using NUnit.Framework;
using SafeGestures.Evaluation;

namespace SafeGestures.Tests
{
    public sealed class CompetencyScorerTests
    {
        [Test]
        public void PerfectRun_GivesFullMarksOnEveryCompetency()
        {
            var log = TestData.PerfectLog();
            var scenario = TestData.Scenario();
            Assert.AreEqual(20f, CompetencyScorer.Score(TestData.Reactivite(), log, scenario).score, 0.001f);
            Assert.AreEqual(30f, CompetencyScorer.Score(TestData.Precision(), log, scenario).score, 0.001f);
            Assert.AreEqual(30f, CompetencyScorer.Score(TestData.Ordre(), log, scenario).score, 0.001f);
            Assert.AreEqual(20f, CompetencyScorer.Score(TestData.Communication(), log, scenario).score, 0.001f);
        }

        [Test]
        public void SlowRecognition_HalvesTheRecognitionCriterion()
        {
            var log = TestData.PerfectLog();
            // Chrono mesuré depuis le passage en obstruction totale : 15 s (limite 10 s, < 20 s).
            log.events.Find(e => e.type == ScenarioEventType.ObstructionAssessed && e.text == CompetencyScorer.TotalTag).time = TestData.Onset + 15f;
            var score = CompetencyScorer.Score(TestData.Reactivite(), log, TestData.Scenario());
            Assert.AreEqual(3.5f + 7f + 6f, score.score, 0.001f);
            Assert.IsTrue(score.passed);
        }

        [Test]
        public void AlertTime_IsMeasuredFromObstructionRelief()
        {
            var log = TestData.PerfectLog();
            log.events.Find(e => e.type == ScenarioEventType.EmergencyNumberDialed).time = TestData.Relief + 45f; // 45 s : demi-points
            Assert.AreEqual(0.5f, CompetencyScorer.CriterionRatio(CompetencyScorer.AlertTime, log, TestData.Scenario()), 0.001f);
        }

        [Test]
        public void MissingPartialAssessment_BreaksOrderAndCommunication()
        {
            var log = TestData.PerfectLog();
            log.events.RemoveAll(e => e.type == ScenarioEventType.CoughEncouraged || (e.type == ScenarioEventType.ObstructionAssessed && e.text == CompetencyScorer.PartialTag));
            var scenario = TestData.Scenario();
            Assert.AreEqual(5f / 6f, CompetencyScorer.CriterionRatio(CompetencyScorer.Order, log, scenario), 0.001f);
            Assert.AreEqual(0f, CompetencyScorer.CriterionRatio(CompetencyScorer.EncourageCough, log, scenario), 0.001f);
        }

        [Test]
        public void WrongPlacementOnHalfTheGestures_HalvesPlacementPoints()
        {
            var log = new ScenarioEventLog();
            TestData.Gesture(log, ScenarioEventType.BackBlow, 1f, true, true, true);
            TestData.Gesture(log, ScenarioEventType.BackBlow, 2f, false, true, true);
            Assert.AreEqual(0.5f, CompetencyScorer.CriterionRatio(CompetencyScorer.Placement, log, TestData.Scenario()), 0.001f);
        }

        [Test]
        public void CountViolation_RemovesHalfOfTheCountCriterion()
        {
            var log = TestData.PerfectLog();
            log.AddError(ErrorCatalog.BackBlowCountExceeded, 9f, 1);
            Assert.AreEqual(0.5f, CompetencyScorer.CriterionRatio(CompetencyScorer.Count, log, TestData.Scenario()), 0.001f);
        }

        [Test]
        public void NoGestures_GivesZeroPrecisionAndFailsThreshold()
        {
            var log = new ScenarioEventLog();
            var score = CompetencyScorer.Score(TestData.Precision(), log, TestData.Scenario());
            Assert.AreEqual(0f, score.score);
            Assert.IsFalse(score.passed);
        }

        [Test]
        public void KeyboardCallWithIncompleteMessage_LosesVoiceAndMessagePoints()
        {
            var log = TestData.PerfectLog();
            log.events.Find(e => e.type == ScenarioEventType.EmergencyNumberDialed).viaVoice = false;
            log.events.RemoveAll(e => e.type == ScenarioEventType.MessageItemGiven && e.text == "gestes");
            var score = CompetencyScorer.Score(TestData.Communication(), log, TestData.Scenario());
            Assert.AreEqual(4f + 4f + 4f + 4f * 0.75f, score.score, 0.001f);
        }

        [Test]
        public void WrongFirstPartialAssessment_HalvesAssessmentEvenIfRetried()
        {
            var log = TestData.PerfectLog();
            log.events.Find(e => e.type == ScenarioEventType.ObstructionAssessed && e.text == CompetencyScorer.PartialTag).valid = false;
            TestData.Assess(log, CompetencyScorer.PartialTag, 6f, true);
            Assert.AreEqual(0.5f, CompetencyScorer.CriterionRatio(CompetencyScorer.Assessment, log, TestData.Scenario()), 0.001f);
        }

        [Test]
        public void HittingDuringPartialObstruction_CostsHalfOfAssessment()
        {
            var log = TestData.PerfectLog();
            log.AddError(ErrorCatalog.PartialGesture, 6f, 0);
            Assert.AreEqual(0.5f, CompetencyScorer.CriterionRatio(CompetencyScorer.Assessment, log, TestData.Scenario()), 0.001f);
        }

        [Test]
        public void TotalOnlyVariant_DoesNotRequirePartialSteps()
        {
            var scenario = TestData.Scenario();
            scenario.startsWithPartialObstruction = false;
            var log = TestData.PerfectLog();
            log.events.RemoveAll(e => e.type == ScenarioEventType.CoughEncouraged || (e.type == ScenarioEventType.ObstructionAssessed && e.text == CompetencyScorer.PartialTag));
            Assert.AreEqual(1f, CompetencyScorer.CriterionRatio(CompetencyScorer.Assessment, log, scenario), 0.001f);
            Assert.AreEqual(1f, CompetencyScorer.CriterionRatio(CompetencyScorer.EncourageCough, log, scenario), 0.001f);
            Assert.AreEqual(1f, CompetencyScorer.CriterionRatio(CompetencyScorer.Order, log, scenario), 0.001f);
        }

        [TestCase(5f, 10f, 1f)]
        [TestCase(10f, 10f, 1f)]
        [TestCase(18f, 10f, 0.5f)]
        [TestCase(25f, 10f, 0f)]
        [TestCase(-1f, 10f, 0f)]
        public void TimeRatio_FollowsTheThresholds(float time, float limit, float expected)
        {
            Assert.AreEqual(expected, CompetencyScorer.TimeRatio(time, limit), 0.0001f);
        }

        [Test]
        public void ScoreIsCappedAtCompetencyMaximum()
        {
            var inflated = TestData.Competency("ordre", 30, 18, ("order", 50));
            Assert.AreEqual(30f, CompetencyScorer.Score(inflated, TestData.PerfectLog(), TestData.Scenario()).score, 0.001f);
        }
    }
}
