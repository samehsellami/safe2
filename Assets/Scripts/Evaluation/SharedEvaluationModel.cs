using System;
using System.Collections.Generic;

namespace SafeGestures.Evaluation
{
    /// <summary>Étape de procédure telle qu'elle apparaît dans le modèle d'évaluation normalisé.</summary>
    [Serializable]
    public sealed class StepRecord
    {
        public string stepId;
        public string label;
        public float timestamp;
        public bool completed;
        public bool inExpectedOrder;
    }

    /// <summary>Erreur horodatée (code normalisé + message pédagogique + phase à rejouer).</summary>
    [Serializable]
    public sealed class ErrorRecord
    {
        public string code;
        public float timestamp;
        public string message;
        public int phaseIndex;
    }

    /// <summary>Score d'une compétence.</summary>
    [Serializable]
    public sealed class CompetencyScore
    {
        public string key;
        public string label;
        public float score;
        public float maxPoints;
        public float passThreshold;
        public bool passed;
        public string details;
    }

    /// <summary>
    /// Structure de données normalisée commune à tous les scénarios :
    /// { scenarioId, steps[], scoresParCompetence, scoreGlobal, erreurs[] } (+ durée, réussite, rejeu).
    /// Produite par SharedScoreEngine, consommée par ResultExporter, LmsBridgeSCORM, LmsBridgeXAPI et DebriefingUI.
    /// </summary>
    [Serializable]
    public sealed class SharedEvaluationModel
    {
        public string scenarioId;
        public List<StepRecord> steps = new List<StepRecord>();
        public List<CompetencyScore> scoresParCompetence = new List<CompetencyScore>();
        public float scoreGlobal;
        public List<ErrorRecord> erreurs = new List<ErrorRecord>();
        /// <summary>Durée du scénario en secondes.</summary>
        public float duree;
        public bool passed;
        /// <summary>Vrai si la session est un rejeu d'erreur (entraînement, non transmis au LMS).</summary>
        public bool isReplay;

        public CompetencyScore GetScore(string key)
        {
            foreach (var s in scoresParCompetence)
                if (string.Equals(s.key, key, StringComparison.Ordinal)) return s;
            return null;
        }
    }
}
