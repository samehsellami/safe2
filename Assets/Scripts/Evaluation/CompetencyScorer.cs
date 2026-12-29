using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SafeGestures.Data;
using UnityEngine;

namespace SafeGestures.Evaluation
{
    /// <summary>
    /// Calcule les scores des 4 compétences (Réactivité 20, Précision 30, Ordre 30, Communication 20)
    /// — les chronos de reconnaissance et de première claque partent du passage en obstruction totale —
    /// à partir du journal d'événements. Chaque critère d'une CompetencyDefinition donne un ratio 0–1
    /// multiplié par ses points ; le score est plafonné au maximum de la compétence.
    /// </summary>
    public static class CompetencyScorer
    {
        // Identifiants de critères reconnus.
        public const string Assessment = "assessment";
        public const string EncourageCough = "encourage_cough";
        public const string RecognitionTime = "reco_time";
        public const string FirstBackBlowTime = "first_blow_time";
        public const string AlertTime = "alert_time";
        public const string Placement = "placement";
        public const string Force = "force";
        public const string Count = "count";
        public const string Release = "release";
        public const string Order = "order";
        public const string TalkVictim = "talk_victim";
        public const string Witness = "witness";
        public const string RegulatorMessage = "regulator_message";
        public const string VoiceCall = "voice_call";

        public static CompetencyScore Score(CompetencyDefinition definition, ScenarioEventLog log, ChokeScenarioDefinition scenario)
        {
            var result = new CompetencyScore
            {
                key = definition.key,
                label = definition.displayName,
                maxPoints = definition.maxPoints,
                passThreshold = definition.passThreshold
            };

            float total = 0f;
            var details = new StringBuilder();
            foreach (var criterion in definition.criteria)
            {
                if (criterion == null) continue;
                float ratio = Mathf.Clamp01(CriterionRatio(criterion.id, log, scenario));
                total += ratio * criterion.points;
                if (details.Length > 0) details.Append("; ");
                details.Append(criterion.id).Append('=').Append(ratio.ToString("0.00", CultureInfo.InvariantCulture));
            }

            result.score = Mathf.Clamp(total, 0f, definition.maxPoints);
            result.passed = result.score >= definition.passThreshold;
            result.details = details.ToString();
            return result;
        }

        /// <summary>Ratio 0–1 d'un critère. Un identifiant inconnu vaut 0 (et est signalé).</summary>
        public static float CriterionRatio(string criterionId, ScenarioEventLog log, ChokeScenarioDefinition scenario)
        {
            switch (criterionId)
            {
                case RecognitionTime:
                    return TimeRatio(SinceOnset(log, log.FirstTime(ScenarioEventType.ObstructionAssessed, e => e.text == TotalTag)), scenario.recognitionTimeLimit);
                case FirstBackBlowTime:
                    return TimeRatio(SinceOnset(log, log.FirstTime(ScenarioEventType.BackBlow)), scenario.firstBackBlowTimeLimit);
                case Assessment:
                {
                    // Première analyse de chaque type d'obstruction ; frapper pendant l'obstruction partielle coûte la moitié du critère.
                    int required = scenario.startsWithPartialObstruction ? 2 : 1;
                    int correct = 0;
                    if (scenario.startsWithPartialObstruction && FirstIsValid(log, PartialTag)) correct++;
                    if (FirstIsValid(log, TotalTag)) correct++;
                    return (float)correct / required - 0.5f * log.CountErrors(ErrorCatalog.PartialGesture);
                }
                case EncourageCough:
                    return !scenario.startsWithPartialObstruction || log.Any(ScenarioEventType.CoughEncouraged) ? 1f : 0f;
                case AlertTime:
                {
                    float relief = log.FirstTime(ScenarioEventType.ObstructionRelieved);
                    float dialed = log.FirstTime(ScenarioEventType.EmergencyNumberDialed);
                    if (relief < 0f || dialed < 0f) return 0f;
                    return TimeRatio(Mathf.Max(0f, dialed - relief), scenario.alertTimeLimit);
                }
                case Placement:
                    return GestureRatio(log, e => e.placementOk);
                case Force:
                    return GestureRatio(log, e => e.forceOk);
                case Count:
                {
                    int gestures = log.Count(ScenarioEventType.BackBlow) + log.Count(ScenarioEventType.AbdominalThrust);
                    if (gestures == 0) return 0f;
                    int violations = log.CountErrors(ErrorCatalog.BackBlowCountExceeded) + log.CountErrors(ErrorCatalog.HeimlichCountExceeded);
                    return 1f - 0.5f * violations;
                }
                case Release:
                {
                    int thrusts = log.Count(ScenarioEventType.AbdominalThrust);
                    if (thrusts == 0) return log.Count(ScenarioEventType.ObstructionRelieved) > 0 ? 1f : 0f; // expulsé par les claques seules
                    return (float)log.Count(ScenarioEventType.AbdominalThrust, e => e.releaseOk) / thrusts;
                }
                case Order:
                {
                    // Guide simplifié : si l'objet est sorti avec les claques seules, l'étape « compressions » n'est pas attendue.
                    var expected = new List<StepId>(ProcedureOrderValidator.SequenceFor(scenario.startsWithPartialObstruction));
                    if (log.Count(ScenarioEventType.AbdominalThrust) == 0 && log.Count(ScenarioEventType.ObstructionRelieved) > 0) expected.Remove(StepId.Heimlich);
                    return ProcedureOrderValidator.Validate(expected, ExtractSteps(log)).Ratio;
                }
                case TalkVictim:
                    return log.Any(ScenarioEventType.TalkedToVictim, e => e.valid) ? 1f : 0f;
                case Witness:
                    return log.Any(ScenarioEventType.WitnessInstructed, e => e.valid) ? 1f : 0f;
                case RegulatorMessage:
                {
                    int required = scenario.messageItems != null && scenario.messageItems.Count > 0 ? scenario.messageItems.Count : 4;
                    var given = new HashSet<string>();
                    foreach (var e in log.Events)
                        if (e.type == ScenarioEventType.MessageItemGiven && e.valid && !string.IsNullOrEmpty(e.text)) given.Add(e.text);
                    return (float)given.Count / required;
                }
                case VoiceCall:
                    return log.Any(ScenarioEventType.EmergencyNumberDialed, e => e.viaVoice) ? 1f : 0f;
                default:
                    Debug.LogWarning($"[CompetencyScorer] Critère inconnu « {criterionId} » : compté 0.");
                    return 0f;
            }
        }

        /// <summary>Première occurrence de chaque étape de la procédure, pour ProcedureOrderValidator.</summary>
        public static IEnumerable<StepOccurrence> ExtractSteps(ScenarioEventLog log)
        {
            float t;
            if ((t = log.FirstTime(ScenarioEventType.ObstructionAssessed, e => e.text == PartialTag)) >= 0f) yield return new StepOccurrence(StepId.Evaluer, t);
            if ((t = log.FirstTime(ScenarioEventType.ObstructionAssessed, e => e.text == TotalTag)) >= 0f) yield return new StepOccurrence(StepId.Reconnaitre, t);
            if ((t = log.FirstTime(ScenarioEventType.BackBlow)) >= 0f) yield return new StepOccurrence(StepId.Claques, t);
            if ((t = log.FirstTime(ScenarioEventType.AbdominalThrust)) >= 0f) yield return new StepOccurrence(StepId.Heimlich, t);
            if ((t = log.FirstTime(ScenarioEventType.EmergencyNumberDialed)) >= 0f) yield return new StepOccurrence(StepId.Alerter, t);
            if ((t = log.FirstTime(ScenarioEventType.BreathingChecked)) >= 0f) yield return new StepOccurrence(StepId.Surveiller, t);
        }

        public const string PartialTag = "partial";
        public const string TotalTag = "total";

        /// <summary>Temps écoulé depuis le passage en obstruction totale (début du scénario si absent) ; -1 si l'action n'a pas eu lieu.</summary>
        public static float SinceOnset(ScenarioEventLog log, float time)
        {
            if (time < 0f) return -1f;
            float onset = log.FirstTime(ScenarioEventType.TotalObstructionOnset);
            return Mathf.Max(0f, time - Mathf.Max(0f, onset));
        }

        private static bool FirstIsValid(ScenarioEventLog log, string tag)
        {
            var first = log.First(ScenarioEventType.ObstructionAssessed, e => e.text == tag);
            return first != null && first.valid;
        }

        /// <summary>1 si dans le délai, 0,5 si dans le double du délai, 0 sinon ou si l'action est absente (t &lt; 0).</summary>
        public static float TimeRatio(float time, float limit)
        {
            if (time < 0f) return 0f;
            if (time <= limit) return 1f;
            if (time <= 2f * limit) return 0.5f;
            return 0f;
        }

        private static float GestureRatio(ScenarioEventLog log, System.Func<ScenarioEvent, bool> predicate)
        {
            int total = 0, ok = 0;
            foreach (var e in log.Events)
            {
                if (e.type != ScenarioEventType.BackBlow && e.type != ScenarioEventType.AbdominalThrust) continue;
                total++;
                if (predicate(e)) ok++;
            }
            return total == 0 ? 0f : (float)ok / total;
        }
    }
}
