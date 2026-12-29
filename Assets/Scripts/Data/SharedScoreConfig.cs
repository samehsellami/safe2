using System.Collections.Generic;
using UnityEngine;

namespace SafeGestures.Data
{
    /// <summary>Configuration du moteur d'évaluation commun (SharedScoreEngine), partagée par tous les scénarios.</summary>
    [CreateAssetMenu(menuName = "SafeGestures/Shared Score Config", fileName = "SharedScoreConfig")]
    public sealed class SharedScoreConfig : ScriptableObject
    {
        [Tooltip("Score global minimal (sur 100) pour réussir.")]
        public float globalPassScore = 70f;
        [Tooltip("Compétences évaluées, dans l'ordre d'affichage.")]
        public List<CompetencyDefinition> competencies = new List<CompetencyDefinition>();

        [Header("Post-test")]
        [Range(0f, 1f)] public float postTestPassRatio = 0.8f;

        [Header("Attestation / Open Badge")]
        public string issuerName = "SafeGestures — Centre de formation";
        [Tooltip("URL de l'émetteur. Les assertions doivent être hébergées sous <issuerUrl>/assertions/ pour une vérification « hosted ».")]
        public string issuerUrl = "https://safegestures.example/badges";
        public string badgeName = "SafeGestures — Désobstruction des voies aériennes (adulte)";
        [TextArea] public string badgeDescription =
            "A réalisé en simulation la reconnaissance d'une obstruction totale, les claques dans le dos, les compressions abdominales, l'alerte et la surveillance (référentiel PSC1/SST).";

        public float MaxTotal
        {
            get
            {
                float total = 0f;
                foreach (var c in competencies) if (c != null) total += c.maxPoints;
                return total;
            }
        }
    }
}
