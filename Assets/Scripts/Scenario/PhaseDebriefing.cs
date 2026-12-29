using SafeGestures.Core;
using SafeGestures.Evaluation;

namespace SafeGestures.Scenario
{
    /// <summary>
    /// Clôture du scénario : journalise la fin, évalue la session via le moteur commun (SharedScoreEngine)
    /// et met le modèle normalisé à disposition du ScenarioController, qui charge la scène S04_Debriefing.
    /// </summary>
    public sealed class PhaseDebriefing : IScenarioPhase
    {
        public SharedEvaluationModel Result { get; private set; }

        public string Label => "Débriefing";
        public bool IsComplete => Result != null;

        public void Enter(ScenarioContext context)
        {
            context.LogEvent(ScenarioEventType.ScenarioEnded);
            context.Feedback.SetPhase(6, Label);
            context.Feedback.ShowInstruction("Scénario terminé", "Les secours ont pris le relais. Votre rapport s'affiche au mur.", "inst_fin");
            var evaluator = new ChokingScenarioEvaluator(context.Log, context.Definition, context.Now);
            Result = new SharedScoreEngine(context.ScoreConfig).Evaluate(evaluator, context.IsReplay);
        }

        /// <summary>L'évaluation est instantanée : rien à mettre à jour image par image.</summary>
        public void Tick(ScenarioContext context) { }

        /// <summary>Aucun abonnement à libérer.</summary>
        public void Exit(ScenarioContext context) { }

        /// <summary>Le débriefing n'est jamais sauté.</summary>
        public void FastForward(ScenarioContext context) { }
    }
}
