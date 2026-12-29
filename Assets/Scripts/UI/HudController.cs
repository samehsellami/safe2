using System;
using System.Collections.Generic;
using SafeGestures.Core;
using SafeGestures.Input;
using SafeGestures.Scenario;
using UnityEngine;
using UnityEngine.UIElements;

namespace SafeGestures.UI
{
    /// <summary>
    /// HUD écran (UI Toolkit, HUD.uxml) : phase et chrono, consigne, messages colorés (info/succès/orange/rouge),
    /// compteurs claques/compressions, barre de qualité, viseur, progression (respiration), sous-titres,
    /// choix de dialogue, mémo (Tab), checklist du tutoriel, flash haptique simulé et menu pause.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class HudController : MonoBehaviour
    {
        [SerializeField] private float messageLifetime = 3.5f;
        [SerializeField] private int maxMessages = 4;

        private VisualElement root;
        private Label phaseLabel, timerLabel, instructionTitle, instructionBody, blowsLabel, thrustsLabel, qualityValue;
        private Label aimLabel, progressLabel, subtitle, choicesPrompt, memoText;
        private VisualElement instructionPanel, countersPanel, qualityPanel, qualityFill, progressPanel, progressFill;
        private VisualElement messageStack, choicesPanel, choicesList, memoPanel, tutorialPanel, tutorialList, hapticFlash, pauseOverlay;
        private IVisualElementScheduledItem subtitleHide;
        private IVisualElementScheduledItem flashHide;
        private readonly List<Button> choiceButtons = new List<Button>();
        private Action<int> onChoice;
        private SafeGesturesInputActions controls;

        public event Action ResumeClicked;
        public event Action RestartClicked;
        public event Action QuitClicked;

        public VisualElement Root => root;
        public bool ChoicesOpen { get; private set; }

        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            phaseLabel = root.Q<Label>("phase-label");
            timerLabel = root.Q<Label>("timer-label");
            instructionPanel = root.Q("instruction-panel");
            instructionTitle = root.Q<Label>("instruction-title");
            instructionBody = root.Q<Label>("instruction-body");
            countersPanel = root.Q("counters-panel");
            blowsLabel = root.Q<Label>("blows-label");
            thrustsLabel = root.Q<Label>("thrusts-label");
            qualityPanel = root.Q("quality-panel");
            qualityFill = root.Q("quality-fill");
            qualityValue = root.Q<Label>("quality-value");
            aimLabel = root.Q<Label>("aim-label");
            progressPanel = root.Q("progress-panel");
            progressLabel = root.Q<Label>("progress-label");
            progressFill = root.Q("progress-fill");
            messageStack = root.Q("message-stack");
            subtitle = root.Q<Label>("subtitle");
            choicesPanel = root.Q("choices-panel");
            choicesPrompt = root.Q<Label>("choices-prompt");
            choicesList = root.Q("choices-list");
            memoPanel = root.Q("memo-panel");
            memoText = root.Q<Label>("memo-text");
            tutorialPanel = root.Q("tutorial-panel");
            tutorialList = root.Q("tutorial-list");
            hapticFlash = root.Q("haptic-flash");
            pauseOverlay = root.Q("pause-overlay");

            root.Q<Button>("resume-button").clicked += () => ResumeClicked?.Invoke();
            root.Q<Button>("restart-button").clicked += () => RestartClicked?.Invoke();
            root.Q<Button>("quit-button").clicked += () => QuitClicked?.Invoke();

            SetVisible(countersPanel, false);
            SetVisible(qualityPanel, false);
            SetVisible(progressPanel, false);
            SetVisible(choicesPanel, false);
            SetVisible(memoPanel, false);
            SetVisible(tutorialPanel, false);
            SetVisible(pauseOverlay, false);
            SetVisible(subtitle, false);
            SetVisible(instructionPanel, false);
        }

        private void Start()
        {
            var gm = GameManager.EnsureExists();
            controls = gm.Controls;
            gm.Haptics.SimulatedPulse += FlashHaptic;
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.Haptics.SimulatedPulse -= FlashHaptic;
        }

        private void Update()
        {
            if (!ChoicesOpen || controls == null || GuidePrefs.XrActive) return;
            for (int i = 0; i < choiceButtons.Count && i < 4; i++)
                if (controls.WasPressedThisFrame(UIActionId.Choice1 + i)) { Choose(i); return; }
        }

        public void SetPhase(int phaseNumber, string label) =>
            phaseLabel.text = phaseNumber >= 1 && phaseNumber <= ScenarioRunner.PlayablePhaseCount ? $"Phase {phaseNumber}/{ScenarioRunner.PlayablePhaseCount} — {label}" : label;

        public void SetTimer(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            timerLabel.text = $"{s / 60:00}:{s % 60:00}";
        }

        /// <summary>
        /// Mode épuré (mise en situation guidée) : le guide contextuel affiche déjà l'étape (barre du haut), l'action à faire
        /// (sous le viseur) et l'aide (H). On masque donc le titre de phase, le panneau de consigne, la barre des touches et
        /// le nom de la zone visée pour ne pas surcharger l'écran.
        /// </summary>
        public bool Compact { get; private set; }

        public void SetCompact(bool compact)
        {
            Compact = compact;
            foreach (var name in new[] { "phase-label", "prompts-bar", "aim-label" })
            {
                var e = root.Q(name);
                if (e != null) e.style.display = compact ? DisplayStyle.None : StyleKeyword.Null;
            }
            if (compact) SetVisible(instructionPanel, false);
        }

        public void SetInstruction(string title, string body)
        {
            if (Compact)
            {
                instructionTitle.text = title;
                instructionBody.text = body;
                return;
            }
            instructionTitle.text = title;
            instructionBody.text = body;
            SetVisible(instructionPanel, !string.IsNullOrEmpty(title) || !string.IsNullOrEmpty(body));
        }

        public void PushMessage(FeedbackLevel level, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            var label = new Label(text);
            label.AddToClassList("message");
            label.AddToClassList("message--" + level.ToString().ToLowerInvariant());
            messageStack.Add(label);
            while (messageStack.childCount > maxMessages) messageStack.RemoveAt(0);
            label.schedule.Execute(() => label.RemoveFromHierarchy()).StartingIn((long)(messageLifetime * 1000f));
        }

        public void SetCountersVisible(bool visible) => SetVisible(countersPanel, visible);
        public void SetQualityVisible(bool visible) => SetVisible(qualityPanel, visible);

        public void SetCounters(int blows, int maxBlows, int thrusts, int maxThrusts)
        {
            blowsLabel.text = $"Claques dans le dos : {Mathf.Min(blows, maxBlows)}/{maxBlows}";
            thrustsLabel.text = $"Compressions abdominales : {Mathf.Min(thrusts, maxThrusts)}/{maxThrusts}";
        }

        public void SetQuality(float quality01)
        {
            float q = Mathf.Clamp01(quality01);
            qualityFill.style.width = Length.Percent(q * 100f);
            qualityFill.EnableInClassList("bar-fill--low", q < 0.4f);
            qualityFill.EnableInClassList("bar-fill--mid", q >= 0.4f && q < 0.7f);
            qualityValue.text = $"{Mathf.RoundToInt(q * 100f)} %";
        }

        public void SetAimLabel(string text)
        {
            aimLabel.text = text ?? string.Empty;
            SetVisible(aimLabel, !string.IsNullOrEmpty(text));
        }

        public void SetProgress(string label, float value01)
        {
            SetVisible(progressPanel, true);
            progressLabel.text = label;
            progressFill.style.width = Length.Percent(Mathf.Clamp01(value01) * 100f);
        }

        public void HideProgress() => SetVisible(progressPanel, false);

        public void ShowChoices(string prompt, IReadOnlyList<string> options, Action<int> chosen)
        {
            onChoice = chosen;
            choicesPrompt.text = prompt;
            choicesList.Clear();
            choiceButtons.Clear();
            for (int i = 0; i < options.Count; i++)
            {
                int index = i;
                var button = new Button(() => Choose(index)) { text = $"{i + 1}. {options[i]}" };
                button.AddToClassList("choice-button");
                choicesList.Add(button);
                choiceButtons.Add(button);
            }
            ChoicesOpen = true;
            SetVisible(choicesPanel, true);
            if (choiceButtons.Count > 0) choiceButtons[0].Focus();
        }

        public string ChoicesPromptText => choicesPrompt != null ? choicesPrompt.text : string.Empty;
        public IReadOnlyList<string> ChoiceTexts => choiceButtons.ConvertAll(b => b.text);

        /// <summary>Clic à une position écran (souris) : valide le choix cliqué. Utilisé en XR, où le module d'entrée
        /// de l'interface peut être remplacé par celui du rig XR.</summary>
        public bool TryClickAt(Vector2 screenPosition)
        {
            if (!ChoicesOpen || root?.panel == null) return false;
            var panelPos = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screenPosition.x, Screen.height - screenPosition.y));
            var picked = root.panel.Pick(panelPos);
            for (var e = picked; e != null; e = e.parent)
            {
                int i = choiceButtons.IndexOf(e as Button);
                if (i >= 0) { Choose(i); return true; }
            }
            return false;
        }

        public void Choose(int index)
        {
            if (!ChoicesOpen) return;
            ChoicesOpen = false;
            SetVisible(choicesPanel, false);
            var callback = onChoice;
            onChoice = null;
            callback?.Invoke(index);
        }

        public void SetSubtitle(string text, float duration)
        {
            subtitle.text = text;
            SetVisible(subtitle, true);
            subtitleHide?.Pause();
            subtitleHide = subtitle.schedule.Execute(() => SetVisible(subtitle, false)).StartingIn((long)(Mathf.Max(1f, duration) * 1000f));
        }

        public void ShowPause(bool visible) => SetVisible(pauseOverlay, visible);

        public void ToggleMemo() => SetVisible(memoPanel, memoPanel.style.display.value == DisplayStyle.None);

        public void SetMemoText(string text) => memoText.text = text;

        public void SetTutorialSteps(IReadOnlyList<string> steps, int currentIndex)
        {
            SetVisible(tutorialPanel, true);
            tutorialList.Clear();
            for (int i = 0; i < steps.Count; i++)
            {
                var item = new Label((i < currentIndex ? "[x] " : i == currentIndex ? "> " : "[ ] ") + steps[i]);
                item.AddToClassList("tutorial-step");
                item.EnableInClassList("tutorial-step--done", i < currentIndex);
                item.EnableInClassList("tutorial-step--current", i == currentIndex);
                tutorialList.Add(item);
            }
        }

        /// <summary>Retour haptique simulé (pas de manette) : liseré lumineux en bord d'écran.</summary>
        public void FlashHaptic(float intensity, float duration)
        {
            if (hapticFlash == null) return;
            hapticFlash.style.opacity = Mathf.Clamp01(0.25f + intensity * 0.6f);
            flashHide?.Pause();
            flashHide = hapticFlash.schedule.Execute(() => hapticFlash.style.opacity = 0f).StartingIn((long)(Mathf.Max(0.08f, duration) * 1000f));
        }

        private static void SetVisible(VisualElement element, bool visible)
        {
            if (element != null) element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
