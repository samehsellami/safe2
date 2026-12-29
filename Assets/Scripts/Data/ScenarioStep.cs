using SafeGestures.Evaluation;
using UnityEngine;

namespace SafeGestures.Data
{
    /// <summary>Étape de procédure attendue, dans l'ordre (utilisée par ProcedureOrderValidator et le débriefing).</summary>
    [CreateAssetMenu(menuName = "SafeGestures/Scenario Step", fileName = "Step")]
    public sealed class ScenarioStep : ScriptableObject
    {
        public StepId stepId = StepId.Reconnaitre;
        public string label = "Reconnaître l'obstruction";
        [Min(0)] public int order;
        [TextArea] public string description;
        [Tooltip("Compétence principalement concernée.")]
        public string competencyKey = "ordre";
    }
}
