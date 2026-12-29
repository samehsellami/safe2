using System;
using System.Collections.Generic;
using SafeGestures.Evaluation;
using UnityEngine;

namespace SafeGestures.Data
{
    public enum ReliefOutcome
    {
        /// <summary>Après désobstruction, la victime reste consciente, affaiblie (à genoux) : surveillance + réconfort.</summary>
        Conscious,
        /// <summary>Variante : la victime perd connaissance mais respire > PLS obligatoire avant de s'éloigner.</summary>
        UnconsciousBreathing
    }

    /// <summary>Élément du message structuré transmis au régulateur (lieu, victime, état, gestes).</summary>
    [Serializable]
    public sealed class MessageItemDefinition
    {
        public string id = "lieu";
        public string label = "Lieu";
        public string correctText;
        [Tooltip("Texte correct si la victime est inconsciente (variante). Vide = même texte.")]
        public string correctTextUnconscious;
        public string wrongText;

        public string CorrectFor(ReliefOutcome outcome) =>
            outcome == ReliefOutcome.UnconsciousBreathing && !string.IsNullOrEmpty(correctTextUnconscious)
                ? correctTextUnconscious
                : correctText;
    }

    /// <summary>Paramètres du scénario imposé « Étouffement » (adulte conscient, obstruction totale).</summary>
    [CreateAssetMenu(menuName = "SafeGestures/Choke Scenario Definition", fileName = "ChokeScenarioDefinition")]
    public sealed class ChokeScenarioDefinition : ScriptableObject
    {
        [Header("Identité")]
        public string scenarioId = "choking_adult";
        public string title = "Étouffement — obstruction totale des voies aériennes (adulte)";
        public List<ScenarioStep> steps = new List<ScenarioStep>();

        [Header("Évaluation de l'obstruction")]
        [Tooltip("Le scénario commence par une obstruction partielle (la victime tousse) qui devient totale.")]
        public bool startsWithPartialObstruction = true;
        [Tooltip("Durée de l'obstruction partielle avant qu'elle ne devienne totale (s).")]
        public float partialDuration = 18f;

        [Header("Réactivité (secondes, depuis le passage en obstruction totale)")]
        [Tooltip("Analyse « obstruction totale » attendue avant ce délai.")]
        public float recognitionTimeLimit = 10f;
        [Tooltip("Première claque attendue avant ce délai.")]
        public float firstBackBlowTimeLimit = 15f;
        [Tooltip("Appel des secours attendu avant ce délai après l'expulsion de l'objet.")]
        public float alertTimeLimit = 30f;

        [Header("Positionnement")]
        [Tooltip("Durée maximale tolérée devant la victime avant le message « Placez-vous derrière la victime ».")]
        public float frontTolerance = 3f;
        [Tooltip("Distance en deçà de laquelle l'apprenant est considéré « devant » ou « derrière » la victime.")]
        public float proximityDistance = 2f;
        [Tooltip("Distance maximale à l'ancre arrière pour verrouiller la position (clic droit).")]
        public float lockDistance = 1.4f;
        [Tooltip("Au-delà de cette distance, l'apprenant a quitté la victime.")]
        public float leaveDistance = 3.5f;

        [Header("Claques dans le dos")]
        public int maxBackBlowsPerSeries = 5;
        public float backBlowMinHold = 0.25f;
        public float backBlowFirmHold = 0.6f;
        [Range(0f, 1f)] public float backBlowMinPlacement = 0.35f;

        [Header("Compressions abdominales (Heimlich)")]
        public int maxThrustsPerSeries = 5;
        public float thrustMinHold = 0.4f;
        public float thrustDeepHold = 0.9f;
        [Tooltip("Rythme imposé : 1 compression toutes les N secondes.")]
        public float thrustInterval = 2f;
        public float thrustIntervalTolerance = 0.6f;
        [Tooltip("Temps minimal de relâchement entre deux compressions (retour complet).")]
        public float thrustMinRelease = 0.4f;
        [Range(0f, 1f)] public float thrustMinPlacement = 0.35f;
        [Tooltip("Nombre de compressions valides (cumulées) déclenchant l'expulsion de l'objet (scénario imposé).")]
        public int validThrustsForRelief = 5;

        [Header("Issue et surveillance")]
        public ReliefOutcome reliefOutcome = ReliefOutcome.Conscious;
        [Tooltip("Durée de vérification de la respiration (touche E maintenue).")]
        public float breathingCheckDuration = 10f;
        public float breathingCheckDistance = 1.6f;

        [Header("Message au régulateur")]
        public List<MessageItemDefinition> messageItems = new List<MessageItemDefinition>();

        public BackBlowValidator CreateBackBlowValidator() =>
            new BackBlowValidator(maxBackBlowsPerSeries, backBlowMinHold, backBlowFirmHold, backBlowMinPlacement);

        public HeimlichValidator CreateHeimlichValidator() =>
            new HeimlichValidator(maxThrustsPerSeries, thrustMinHold, thrustDeepHold, thrustInterval,
                thrustIntervalTolerance, thrustMinRelease, thrustMinPlacement);

        /// <summary>Valeurs par défaut du message structuré (appelée par l'usine d'assets et les tests).</summary>
        public void ResetMessageItemsToDefault()
        {
            messageItems = new List<MessageItemDefinition>
            {
                new MessageItemDefinition { id = "lieu", label = "Lieu",
                    correctText = "Hôpital SafeGestures, 2e étage, salle de simulation 3",
                    wrongText = "Je ne sais pas trop où je suis" },
                new MessageItemDefinition { id = "victime", label = "Victime",
                    correctText = "Un adulte d'environ 40 ans",
                    wrongText = "Un enfant en bas âge" },
                new MessageItemDefinition { id = "etat", label = "État",
                    correctText = "S'est étouffé, l'objet est sorti ; conscient, il respire mais reste affaibli",
                    correctTextUnconscious = "S'est étouffé, l'objet est sorti ; a perdu connaissance mais respire",
                    wrongText = "Il va bien, il n'a besoin de rien" },
                new MessageItemDefinition { id = "gestes", label = "Gestes effectués",
                    correctText = "5 claques dans le dos puis compressions abdominales, objet expulsé",
                    wrongText = "Je lui ai donné un verre d'eau" }
            };
        }
    }
}
