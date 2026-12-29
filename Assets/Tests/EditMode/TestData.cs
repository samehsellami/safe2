using System.Collections.Generic;
using SafeGestures.Data;
using SafeGestures.Evaluation;
using UnityEngine;

namespace SafeGestures.Tests
{
    /// <summary>Données de test identiques aux valeurs par défaut générées par DataAssetFactory.</summary>
    internal static class TestData
    {
        public static ChokeScenarioDefinition Scenario()
        {
            var s = ScriptableObject.CreateInstance<ChokeScenarioDefinition>();
            s.ResetMessageItemsToDefault();
            return s;
        }

        public static CompetencyDefinition Competency(string key, float max, float threshold, params (string id, float points)[] criteria)
        {
            var c = ScriptableObject.CreateInstance<CompetencyDefinition>();
            c.key = key;
            c.displayName = key;
            c.maxPoints = max;
            c.passThreshold = threshold;
            c.criteria = new List<CriterionDefinition>();
            foreach (var (id, points) in criteria) c.criteria.Add(new CriterionDefinition(id, id, points));
            return c;
        }

        public static CompetencyDefinition Reactivite() => Competency("reactivite", 20, 12, ("reco_time", 7), ("first_blow_time", 7), ("alert_time", 6));
        public static CompetencyDefinition Precision() => Competency("precision", 30, 18, ("assessment", 8), ("placement", 8), ("force", 6), ("count", 4), ("release", 4));
        public static CompetencyDefinition Ordre() => Competency("ordre", 30, 18, ("order", 30));
        public static CompetencyDefinition Communication() => Competency("communication", 20, 12, ("encourage_cough", 4), ("talk_victim", 4), ("witness", 4), ("regulator_message", 4), ("voice_call", 4));

        public static SharedScoreConfig ScoreConfig()
        {
            var cfg = ScriptableObject.CreateInstance<SharedScoreConfig>();
            cfg.competencies = new List<CompetencyDefinition> { Reactivite(), Precision(), Ordre(), Communication() };
            return cfg;
        }

        public const float Onset = 18f;
        public const float Relief = 38f;

        /// <summary>
        /// Journal d'un passage parfait : obstruction partielle bien évaluée (4 s), passage en totale à 18 s, analyse 3 s plus tard,
        /// 5 claques, 5 compressions, expulsion à 38 s, appel vocal 5 s après.
        /// </summary>
        public static ScenarioEventLog PerfectLog()
        {
            var log = new ScenarioEventLog();
            log.Add(ScenarioEventType.ScenarioStarted, 0f, 0);
            Assess(log, CompetencyScorer.PartialTag, 4f, true);
            log.Add(ScenarioEventType.CoughEncouraged, 4f, 0);
            log.Add(ScenarioEventType.TotalObstructionOnset, Onset, 1);
            log.Add(ScenarioEventType.WitnessInstructed, 19f, 1);
            Assess(log, CompetencyScorer.TotalTag, 21f, true);
            for (int i = 0; i < 5; i++) Gesture(log, ScenarioEventType.BackBlow, 23f + i, true, true, true);
            for (int i = 0; i < 5; i++) Gesture(log, ScenarioEventType.AbdominalThrust, 30f + 2f * i, true, true, true);
            log.Add(ScenarioEventType.ObstructionRelieved, Relief, 2);
            var dial = log.Add(ScenarioEventType.EmergencyNumberDialed, Relief + 5f, 3);
            dial.text = "15";
            dial.viaVoice = true;
            foreach (var id in new[] { "lieu", "victime", "etat", "gestes" }) log.Add(ScenarioEventType.MessageItemGiven, 46f, 3).text = id;
            log.Add(ScenarioEventType.BreathingChecked, 60f, 4);
            log.Add(ScenarioEventType.TalkedToVictim, 62f, 4);
            return log;
        }

        public static ScenarioEvent Assess(ScenarioEventLog log, string tag, float time, bool correct)
        {
            var e = log.Add(ScenarioEventType.ObstructionAssessed, time, tag == CompetencyScorer.PartialTag ? 0 : 1);
            e.text = tag;
            e.valid = correct;
            return e;
        }

        public static ScenarioEvent Gesture(ScenarioEventLog log, ScenarioEventType type, float time, bool placementOk, bool forceOk, bool releaseOk)
        {
            var e = log.Add(type, time, 1);
            e.placementOk = placementOk;
            e.forceOk = forceOk;
            e.releaseOk = releaseOk;
            e.valid = placementOk && forceOk && releaseOk;
            e.value = 0.6f;
            e.placement = placementOk ? 0.9f : 0.1f;
            return e;
        }
    }
}
