using SafeGestures.Scenario;
using UnityEngine;
using UnityEngine.UIElements;

namespace SafeGestures.UI
{
    /// <summary>
    /// Panneau World Space au-dessus de la victime (WorldInstructions.uxml rendu dans une RenderTexture, quad orienté vers
    /// la caméra) : consigne de la phase, feedback coloré du dernier geste ou de la dernière erreur, compteurs
    /// claques / compressions, barre de qualité de la désobstruction et progression (vérification de la respiration).
    /// </summary>
    public sealed class WorldSpaceCanvasController : MonoBehaviour
    {
        private static readonly string[] LevelClasses = { "world-feedback--info", "world-feedback--success", "world-feedback--warning", "world-feedback--error" };

        [SerializeField] private UIDocument document;
        [SerializeField] private Renderer quadRenderer;
        [Tooltip("Cible suivie (racine de la victime).")]
        [SerializeField] private Transform follow;
        [SerializeField] private Vector3 offset = new Vector3(0f, 2.3f, 0f);
        [SerializeField] private float feedbackDuration = 3f;

        private Label title, body, feedback, counters;
        private VisualElement panel, progressRow, progressFill, gestures, qualityFill;
        private IVisualElementScheduledItem feedbackHide;
        private Camera cam;

        private void OnEnable()
        {
            var root = document.rootVisualElement;
            panel = root.Q("world-panel");
            title = root.Q<Label>("world-title");
            body = root.Q<Label>("world-body");
            feedback = root.Q<Label>("world-feedback");
            counters = root.Q<Label>("world-counters");
            gestures = root.Q("world-gestures");
            qualityFill = root.Q("world-quality-fill");
            progressRow = root.Q("world-progress");
            progressFill = root.Q("world-progress-fill");
            feedback.style.display = DisplayStyle.None;
            progressRow.style.display = DisplayStyle.None;
            gestures.style.display = DisplayStyle.None;
            // Panneau purement informatif : il ne doit jamais intercepter la souris destinée au HUD.
            document.panelSettings.SetScreenToPanelSpaceFunction(_ => new Vector2(float.NaN, float.NaN));
        }

        public void Show(string titleText, string bodyText)
        {
            title.text = titleText;
            body.text = bodyText;
            panel.style.display = DisplayStyle.Flex;
            if (quadRenderer) quadRenderer.enabled = true;
        }

        /// <summary>Feedback du dernier geste ou de la dernière erreur, coloré selon le niveau (info, succès, orange, rouge).</summary>
        public void ShowFeedback(FeedbackLevel level, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            feedback.text = text;
            for (int i = 0; i < LevelClasses.Length; i++) feedback.EnableInClassList(LevelClasses[i], i == (int)level);
            feedback.style.display = DisplayStyle.Flex;
            feedbackHide?.Pause();
            feedbackHide = feedback.schedule.Execute(() => feedback.style.display = DisplayStyle.None).StartingIn((long)(feedbackDuration * 1000f));
        }

        public void SetGestureFeedbackVisible(bool visible) => gestures.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        public void SetCounters(int blows, int maxBlows, int thrusts, int maxThrusts) =>
            counters.text = $"Claques {Mathf.Min(blows, maxBlows)}/{maxBlows}    Compressions {Mathf.Min(thrusts, maxThrusts)}/{maxThrusts}";

        public void SetQuality(float quality01)
        {
            float q = Mathf.Clamp01(quality01);
            qualityFill.style.width = Length.Percent(q * 100f);
            qualityFill.EnableInClassList("world-quality-fill--low", q < 0.4f);
            qualityFill.EnableInClassList("world-quality-fill--mid", q >= 0.4f && q < 0.7f);
        }

        public void SetProgress(float value01)
        {
            progressRow.style.display = DisplayStyle.Flex;
            progressFill.style.width = Length.Percent(Mathf.Clamp01(value01) * 100f);
        }

        public void HideProgress() => progressRow.style.display = DisplayStyle.None;

        private void LateUpdate()
        {
            if (follow) transform.position = follow.position + offset;
            if (!cam) cam = Camera.main;
            if (!cam) return;
            Vector3 away = transform.position - cam.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }
    }
}
