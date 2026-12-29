using System.Collections.Generic;
using System.Linq;
using SafeGestures.Core;
using SafeGestures.Data;
using SafeGestures.Evaluation;

namespace SafeGestures.Scenario
{
    /// <summary>Implémentation de IScenarioEvaluator pour le scénario « Étouffement ».</summary>
    public sealed class ChokingScenarioEvaluator : IScenarioEvaluator
    {
        private static readonly Dictionary<StepId, string> DefaultLabels = new Dictionary<StepId, string>
        {
            { StepId.Evaluer, "Évaluer l'obstruction partielle" },
            { StepId.Reconnaitre, "Reconnaître l'obstruction totale" },
            { StepId.Claques, "Claques dans le dos" },
            { StepId.Heimlich, "Compressions abdominales" },
            { StepId.Alerter, "Alerter les secours" },
            { StepId.Surveiller, "Surveiller la victime" }
        };

        private readonly ScenarioEventLog log;
        private readonly ChokeScenarioDefinition scenario;

        public ChokingScenarioEvaluator(ScenarioEventLog log, ChokeScenarioDefinition scenario, float durationSeconds)
        {
            this.log = log;
            this.scenario = scenario;
            DurationSeconds = durationSeconds;
        }

        public string ScenarioId => scenario.scenarioId;
        public float DurationSeconds { get; }

        public CompetencyScore ScoreCompetency(CompetencyDefinition definition) => CompetencyScorer.Score(definition, log, scenario);

        public IReadOnlyList<StepRecord> BuildSteps()
        {
            var occurrences = CompetencyScorer.ExtractSteps(log).ToList();
            var expected = ProcedureOrderValidator.SequenceFor(scenario.startsWithPartialObstruction);
            var order = ProcedureOrderValidator.Validate(expected, occurrences);

            IEnumerable<(StepId id, string label)> steps = scenario.steps != null && scenario.steps.Count > 0
                ? scenario.steps.Where(s => s != null && expected.Contains(s.stepId)).OrderBy(s => s.order).Select(s => (s.stepId, s.label))
                : expected.Select(id => (id, DefaultLabels[id]));

            var records = new List<StepRecord>();
            foreach (var (id, label) in steps)
            {
                float t = -1f;
                foreach (var o in occurrences) if (o.Step == id) { t = o.Time; break; }
                bool completed = t >= 0f;
                records.Add(new StepRecord
                {
                    stepId = id.ToString(),
                    label = label,
                    timestamp = t,
                    completed = completed,
                    inExpectedOrder = completed && !order.OutOfOrder.Contains(id)
                });
            }
            return records;
        }

        public IReadOnlyList<ErrorRecord> CollectErrors()
        {
            var errors = new List<ErrorRecord>();
            foreach (var e in log.Events)
            {
                if (e.type != ScenarioEventType.Error) continue;
                errors.Add(new ErrorRecord
                {
                    code = e.text,
                    timestamp = e.time,
                    message = ErrorCatalog.Get(e.text).Message,
                    phaseIndex = e.phaseIndex
                });
            }
            return errors;
        }
    }
}
