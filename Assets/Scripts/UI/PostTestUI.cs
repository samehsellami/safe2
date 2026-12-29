using System.Linq;
using SafeGestures.Core;
using SafeGestures.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace SafeGestures.UI
{
    /// <summary>
    /// S05 — Post-test : 5 QCM, sans retour immédiat. À la validation : score, puis export final
    /// (JSON, SCORM 1.2, xAPI, attestation PDF et badge Open Badges si les seuils sont atteints).
    /// </summary>
    public sealed class PostTestUI : MonoBehaviour
    {
        [SerializeField] private UIDocument document;

        private GameManager gm;
        private PostTestDefinition test;
        private int[] answers;
        private int current;

        private VisualElement quizPanel, resultPanel;
        private Label counter, prompt, warning;
        private RadioButtonGroup group;
        private Button prevButton, nextButton, submitButton;

        private void Start()
        {
            gm = GameManager.EnsureExists();
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            test = gm.PostTest;
            answers = Enumerable.Repeat(-1, test.questions.Count).ToArray();

            var root = document.rootVisualElement;
            quizPanel = root.Q("quiz-panel");
            resultPanel = root.Q("result-panel");
            counter = root.Q<Label>("question-counter");
            prompt = root.Q<Label>("question-prompt");
            warning = root.Q<Label>("quiz-warning");
            group = root.Q<RadioButtonGroup>("answers-group");
            prevButton = root.Q<Button>("prev-button");
            nextButton = root.Q<Button>("next-button");
            submitButton = root.Q<Button>("submit-button");

            group.RegisterValueChangedCallback(evt => answers[current] = evt.newValue);
            prevButton.clicked += () => Show(current - 1);
            nextButton.clicked += () => Show(current + 1);
            submitButton.clicked += Submit;
            root.Q<Button>("home-button").clicked += () => gm.LoadScene(SceneNames.Accueil);

            resultPanel.style.display = DisplayStyle.None;
            Show(0);
        }

        private void Show(int index)
        {
            current = Mathf.Clamp(index, 0, test.questions.Count - 1);
            var q = test.questions[current];
            counter.text = $"Question {current + 1} / {test.questions.Count}";
            prompt.text = q.prompt;
            group.choices = q.options;
            group.SetValueWithoutNotify(answers[current]);
            prevButton.SetEnabled(current > 0);
            nextButton.style.display = current < test.questions.Count - 1 ? DisplayStyle.Flex : DisplayStyle.None;
            submitButton.style.display = current == test.questions.Count - 1 ? DisplayStyle.Flex : DisplayStyle.None;
            warning.text = string.Empty;
        }

        private void Submit()
        {
            int unanswered = answers.Count(a => a < 0);
            if (unanswered > 0)
            {
                warning.text = $"Répondez à toutes les questions ({unanswered} sans réponse).";
                return;
            }

            int correct = 0;
            for (int i = 0; i < test.questions.Count; i++)
                if (answers[i] == test.questions[i].correctIndex) correct++;

            float ratio = (float)correct / test.questions.Count;
            var result = new PostTestResult
            {
                testId = test.testId,
                correct = correct,
                total = test.questions.Count,
                ratio = ratio,
                passed = ratio >= gm.ScoreConfig.postTestPassRatio,
                answers = answers.ToList()
            };
            gm.Session.StorePostTest(result);
            var report = gm.SubmitFinalResults();

            quizPanel.style.display = DisplayStyle.None;
            resultPanel.style.display = DisplayStyle.Flex;
            var root = document.rootVisualElement;
            root.Q<Label>("result-score").text = $"Post-test : {correct} / {test.questions.Count}";
            root.Q<Label>("result-status").text = report.Summary;
            root.Q<Label>("result-files").text = report.FileList;
        }
    }
}
