using System;
using SafeGestures.Data;
using SafeGestures.Evaluation;
using UnityEngine;

namespace SafeGestures.Core
{
    /// <summary>
    /// Moteur d'évaluation commun à tous les scénarios. Règle de réussite :
    /// score global ≥ SharedScoreConfig.globalPassScore ET aucune compétence sous son seuil.
    /// </summary>
    public sealed class SharedScoreEngine
    {
        private readonly SharedScoreConfig config;

        public SharedScoreEngine(SharedScoreConfig config)
        {
            this.config = config != null ? config : throw new ArgumentNullException(nameof(config));
            if (config.competencies == null || config.competencies.Count == 0)
                throw new ArgumentException("SharedScoreConfig ne contient aucune compétence.", nameof(config));
        }

        public SharedEvaluationModel Evaluate(IScenarioEvaluator evaluator, bool isReplay = false)
        {
            if (evaluator == null) throw new ArgumentNullException(nameof(evaluator));

            var model = new SharedEvaluationModel
            {
                scenarioId = evaluator.ScenarioId,
                duree = Mathf.Max(0f, evaluator.DurationSeconds),
                isReplay = isReplay
            };

            bool allAboveThreshold = true;
            float total = 0f;
            foreach (var definition in config.competencies)
            {
                if (definition == null) continue;
                var raw = evaluator.ScoreCompetency(definition) ?? new CompetencyScore();
                // Les règles communes priment sur ce que renvoie le scénario.
                var score = new CompetencyScore
                {
                    key = definition.key,
                    label = definition.displayName,
                    maxPoints = definition.maxPoints,
                    passThreshold = definition.passThreshold,
                    score = Mathf.Clamp(raw.score, 0f, definition.maxPoints),
                    details = raw.details
                };
                score.passed = score.score >= definition.passThreshold;
                allAboveThreshold &= score.passed;
                total += score.score;
                model.scoresParCompetence.Add(score);
            }

            model.scoreGlobal = total;
            model.passed = IsPassing(total, allAboveThreshold, config.globalPassScore);

            var steps = evaluator.BuildSteps();
            if (steps != null) model.steps.AddRange(steps);
            var errors = evaluator.CollectErrors();
            if (errors != null) model.erreurs.AddRange(errors);
            return model;
        }

        public static bool IsPassing(float total, bool allCompetenciesAboveThreshold, float globalPassScore) =>
            total >= globalPassScore && allCompetenciesAboveThreshold;
    }
}
