using System.Collections.Generic;
using SafeGestures.Data;
using SafeGestures.Evaluation;

namespace SafeGestures.Core
{
    /// <summary>
    /// Contrat implémenté par chaque scénario (étouffement, arrêt cardiaque…) pour être évalué par le moteur commun.
    /// Le scénario fournit les scores bruts par compétence, ses étapes et ses erreurs ;
    /// SharedScoreEngine applique les règles communes (plafonds, seuils, réussite).
    /// </summary>
    public interface IScenarioEvaluator
    {
        string ScenarioId { get; }
        float DurationSeconds { get; }
        CompetencyScore ScoreCompetency(CompetencyDefinition definition);
        IReadOnlyList<StepRecord> BuildSteps();
        IReadOnlyList<ErrorRecord> CollectErrors();
    }
}
