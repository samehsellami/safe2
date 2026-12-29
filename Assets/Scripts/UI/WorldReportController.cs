using SafeGestures.Evaluation;
using UnityEngine;
using UnityEngine.UIElements;

namespace SafeGestures.UI
{
    /// <summary>
    /// Rapport World Space : tableau mural de la salle de simulation (WorldReport.uxml rendu dans une RenderTexture)
    /// qui affiche, dès la fin du scénario, le score global, le verdict, les 4 compétences et les principaux points à revoir.
    /// </summary>
    public sealed class WorldReportController : MonoBehaviour
    {
        [SerializeField] private UIDocument document;
        [SerializeField] private int maxErrors = 5;

        private Label learner, total, verdict, hint;
        private VisualElement scoreList, errorList;

        private void OnEnable()
        {
            var root = document.rootVisualElement;
            learner = root.Q<Label>("report-learner");
            total = root.Q<Label>("report-total");
            verdict = root.Q<Label>("report-verdict");
            hint = root.Q<Label>("report-hint");
            scoreList = root.Q("report-score-list");
            errorList = root.Q("report-error-list");
            document.panelSettings.SetScreenToPanelSpaceFunction(_ => new Vector2(float.NaN, float.NaN));
        }

        public void Show(SharedEvaluationModel model, string learnerName, string continueHint)
        {
            learner.text = $"{learnerName} — durée {Mathf.RoundToInt(model.duree) / 60} min {Mathf.RoundToInt(model.duree) % 60:00} s" +
                           (model.isReplay ? " — rejeu d'entraînement" : string.Empty);
            total.text = $"{Mathf.RoundToInt(model.scoreGlobal)} / 100";
            verdict.text = model.passed ? "Réussi" : "Non validé : il faut au moins 70/100 et chaque compétence au seuil";
            verdict.EnableInClassList("report-verdict--ok", model.passed);
            verdict.EnableInClassList("report-verdict--ko", !model.passed);
            hint.text = continueHint;

            scoreList.Clear();
            foreach (var s in model.scoresParCompetence)
            {
                var row = new VisualElement();
                row.AddToClassList("report-row");
                var label = new Label(s.label);
                label.AddToClassList("report-row-label");
                var bar = new VisualElement();
                bar.AddToClassList("report-bar");
                var fill = new VisualElement();
                fill.AddToClassList("report-bar-fill");
                fill.EnableInClassList("report-bar-fill--low", !s.passed);
                fill.style.width = Length.Percent(100f * Mathf.Clamp01(s.score / Mathf.Max(1f, s.maxPoints)));
                bar.Add(fill);
                var value = new Label($"{Mathf.RoundToInt(s.score)}/{Mathf.RoundToInt(s.maxPoints)}");
                value.AddToClassList("report-row-value");
                row.Add(label);
                row.Add(bar);
                row.Add(value);
                scoreList.Add(row);
            }

            errorList.Clear();
            if (model.erreurs.Count == 0)
            {
                var ok = new Label("Aucune erreur relevée. Bravo !");
                ok.AddToClassList("report-ok");
                errorList.Add(ok);
                return;
            }
            for (int i = 0; i < model.erreurs.Count && i < maxErrors; i++)
            {
                var e = model.erreurs[i];
                var line = new Label($"{e.timestamp:0} s — {e.message}");
                line.AddToClassList("report-error");
                errorList.Add(line);
            }
            if (model.erreurs.Count > maxErrors)
            {
                var more = new Label($"… et {model.erreurs.Count - maxErrors} autre(s) : voir le débriefing détaillé.");
                more.AddToClassList("report-error");
                errorList.Add(more);
            }
        }
    }
}
