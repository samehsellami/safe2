using System;
using System.Collections.Generic;
using UnityEngine;

namespace SafeGestures.Data
{
    /// <summary>Critère élémentaire d'une compétence : son identifiant est interprété par CompetencyScorer.</summary>
    [Serializable]
    public sealed class CriterionDefinition
    {
        [Tooltip("Identifiant reconnu par CompetencyScorer (ex. reco_time, placement, order, voice_call).")]
        public string id;
        public string label;
        [Min(0f)] public float points;

        public CriterionDefinition() { }

        public CriterionDefinition(string id, string label, float points)
        {
            this.id = id; this.label = label; this.points = points;
        }
    }

    /// <summary>Compétence évaluée (Réactivité, Précision, Ordre, Communication) avec barème et seuil de réussite.</summary>
    [CreateAssetMenu(menuName = "SafeGestures/Competency Definition", fileName = "Competency")]
    public sealed class CompetencyDefinition : ScriptableObject
    {
        [Tooltip("Clé exportée dans scoresParCompetence (reactivite, precision, ordre, communication).")]
        public string key = "reactivite";
        public string displayName = "Réactivité";
        [TextArea] public string description;
        [Min(0f)] public float maxPoints = 20f;
        [Min(0f)] public float passThreshold = 12f;
        public List<CriterionDefinition> criteria = new List<CriterionDefinition>();
    }
}
