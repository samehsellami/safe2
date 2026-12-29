using SafeGestures.Core;
using SafeGestures.Voice;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace SafeGestures.UI
{
    /// <summary>
    /// S01 — « Bienvenue dans SafeGestures » (UI Toolkit : Accueil.uxml / Accueil.uss) : accueil lu à voix haute, nom de
    /// l'apprenant, dernier résultat, trois parcours (prise en main, mise en situation, fiche mémo), réglages du guide
    /// (mode guidé, voix, taille du texte), manette et micro (test de vibration HandshakeSimulator), crédits.
    /// Clavier : Entrée = mise en situation, Échap = fermer la fenêtre ouverte.
    /// </summary>
    public sealed class AccueilUI : MonoBehaviour
    {
        [SerializeField] private UIDocument document;

        private GameManager gm;
        private VisualElement root;
        private TextField idField, nameField;
        private Label gamepadStatus, voiceStatus, textSize;
        private VisualElement memoPanel, devicesPanel, creditsPanel, hapticPanel;
        private Button guidedButton, voiceButton, seriesButton;
        private Slider gainSlider;

        private const string Welcome =
            "Bienvenue dans SafeGestures, votre guide des gestes de premiers secours. " +
            "Écrivez votre nom, puis choisissez : la prise en main pour découvrir les commandes, " +
            "la mise en situation étouffement, ou la fiche mémo pour revoir les gestes.";

        private const string WelcomeXr =
            "Bienvenue dans SafeGestures, votre guide des gestes de premiers secours. " +
            "Visez un bouton avec la manette et appuyez sur la gâchette : la mise en situation étouffement, ou la fiche mémo pour revoir les gestes.";

        private void Start()
        {
            gm = GameManager.EnsureExists();
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            root = document.rootVisualElement;
            idField = root.Q<TextField>("learner-id-field");
            nameField = root.Q<TextField>("learner-name-field");
            gamepadStatus = root.Q<Label>("status-gamepad");
            voiceStatus = root.Q<Label>("status-voice");
            textSize = root.Q<Label>("text-size");
            memoPanel = root.Q("memo-panel");
            devicesPanel = root.Q("devices-panel");
            creditsPanel = root.Q("credits-panel");
            hapticPanel = root.Q("haptic-panel");
            guidedButton = root.Q<Button>("guided-button");
            voiceButton = root.Q<Button>("voice-button");
            seriesButton = root.Q<Button>("series-button");
            // Mode XR (activé dans l'éditeur par SafeGestures > 6) : la prise en main clavier/souris n'a pas de sens aux manettes.
            if (GuidePrefs.XrMode)
            {
                var tutoCard = root.Q<Button>("tutorial-button")?.parent;
                if (tutoCard != null) tutoCard.style.display = DisplayStyle.None;
            }
            gainSlider = root.Q<Slider>("haptic-gain-slider");

            idField.value = gm.Session.LearnerId == "anonyme" ? string.Empty : gm.Session.LearnerId;
            nameField.value = gm.Session.LearnerName == "anonyme" ? string.Empty : gm.Session.LearnerName;
            gainSlider.value = gm.Haptics.Gain;

            var last = gm.Session.LastEvaluation;
            var lastLabel = root.Q<Label>("last-result");
            lastLabel.text = last == null ? string.Empty : $"Dernier résultat : {last.scoreGlobal:0}/100 — " + (last.passed ? "validé" : "à retravailler");

            root.Q<Button>("tutorial-button").clicked += () => Go(SceneNames.Tutoriel);
            root.Q<Button>("scenario-button").clicked += () => Go(SceneNames.Scenario);
            root.Q<Button>("memo-button").clicked += () => Open(memoPanel);
            root.Q<Button>("memo-close").clicked += CloseAll;
            root.Q<Button>("memo-listen").clicked += ListenMemo;
            root.Q<Button>("devices-button").clicked += () => Open(devicesPanel);
            root.Q<Button>("devices-close").clicked += CloseAll;
            root.Q<Button>("credits-button").clicked += () => Open(creditsPanel);
            root.Q<Button>("credits-close").clicked += CloseAll;
            root.Q<Button>("quit-button").clicked += Application.Quit;
            root.Q<Button>("haptic-test-button").clicked += StartHandshake;
            root.Q<Button>("haptic-yes-button").clicked += () => ConfirmHandshake(true);
            root.Q<Button>("haptic-no-button").clicked += () => ConfirmHandshake(false);
            guidedButton.clicked += () => { GuidePrefs.Guided = !GuidePrefs.Guided; RefreshSettings(); };
            voiceButton.clicked += () =>
            {
                GuidePrefs.Voice = !GuidePrefs.Voice;
                if (!GuidePrefs.Voice) WindowsSpeech.Stop();
                RefreshSettings();
            };
            if (seriesButton != null) seriesButton.clicked += () => { GuidePrefs.SimpleGestures = !GuidePrefs.SimpleGestures; RefreshSettings(); };
            root.Q<Button>("text-smaller").clicked += () => ChangeTextSize(-1);
            root.Q<Button>("text-bigger").clicked += () => ChangeTextSize(+1);

            var voiceToggle = root.Q<Toggle>("voice-fallback-toggle");
            voiceToggle.value = gm.Voice.ForceFallback;
            voiceToggle.RegisterValueChangedCallback(evt => gm.Voice.ForceFallback = evt.newValue);

            RefreshSettings();
            nameField.Focus();
            if (GuidePrefs.Voice) WindowsSpeech.Speak(GuidePrefs.XrMode ? WelcomeXr : Welcome);
        }

        private void Update()
        {
            gamepadStatus.text = gm.Fallback.HasGamepad
                ? "Manette détectée (XInput) — vibrations " + (gm.Haptics.PhysicalEnabled ? "actives" : "simulées à l'écran")
                : "Aucune manette : clavier et souris (retours de vibration affichés à l'écran)";
            voiceStatus.text = gm.Voice.UsesFallback
                ? "Commande vocale : menu de secours (" + (gm.Voice.ForceFallback ? "choisi" : gm.Voice.UnavailableReason) + ")"
                : "Commande vocale : reconnaissance locale Windows active (maintenir V ou LB)";

            var kb = Keyboard.current;
            if (kb == null || GuidePrefs.XrActive) return; // XR : manettes uniquement
            if (kb.escapeKey.wasPressedThisFrame) CloseAll();
            else if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && !AnyOverlayOpen()) Go(SceneNames.Scenario);
        }

        private void RefreshSettings()
        {
            guidedButton.text = GuidePrefs.Guided ? "Mode guidé : activé" : "Mode guidé : désactivé (évaluation sans aide)";
            guidedButton.EnableInClassList("pill--on", GuidePrefs.Guided);
            voiceButton.text = GuidePrefs.Voice ? "Voix du guide : activée" : "Voix du guide : coupée";
            voiceButton.EnableInClassList("pill--on", GuidePrefs.Voice);
            textSize.text = Mathf.RoundToInt(GuidePrefs.TextScale * 100f) + " %";
            if (seriesButton != null)
            {
                seriesButton.text = GuidePrefs.SimpleGestures ? "Gestes : 1 claque + 1 compression" : "Gestes : 5 + 5 (PSC1)";
                seriesButton.EnableInClassList("pill--on", GuidePrefs.SimpleGestures);
            }
        }

        private void ChangeTextSize(int delta)
        {
            GuidePrefs.TextScaleIndex += delta;
            TextScaler.ApplyAll();
            RefreshSettings();
        }

        private void Open(VisualElement panel)
        {
            CloseAll();
            panel.AddToClassList("overlay--open");
        }

        private void CloseAll()
        {
            foreach (var p in new[] { memoPanel, devicesPanel, creditsPanel }) p.RemoveFromClassList("overlay--open");
            hapticPanel.RemoveFromClassList("haptic--open");
            WindowsSpeech.Stop();
        }

        private bool AnyOverlayOpen() =>
            memoPanel.ClassListContains("overlay--open") || devicesPanel.ClassListContains("overlay--open") || creditsPanel.ClassListContains("overlay--open");

        private void ListenMemo()
        {
            var sb = new System.Text.StringBuilder();
            memoPanel.Query(className: "memo").ForEach(m =>
            {
                m.Query<Label>().ForEach(l => sb.Append(l.text.Replace("•", string.Empty)).Append(". "));
            });
            WindowsSpeech.Speak(sb.ToString());
        }

        private void Go(string scene)
        {
            WindowsSpeech.Stop();
            gm.Session.SetLearner(idField.value, nameField.value);
            gm.LoadScene(scene);
        }

        private void StartHandshake()
        {
            hapticPanel.AddToClassList("haptic--open");
            gm.Handshake.RunHandshake();
        }

        private void ConfirmHandshake(bool felt)
        {
            gm.Handshake.Confirm(felt, gainSlider.value);
            hapticPanel.RemoveFromClassList("haptic--open");
        }
    }
}
