using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SafeGestures.Data;
using SafeGestures.Evaluation;
using SafeGestures.Scenario;
using UnityEngine;
using UnityEngine.TestTools;

namespace SafeGestures.Tests
{
    /// <summary>Parcours P1 > P5 > débriefing sur une victime factice, piloté par des gestes scriptés.</summary>
    public sealed class ScenarioFlowTests
    {
        private ChokeScenarioDefinition definition;
        private SharedScoreConfig scoreConfig;
        private FakeChokeTarget target;
        private ManualClock clock;
        private ScriptedGestures gestures;
        private FakePose pose;
        private RecordingFeedback feedback;
        private FakeRescueCall rescue;
        private ImmediateSequencer sequences;
        private ScenarioContext context;
        private ScenarioRunner runner;
        private SharedEvaluationModel result;

        [SetUp]
        public void SetUp()
        {
            definition = ScriptableObject.CreateInstance<ChokeScenarioDefinition>();
            definition.ResetMessageItemsToDefault();
            scoreConfig = ScriptableObject.CreateInstance<SharedScoreConfig>();
            scoreConfig.competencies = new List<CompetencyDefinition>
            {
                Competency("reactivite", 20, 12, ("reco_time", 7), ("first_blow_time", 7), ("alert_time", 6)),
                Competency("precision", 30, 18, ("placement", 10), ("force", 8), ("count", 6), ("release", 6)),
                Competency("ordre", 30, 18, ("order", 30)),
                Competency("communication", 20, 12, ("talk_victim", 5), ("witness", 5), ("regulator_message", 5), ("voice_call", 5))
            };
            target = FakeChokeTarget.Create();
            clock = new ManualClock();
            gestures = new ScriptedGestures(clock);
            pose = new FakePose { Position = new Vector3(0f, 0f, 2f) }; // devant la victime (qui regarde +Z)
            feedback = new RecordingFeedback();
            rescue = new FakeRescueCall();
            sequences = new ImmediateSequencer();
            result = null;
        }

        [TearDown]
        public void TearDown()
        {
            if (target) Object.Destroy(target.gameObject);
        }

        private static CompetencyDefinition Competency(string key, float max, float threshold, params (string id, float points)[] criteria)
        {
            var c = ScriptableObject.CreateInstance<CompetencyDefinition>();
            c.key = key;
            c.maxPoints = max;
            c.passThreshold = threshold;
            foreach (var (id, points) in criteria) c.criteria.Add(new CriterionDefinition(id, id, points));
            return c;
        }

        private void StartRunner(int phase = 0, bool replay = false)
        {
            context = new ScenarioContext(definition, scoreConfig, clock, gestures, pose, target, feedback, rescue, sequences);
            runner = new ScenarioRunner(context);
            runner.Completed += model => result = model;
            runner.Start(phase, replay);
        }

        private IEnumerator Tick(float time)
        {
            clock.Now = time;
            runner.Tick();
            yield return null;
        }

        [UnityTest]
        public IEnumerator FullScenario_PartialThenTotal_PerfectRunScores100()
        {
            StartRunner();
            yield return Tick(0.5f);
            Assert.AreEqual(0, runner.PhaseIndex, "P1 Évaluation");
            Assert.IsTrue(target.partial, "la victime commence par une obstruction partielle");
            Assert.IsFalse(target.IsChoking);
            CollectionAssert.Contains(sequences.Played, SequenceId.PartialObstruction);

            // P1 : consigne au témoin, interpellation, analyse « partielle » : encourager la toux.
            clock.Now = 1.5f;
            gestures.Press(ZoneType.Witness, 0.1f);
            clock.Now = 3f;
            gestures.Press(ZoneType.Shoulder, 0.1f);
            Assert.IsTrue(context.Log.Any(ScenarioEventType.CoughEncouraged));
            yield return Tick(10f);
            Assert.AreEqual(0, runner.PhaseIndex, "l'obstruction reste partielle pendant partialDuration");

            // P2 : passage en obstruction totale, analyse, placement derrière.
            yield return Tick(definition.partialDuration + 0.1f);
            Assert.AreEqual(1, runner.PhaseIndex, "P2 Reconnaissance");
            Assert.IsTrue(target.IsChoking);
            float onset = clock.Now;
            pose.Position = new Vector3(0f, 0f, -0.7f);
            gestures.Lock(true);
            Assert.IsTrue(pose.IsLocked);
            clock.Now = onset + 2f;
            gestures.Press(ZoneType.Shoulder, 0.1f);
            yield return Tick(onset + 2.1f);
            Assert.AreEqual(2, runner.PhaseIndex, "P3 Désobstruction");

            // P3 : 5 claques fermes, puis 5 compressions toutes les 2 s → expulsion.
            for (int i = 0; i < 5; i++)
            {
                clock.Now = onset + 4f + i;
                gestures.Press(ZoneType.Back, 0.5f);
            }
            Assert.AreEqual(5, target.backBlows);
            Assert.IsFalse(target.relieved, "les claques n'expulsent pas l'objet (scénario imposé)");
            for (int i = 0; i < 5; i++)
            {
                clock.Now = onset + 10.6f + 2f * i;
                gestures.Press(ZoneType.Abdomen, 0.6f);
            }
            Assert.IsTrue(target.relieved);
            CollectionAssert.Contains(sequences.Played, SequenceId.Relief);
            float relief = clock.Now;
            yield return Tick(relief + 0.5f);
            Assert.AreEqual(3, runner.PhaseIndex, "P4 Alerte");
            Assert.AreEqual(ReliefOutcome.Conscious, target.recovery);
            Assert.IsFalse(pose.IsLocked);

            // P4 : commande vocale puis message complet au régulateur.
            clock.Now = relief + 4f;
            gestures.Voice("call_15");
            Assert.IsTrue(rescue.IsConnected);
            rescue.GiveCompleteMessage(definition.messageItems);
            yield return Tick(relief + 8f);
            Assert.AreEqual(4, runner.PhaseIndex, "P5 Surveillance");
            Assert.IsTrue(target.breathingVisible);

            // P5 : respiration 10 s en regardant le visage, parole rassurante, arrivée des secours, raccrocher.
            gestures.AimedZone = ZoneType.Head;
            gestures.IsCheckHeld = true;
            gestures.CheckHoldDuration = 10f;
            yield return Tick(relief + 19f);
            gestures.ReleaseCheck();
            clock.Now = relief + 20f;
            gestures.Press(ZoneType.Head, 0.1f);
            yield return Tick(relief + 21f);
            Assert.IsTrue(rescue.RescueArrived);
            clock.Now = relief + 28f;
            rescue.HangUp();
            yield return Tick(relief + 28.1f);
            yield return Tick(relief + 28.2f);

            Assert.IsNotNull(result, "le débriefing a produit le modèle d'évaluation");
            Assert.IsTrue(runner.IsFinished);
            Assert.AreEqual(100f, result.scoreGlobal, 0.01f, string.Join(" | ", result.scoresParCompetence.ConvertAll(s => s.key + "=" + s.score + " (" + s.details + ")")));
            Assert.IsTrue(result.passed);
            Assert.IsEmpty(result.erreurs);
        }

        [UnityTest]
        public IEnumerator PartialObstruction_HittingIsAnErrorAndDoesNothing()
        {
            StartRunner();
            yield return Tick(1f);
            pose.Position = new Vector3(0f, 0f, -0.6f);
            clock.Now = 2f;
            gestures.Press(ZoneType.Back, 0.5f);
            Assert.AreEqual(1, context.Log.CountErrors(ErrorCatalog.PartialGesture));
            Assert.AreEqual(0, target.backBlows, "aucune claque n'est appliquée pendant l'obstruction partielle");
            Assert.IsTrue(feedback.Messages.Exists(m => m.level == FeedbackLevel.Error));
        }

        [UnityTest]
        public IEnumerator WrongPartialAssessment_IsLoggedAndCanBeCorrected()
        {
            StartRunner();
            yield return Tick(1f);
            feedback.AutoChoice = 1; // « claques tout de suite »
            clock.Now = 2f;
            gestures.Press(ZoneType.Shoulder, 0.1f);
            Assert.AreEqual(1, context.Log.CountErrors(ErrorCatalog.WrongAssessmentPartial));
            feedback.AutoChoice = 0;
            clock.Now = 4f;
            gestures.Press(ZoneType.Shoulder, 0.1f);
            Assert.IsTrue(context.Log.Any(ScenarioEventType.CoughEncouraged));
        }

        [UnityTest]
        public IEnumerator StandingInFrontMoreThan3s_RaisesPositionFront()
        {
            StartRunner(1, true);
            yield return Tick(0.5f);
            yield return Tick(2f);
            Assert.AreEqual(0, context.Log.CountErrors(ErrorCatalog.PositionFront));
            yield return Tick(4f);
            Assert.AreEqual(1, context.Log.CountErrors(ErrorCatalog.PositionFront));
            Assert.IsTrue(feedback.Messages.Exists(m => m.text == "Placez-vous derrière la victime."));
        }

        [UnityTest]
        public IEnumerator HeimlichBeforeBackBlows_IsAnOrderError()
        {
            StartRunner(2, true);
            yield return Tick(1f);
            pose.Position = new Vector3(0f, 0f, -0.6f);
            gestures.Lock(true);
            clock.Now = 2f;
            gestures.Press(ZoneType.Abdomen, 0.6f);
            Assert.AreEqual(1, context.Log.CountErrors(ErrorCatalog.HeimlichBeforeBackBlows));
            Assert.IsFalse(target.relieved);
        }

        [UnityTest]
        public IEnumerator UnconsciousVariant_LeavingWithoutPls_RaisesRedWarning()
        {
            definition.reliefOutcome = ReliefOutcome.UnconsciousBreathing;
            StartRunner(3, true);
            yield return Tick(1f);
            Assert.AreEqual(3, runner.PhaseIndex);
            Assert.IsTrue(target.IsUnconscious);

            pose.Position = new Vector3(0f, 0f, -6f);
            yield return Tick(2f);
            Assert.AreEqual(1, context.Log.CountErrors(ErrorCatalog.LeftWithoutPls));
            Assert.IsTrue(feedback.Messages.Exists(m => m.level == FeedbackLevel.Error));

            pose.Position = new Vector3(0f, 0f, -0.6f);
            yield return Tick(3f);
            clock.Now = 4f;
            gestures.Press(ZoneType.Shoulder, 0.1f);
            Assert.IsTrue(target.IsInRecoveryPosition);
            pose.Position = new Vector3(0f, 0f, -6f);
            yield return Tick(5f);
            Assert.AreEqual(1, context.Log.CountErrors(ErrorCatalog.LeftWithoutPls), "après la PLS, s'éloigner n'est plus l'erreur rouge");
            Assert.AreEqual(1, context.Log.CountErrors(ErrorCatalog.LeftVictim));
        }

        [UnityTest]
        public IEnumerator HangingUpBeforeRescueArrival_IsRefused()
        {
            StartRunner(4, true);
            yield return Tick(1f);
            Assert.AreEqual(4, runner.PhaseIndex);
            rescue.HangUp();
            yield return Tick(2f);
            Assert.AreEqual(1, context.Log.CountErrors(ErrorCatalog.HungUpEarly));
            Assert.AreEqual(4, runner.PhaseIndex, "la phase de surveillance continue");
        }
    }
}
