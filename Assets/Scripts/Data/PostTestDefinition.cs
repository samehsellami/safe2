using System;
using System.Collections.Generic;
using UnityEngine;

namespace SafeGestures.Data
{
    [Serializable]
    public sealed class PostTestQuestion
    {
        public string id;
        [TextArea] public string prompt;
        public List<string> options = new List<string>();
        public int correctIndex;
        [TextArea] public string explanation;
    }

    /// <summary>QCM de post-test (affichés sans correction immédiate).</summary>
    [CreateAssetMenu(menuName = "SafeGestures/Post Test Definition", fileName = "PostTest")]
    public sealed class PostTestDefinition : ScriptableObject
    {
        public string testId = "choking_adult_posttest";
        public List<PostTestQuestion> questions = new List<PostTestQuestion>();

        /// <summary>Contenu par défaut, conforme aux recommandations PSC1 (obstruction totale des voies aériennes de l'adulte).</summary>
        public void ResetToDefault()
        {
            questions = new List<PostTestQuestion>
            {
                new PostTestQuestion
                {
                    id = "q1",
                    prompt = "Un adulte porte les mains à sa gorge, ne peut plus parler, ni tousser, ni respirer. Il s'agit :",
                    options = new List<string> { "D'une obstruction partielle des voies aériennes", "D'une obstruction totale des voies aériennes", "D'une crise d'asthme", "D'un malaise cardiaque" },
                    correctIndex = 1,
                    explanation = "Impossibilité de parler, tousser et respirer : obstruction totale, urgence vitale."
                },
                new PostTestQuestion
                {
                    id = "q2",
                    prompt = "Face à un adulte conscient en obstruction totale, le premier geste est :",
                    options = new List<string> { "L'allonger en PLS", "Lui donner à boire", "Donner jusqu'à 5 claques vigoureuses dans le dos", "Pratiquer immédiatement des compressions thoraciques" },
                    correctIndex = 2,
                    explanation = "Victime penchée en avant, jusqu'à 5 claques dans le dos."
                },
                new PostTestQuestion
                {
                    id = "q3",
                    prompt = "Les claques dans le dos se donnent :",
                    options = new List<string> { "Avec le poing, au milieu du dos", "Avec le talon de la main, entre les omoplates", "Du bout des doigts, sur la nuque", "Avec la paume, sur le bas du dos" },
                    correctIndex = 1,
                    explanation = "Talon de la main, entre les deux omoplates, victime penchée vers l'avant."
                },
                new PostTestQuestion
                {
                    id = "q4",
                    prompt = "Si les claques dans le dos sont inefficaces :",
                    options = new List<string> { "On attend que la victime se calme", "On pratique jusqu'à 5 compressions abdominales, poing au creux de l'estomac", "On recommence indéfiniment les claques", "On tape plus fort sur la poitrine" },
                    correctIndex = 1,
                    explanation = "Poing au creux de l'estomac, au-dessus du nombril et sous le sternum, tirer franchement vers soi et vers le haut ; alterner avec les claques."
                },
                new PostTestQuestion
                {
                    id = "q5",
                    prompt = "Après la désobstruction, la victime est consciente et respire. Vous devez :",
                    options = new List<string> { "La laisser repartir, tout va bien", "L'installer dans la position où elle se sent le mieux, la réconforter, alerter (15) et la surveiller", "La mettre en PLS", "Lui faire pratiquer un effort pour vérifier qu'elle récupère" },
                    correctIndex = 1,
                    explanation = "Installation confortable, réconfort, alerte et surveillance : un avis médical est nécessaire après des compressions abdominales."
                }
            };
        }
    }
}
