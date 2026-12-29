using System;
using System.Collections.Generic;
using NUnit.Framework;
using SafeGestures.Core;
using SafeGestures.Data;
using SafeGestures.Evaluation;
using SafeGestures.Scenario;
using UnityEngine;

namespace SafeGestures.Tests
{
    public sealed class SharedScoreEngineTests
    {
        /// <summary>Évaluateur factice : renvoie des scores fixés par clé de compétence.</summary>
        private sealed class FixedEvaluator : IScenarioEvaluator
        {
            private readonly Dictionary<string, float> scores;
            public FixedEvaluator(Dictionary<string, float> scores) { this.scores = scores; }
            public string ScenarioId => "fake";
            public float DurationSeconds => 100f;
            public CompetencyScore ScoreCompetency(CompetencyDefinition d) => new CompetencyScore { score = scores[d.key], details = "fixe" };
            public IReadOnlyList<StepRecord> BuildSteps() => new[] { new StepRecord { stepId = "Reconnaitre", completed = true } };
            public IReadOnlyList<ErrorRecord> CollectErrors() => new[] { new ErrorRecord { code = "X", timestamp = 1f } };
        }

        private static Dictionary<string, float> Scores(float r, float p, float o, float c) =>
            new Dictionary<string, float> { { "reactivite", r }, { "precision", p }, { "ordre", o }, { "communication", c } };

        [Test]
        public void AboveSeventyAndAllThresholds_Passes()
        {
            var model = new SharedScoreEngine(TestData.ScoreConfig()).Evaluate(new FixedEvaluator(Scores(16, 26, 26, 14)));
            Assert.AreEqual(82f, model.scoreGlobal, 0.001f);
            Assert.IsTrue(model.passed);
            Assert.AreEqual("fake", model.scenarioId);
            Assert.AreEqual(1, model.steps.Count);
            Assert.AreEqual(1, model.erreurs.Count);
        }

        [Test]
        public void OneCompetencyUnderThreshold_FailsEvenAboveSeventy()
        {
            var model = new SharedScoreEngine(TestData.ScoreConfig()).Evaluate(new FixedEvaluator(Scores(20, 30, 30, 10)));
            Assert.AreEqual(90f, model.scoreGlobal, 0.001f);
            Assert.IsFalse(model.passed);
            Assert.IsFalse(model.GetScore("communication").passed);
        }

        [Test]
        public void UnderSeventy_FailsEvenWithAllThresholds()
        {
            var model = new SharedScoreEngine(TestData.ScoreConfig()).Evaluate(new FixedEvaluator(Scores(12, 18, 18, 12)));
            Assert.AreEqual(60f, model.scoreGlobal, 0.001f);
            Assert.IsFalse(model.passed);
        }

        [Test]
        public void ScoresAreClampedToCompetencyBounds()
        {
            var model = new SharedScoreEngine(TestData.ScoreConfig()).Evaluate(new FixedEvaluator(Scores(99, -5, 30, 20)));
            Assert.AreEqual(20f, model.GetScore("reactivite").score);
            Assert.AreEqual(0f, model.GetScore("precision").score);
        }

        [Test]
        public void ReplayFlagIsPropagated()
        {
            var model = new SharedScoreEngine(TestData.ScoreConfig()).Evaluate(new FixedEvaluator(Scores(20, 30, 30, 20)), true);
            Assert.IsTrue(model.isReplay);
        }

        [Test]
        public void InvalidConfiguration_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new SharedScoreEngine(null));
            Assert.Throws<ArgumentException>(() => new SharedScoreEngine(ScriptableObject.CreateInstance<SharedScoreConfig>()));
        }

        [Test]
        public void ChokingEvaluator_OnPerfectLog_Scores100()
        {
            var evaluator = new ChokingScenarioEvaluator(TestData.PerfectLog(), TestData.Scenario(), 60f);
            var model = new SharedScoreEngine(TestData.ScoreConfig()).Evaluate(evaluator);
            Assert.AreEqual(100f, model.scoreGlobal, 0.001f);
            Assert.IsTrue(model.passed);
            Assert.AreEqual(6, model.steps.Count);
            Assert.IsTrue(model.steps.TrueForAll(s => s.completed && s.inExpectedOrder));
        }

        [Test]
        public void DefaultBarem_Totals100Points()
        {
            Assert.AreEqual(100f, TestData.ScoreConfig().MaxTotal, 0.001f);
        }
    }
}
