using System;
using System.Collections;
using System.Collections.Generic;
using SafeGestures.Animations;
using SafeGestures.Core;
using SafeGestures.Data;
using SafeGestures.Evaluation;
using SafeGestures.FirstPerson;
using SafeGestures.Input;
using SafeGestures.UI;
using SafeGestures.Voice;
using UnityEngine;
using UnityEngine.Playables;

namespace SafeGestures.Scenario
{
    /// <summary>
    /// Point d'entrée de la scène S03_Scenario_Etouffement : relie les composants de la scène au ScenarioRunner,
    /// gère la pause, le mémo (Tab), le blocage des gestes pendant les dialogues et le passage au débriefing.
    /// Démarre éventuellement à une sous-phase si un rejeu a été demandé depuis le débriefing.
    /// </summary>
    public sealed class ScenarioController : MonoBehaviour
    {
        [Header("Données (vide = celles du GameManager)")]
        [SerializeField] private ChokeScenarioDefinition definitionOverride;

        [Header("Acteurs")]
        [SerializeField] private ChokeReactionDriver victim;
        [SerializeField] private MixamoAnimationDriver witness;
        [SerializeField] private PlayerMotor player;
        [SerializeField] private GestureRouter gestures;
        [SerializeField] private HandController hand;

        [Header("Interface")]
        [SerializeField] private FeedbackController feedback;
        [SerializeField] private HudController hud;
        [SerializeField] private RescueCallController rescueCall;
        [Tooltip("Tableau mural World Space qui affiche le rapport à la fin du scénario.")]
        [SerializeField] private WorldReportController worldReport;

        [Header("Séquences Timeline")]
        [SerializeField] private PlayableDirector partialSequence;
        [SerializeField] private PlayableDirector chokingSequence;
        [SerializeField] private PlayableDirector reliefSequence;
        [SerializeField] private PlayableDirector rescueArrivalSequence;

        [Tooltip("Durée maximale d'affichage du rapport mural avant le débriefing détaillé.")]
        [SerializeField] private float reportDisplayTime = 30f;

        private GameManager gm;
        private UnityScenarioClock clock;
        private ScenarioRunner runner;
        private bool paused;

        public ScenarioContext Context { get; private set; }
        public ScenarioRunner Runner => runner;

        private void Start()
        {
            gm = GameManager.EnsureExists();
            var definition = definitionOverride ? definitionOverride : gm.ChokeScenario;
            if (GuidePrefs.SimpleGestures)
            {
                // Mode simplifié : une claque puis une compression (copie en mémoire, l'asset n'est pas modifié).
                definition = Instantiate(definition);
                definition.maxBackBlowsPerSeries = 1;
                definition.maxThrustsPerSeries = 1;
                definition.validThrustsForRelief = 1;
                // Aucune précision exigée : un clic sur la victime suffit (pas de durée d'appui, de rythme ni de visée fine).
                definition.backBlowMinHold = 0f;
                definition.backBlowFirmHold = 0.02f;
                definition.backBlowMinPlacement = 0f;
                definition.thrustMinHold = 0f;
                definition.thrustDeepHold = 0.02f;
                definition.thrustIntervalTolerance = 1000f;
                definition.thrustMinRelease = 0f;
                definition.thrustMinPlacement = 0f;
                definition.lockDistance = 3f;
                definition.proximityDistance = 3f;
                definition.breathingCheckDuration = 5f; // vérification de la respiration : 5 s au lieu de 10
            }
            Blows = definition.maxBackBlowsPerSeries;
            Thrusts = definition.maxThrustsPerSeries;

            gestures.PauseToggled += TogglePause;
            gestures.PadToggled += hud.ToggleMemo;
            hud.ResumeClicked += () => SetPaused(false);
            hud.RestartClicked += () => gm.LoadScene(SceneNames.Scenario);
            hud.QuitClicked += () => gm.LoadScene(SceneNames.Accueil);
            hud.SetMemoText(BuildMemo(gm.Fallback.ActiveScheme));
            gm.Fallback.SchemeChanged += OnSchemeChanged;

            int replayPhase = gm.Session.ConsumeReplayRequest();
            if (replayPhase >= 0) Begin(definition, replayPhase);
            else
            {
                // Écran de bienvenue : le chrono ne démarre qu'après « Commencer ».
                pendingDefinition = definition;
                BriefingOpen = true;
                feedback.PlayVoice(null, BriefingVoice, interrupt: true);
            }
        }

        /// <summary>Vrai tant que l'écran de bienvenue est affiché (avant le départ du chrono).</summary>
        public bool BriefingOpen { get; private set; }
        private ChokeScenarioDefinition pendingDefinition;

        /// <summary>Nombre de claques / compressions par série dans cette session (1 en mode simplifié, 5 en PSC1).</summary>
        public static int Blows { get; private set; } = 5;
        public static int Thrusts { get; private set; } = 5;

        public static string BriefingVoice =>
            "Mission : étouffement. Vous êtes en salle de soins. Une personne d'environ quarante ans vient d'avaler de travers. Un témoin est présent. " +
            $"Votre mission : évaluer la situation, reconnaître l'étouffement, faire {GestureText.Blows(Blows)} dans le dos puis {GestureText.Thrusts(Thrusts)} abdominale{(Thrusts > 1 ? "s" : "")}, alerter les secours, puis surveiller la victime. " +
            "Votre guide vous accompagne : la consigne s'affiche sous le viseur et une flèche jaune vous montre où aller et où cliquer. " +
            "Appuyez sur Entrée ou cliquez sur Commencer quand vous êtes prêt.";

        /// <summary>Ferme l'écran de bienvenue et lance le scénario (bouton, Entrée, Espace, A).</summary>
        public void StartFromBriefing()
        {
            if (!BriefingOpen) return;
            BriefingOpen = false;
            feedback.PlayVoice(null, "C'est parti !", interrupt: true);
            Begin(pendingDefinition, -1);
        }

        private void Begin(ChokeScenarioDefinition definition, int replayPhase)
        {
            clock = new UnityScenarioClock();
            gestures.TimeSource = () => clock.Now;
            var sequencer = new DirectorSequencer(new Dictionary<SequenceId, PlayableDirector>
            {
                { SequenceId.PartialObstruction, partialSequence },
                { SequenceId.TotalObstructionOnset, chokingSequence },
                { SequenceId.Relief, reliefSequence },
                { SequenceId.RescueArrival, rescueArrivalSequence }
            });

            Context = new ScenarioContext(definition, gm.ScoreConfig, clock, gestures, player, victim, feedback, rescueCall,
                sequencer, hand, gm.Haptics, witness, ids => gm.Voice.SetContext(ids));

            Context.SimpleGestures = GuidePrefs.SimpleGestures;
            runner = new ScenarioRunner(Context);
            runner.Completed += OnCompleted;
            runner.Start(Mathf.Max(0, replayPhase), replayPhase >= 0);
            if (replayPhase >= 0)
                feedback.ShowMessage(FeedbackLevel.Info, "Entraînement ciblé sur ce passage : il n'est pas transmis au LMS.");
        }

        private void Update()
        {
            if (BriefingOpen)
            {
                gestures.InputBlocked = true;
                player.SetCursorFree(true);
                player.SetInputEnabled(false, false);
                var kb = GuidePrefs.XrActive ? null : UnityEngine.InputSystem.Keyboard.current;
                var pad = GuidePrefs.XrActive ? null : UnityEngine.InputSystem.Gamepad.current;
                if ((kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) ||
                    (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)))
                    StartFromBriefing();
                return;
            }
            if (runner == null) return;
            bool voiceMenuOpen = gm.Voice.IsListening && gm.Voice.UsesFallback;
            bool dialogOpen = rescueCall.IsDialogVisible || feedback.ChoicesOpen || voiceMenuOpen;
            gestures.InputBlocked = dialogOpen || paused;
            player.SetCursorFree(dialogOpen || paused);
            player.SetInputEnabled(!dialogOpen && !paused, !dialogOpen && !paused);
            // La main tient le téléphone tant que l'écran d'appel est affiché.
            hand.SetHeldPose(HandPose.CallingHelp, rescueCall.IsDialogVisible);
            if (paused) return;

            runner.Tick();
            hud.SetTimer(clock.Now);
            hud.SetAimLabel(gestures.AimedZoneObject ? gestures.AimedZoneObject.DisplayName : null);
        }

        private void OnDestroy()
        {
            if (gm == null) return;
            Time.timeScale = 1f;
            gm.Fallback.SchemeChanged -= OnSchemeChanged;
        }

        private void OnSchemeChanged(ControlScheme scheme) => hud.SetMemoText(BuildMemo(scheme));

        private void TogglePause() => SetPaused(!paused);

        /// <summary>Pause pilotée par les manettes XR (bouton Menu / Y).</summary>
        public bool IsPaused => paused;
        public void TogglePauseExternal() => TogglePause();
        public void ReturnToHome() { SetPaused(false); Time.timeScale = 1f; gm.LoadScene(SceneNames.Accueil); }

        private void SetPaused(bool value)
        {
            if (runner == null || runner.IsFinished) return;
            paused = value;
            Time.timeScale = paused ? 0f : 1f;
            hud.ShowPause(paused);
            if (paused) gm.Haptics.StopAll();
        }

        private void OnCompleted(SharedEvaluationModel model)
        {
            gm.Session.StoreScenarioResult(model, Context.Log);
            worldReport.Show(model, gm.Session.LearnerName,
                gm.Fallback.ActiveScheme == ControlScheme.Gamepad ? "A : débriefing détaillé" : "Clic gauche : débriefing détaillé");
            // L'apprenant se tourne vers le tableau mural.
            player.Teleport(player.Position, worldReport.transform.position);
            StartCoroutine(LoadDebriefing());
        }

        /// <summary>Rapport mural affiché jusqu'à un appui sur Interagir (ou la fin du délai), puis débriefing détaillé.</summary>
        private bool continueRequested;

        /// <summary>Rapport mural affiché : passer au débriefing (bouton A des manettes en XR).</summary>
        public bool ReportShown { get; private set; }
        public void ContinueToDebriefing() => continueRequested = true;

        private IEnumerator LoadDebriefing()
        {
            yield return new WaitForSeconds(1.5f);
            ReportShown = true;
            float until = Time.time + reportDisplayTime;
            while (Time.time < until && !continueRequested && (GuidePrefs.XrActive || !gm.Controls.WasPressedThisFrame(InputActionId.Interact))) yield return null;
            gm.LoadScene(SceneNames.Debriefing);
        }

        private static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        private static string BuildMemo(ControlScheme scheme)
        {
            bool pad = scheme == ControlScheme.Gamepad;
            return "PROCÉDURE — étouffement (adulte conscient)\n" +
                   "1. Évaluer : elle tousse et parle (partielle) > l'encourager à tousser, ne pas taper.\n" +
                   "   Obstruction totale : ne parle pas, ne tousse pas, ne respire pas.\n" +
                   "2. Se placer derrière, pencher la victime en avant.\n" +
                   $"3. {Cap(GestureText.UpToBlows(Blows))} entre les omoplates.\n" +
                   $"4. Si échec : {GestureText.UpToThrusts(Thrusts)} abdominale{(Thrusts > 1 ? "s" : "")}" + (Thrusts > 1 ? " (1 / 2 s)" : string.Empty) + ", puis alterner.\n" +
                   "5. Alerter le 15 / 112 : lieu, victime, état, gestes.\n" +
                   "6. Installer, rassurer, surveiller la respiration.\n\n" +
                   "COMMANDES — " + (pad ? "manette" : "clavier/souris (AZERTY)") + "\n" +
                   (pad
                       ? "Stick G : se déplacer · Stick D : regarder · LT maintenu : se placer derrière\n" +
                         "RT maintenu : claque / compression · A : interagir · Y : alerter · X maintenu : respiration\n" +
                         "RB : pointer le témoin · LB : voix · View : mémo · Menu : pause"
                       : "ZQSD : se déplacer · Souris : regarder · C : se placer derrière\n" +
                         "Clic gauche maintenu : claque / compression · A : alerter · E maintenu : respiration\n" +
                         "Clic molette : pointer le témoin · V : voix · Tab : mémo · Échap : pause");
        }

        /// <summary>Horloge du scénario en temps de jeu (suspendue quand Time.timeScale = 0).</summary>
        private sealed class UnityScenarioClock : IScenarioClock
        {
            private readonly float start = Time.time;
            public float Now => Time.time - start;
        }

        /// <summary>Joue les PlayableDirector des séquences P1 / P2 / P4 et rappelle à la fin.</summary>
        private sealed class DirectorSequencer : ISequencePlayer
        {
            private readonly Dictionary<SequenceId, PlayableDirector> directors;

            public DirectorSequencer(Dictionary<SequenceId, PlayableDirector> directors) { this.directors = directors; }

            public void Play(SequenceId id, Action onComplete)
            {
                if (!directors.TryGetValue(id, out var director) || director == null || director.playableAsset == null)
                {
                    // Séquence absente (scène générée avec une ancienne version) : le scénario continue sans cette animation.
                    Debug.LogWarning($"[ScenarioController] Séquence {id} non assignée : le scénario continue sans elle. Relancez l'étape 3 de l'assistant (Play arrêté) pour la récupérer.");
                    onComplete?.Invoke();
                    return;
                }

                void OnStopped(PlayableDirector d)
                {
                    d.stopped -= OnStopped;
                    onComplete?.Invoke();
                }

                if (onComplete != null) director.stopped += OnStopped;
                director.extrapolationMode = DirectorWrapMode.None;
                director.time = 0;
                director.Play();
            }
        }
    }
}
