using UnityEngine;

namespace SafeGestures.Data
{
    public enum KpiComparison { AtLeast, AtMost }

    /// <summary>Indicateur de pilotage du dispositif de formation (complétion, rétention, remontée LMS…).</summary>
    [CreateAssetMenu(menuName = "SafeGestures/KPI Definition", fileName = "Kpi")]
    public sealed class KpiDefinition : ScriptableObject
    {
        public string kpiId = "completion";
        public string label = "Complétion";
        public float targetValue = 90f;
        [Tooltip("Unité affichée : %, /5…")]
        public string unit = "%";
        public KpiComparison comparison = KpiComparison.AtLeast;
        [TextArea] public string measurement = "Sessions terminées / sessions démarrées.";
    }
}
