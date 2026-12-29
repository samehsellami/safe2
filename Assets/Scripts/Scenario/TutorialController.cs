using System.Collections;
using SafeGestures.Animations;
using SafeGestures.Core;
using SafeGestures.Evaluation;
using SafeGestures.FirstPerson;
using SafeGestures.UI;
using UnityEngine;

namespace SafeGestures.Scenario
{
    /// <summary>
    /// S02 — Tutoriel non évalué sur le mannequin d'étouffement : déplacement, regard, placement derrière,
    /// claque, compression, téléphone, voix, respiration et mémo. Même système de gestes que le scénario.
    /// </summary>
    public sealed class TutorialController : MonoBehaviour
    {
        private static readonly string[] Steps =
        {
            "Avancer jusqu'au mannequin (ZQSD / stick gauche)",
            "Regarder autour de vous (souris / stick droit)",
            "Se placer derrière : appuyer sur C (LT)",
            "Toucher l'épaule : clic gauche (A)",
            "Claque ferme entre les omoplates : maintenir clic gauche ~0,5 s",
            "Compression au creux de l'estomac : maintenir clic gauche ~0,8 s",
            "Sortir le téléphone : touche A (Y)",
            "Commande vocale : maintenir V (LB) et parler, ou choisir dans le menu",
            "Vérifier la respiration : maintenir E (X) 3 s en regardant le mannequin",
            "Ouvrir le mémo : Tab (View)"
        };

        [SerializeField] private ChokeReactionDriver mannequin;
        [SerializeField] private MixamoAnimationDriver trainer;
        [SerializeField] private PlayerMotor player;
        [SerializeField] private GestureRouter router;
        [SerializeField] private HandController hand;
        [SerializeField] private HudController hud;
        [SerializeField] private FeedbackController feedback;
        [SerializeField] private float approachDistance = 2f;
        [SerializeField] private float lookDegreesRequired = 120f;
        [SerializeField] private float checkSeconds = 3f;

        private GameManager gm;
        private int step;
        private float lookAccumulated;
        private float lastYaw;
        private bool finished;
        private bool paused;

        private void Start()
        {
            gm = GameManager.EnsureExists();
            lastYaw = player.transform.eulerAngles.y;
            mannequin.BeginChoking(true);
            gm.Voice.SetContext(null);

            router.PressReleased += OnPress;
            router.LockChanged += OnLock;
            router.AlertRequested += OnAlert;
            router.VoiceCommand += OnVoice;
            router.CheckReleased += OnCheckReleased;
            router.PadToggled += OnPad;
            router.PauseToggled += TogglePause;
            hud.ResumeClicked += TogglePause;
            hud.RestartClicked += () => gm.LoadScene(SceneNames.Tutoriel);
            hud.QuitClicked += () => gm.LoadScene(SceneNames.Accueil);
            hud.SetMemoText("Mémo : se placer derrière, 5 claques entre les omoplates, puis 5 compressions abdominales (1 toutes les 2 s), alerter le 15 / 112, surveiller.");

            feedback.SetPhase(0, "Tutoriel (non évalué)");
            Refresh();
        }

        private void OnDestroy()
        {
            if (router == null) return;
            router.PressReleased -= OnPress;
            router.LockChanged -= OnLock;
            router.AlertRequested -= OnAlert;
            router.VoiceCommand -= OnVoice;
            router.CheckReleased -= OnCheckReleased;
            router.PadToggled -= OnPad;
            router.PauseToggled -= TogglePause;
        }

        private void Update()
        {
            bool menuOpen = feedback.ChoicesOpen || (gm.Voice.IsListening && gm.Voice.UsesFallback) || paused;
            router.InputBlocked = menuOpen;
            player.SetCursorFree(menuOpen);
            player.SetInputEnabled(!menuOpen, !menuOpen);
            hand.SetHeldPose(HandPose.CheckingBreathing, router.IsCheckHeld);
            hud.SetAimLabel(router.AimedZoneObject ? router.AimedZoneObject.DisplayName : null);
            if (finished || paused) return;

            switch (step)
            {
                case 0:
                    if (Vector3.Distance(player.Position, mannequin.Root.position) <= approachDistance) Advance();
                    break;
                case 1:
                    float yaw = player.transform.eulerAngles.y;
                    lookAccumulated += Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw));
                    lastYaw = yaw;
                    if (lookAccumulated >= lookDegreesRequired) Advance();
                    break;
                case 8:
                    if (router.IsCheckHeld)
                    {
                        feedback.SetProgress("Respiration", router.CheckHoldDuration / checkSeconds);
                        if (router.CheckHoldDuration >= checkSeconds)
                        {
                            feedback.HideProgress();
                            Advance();
                        }
                    }
                    break;
            }
        }

        private void OnLock(bool pressed)
        {
            if (!pressed)
            {
                player.Unlock();
                hand.SetHeldPose(HandPose.BehindVictim, false);
                return;
            }
            Vector3 toPlayer = player.Position - mannequin.Root.position;
            toPlayer.y = 0f;
            bool behind = toPlayer.magnitude <= approachDistance && Vector3.Dot(mannequin.Root.forward, toPlayer.normalized) < -0.3f;
            if (!behind)
            {
                feedback.ShowMessage(FeedbackLevel.Warning, "Placez-vous derrière le mannequin avant d'appuyer sur C.");
                return;
            }
            player.TryLock(mannequin.LockAnchor, mannequin.Root);
            hand.SetHeldPose(HandPose.BehindVictim, true);
            if (step == 2) Advance();
        }

        private void OnPress(GestureSample sample)
        {
            var def = gm.ChokeScenario;
            switch (sample.Zone)
            {
                case ZoneType.Shoulder:
                    hand.PlayOverride(HandPose.Reach, 0.8f);
                    if (step == 3) Advance();
                    break;
                case ZoneType.Back:
                    mannequin.ReactToBackBlow(Mathf.Clamp01(sample.HoldDuration / def.backBlowFirmHold));
                    gm.Haptics.Play(HapticCue.BackBlow, Mathf.Clamp01(sample.HoldDuration / def.backBlowFirmHold));
                    if (sample.HoldDuration < def.backBlowMinHold) { feedback.ShowMessage(FeedbackLevel.Warning, "Plus fort : maintenez un peu plus longtemps.", "fb_plus_fort"); hand.Tremble(0.8f, 0.5f); }
                    else if (step == 4) Advance();
                    break;
                case ZoneType.Abdomen:
                    mannequin.ReactToThrust(Mathf.Clamp01(sample.HoldDuration / def.thrustDeepHold));
                    gm.Haptics.Play(HapticCue.Heimlich, Mathf.Clamp01(sample.HoldDuration / def.thrustDeepHold));
                    if (sample.HoldDuration < def.thrustMinHold) { feedback.ShowMessage(FeedbackLevel.Warning, "Plus profond : maintenez un peu plus longtemps.", "fb_plus_fort"); hand.Tremble(0.8f, 0.5f); }
                    else if (step == 5)
                    {
                        mannequin.Relieve();
                        StartCoroutine(ChokeAgain());
                        Advance();
                    }
                    break;
            }
        }

        private IEnumerator ChokeAgain()
        {
            yield return new WaitForSeconds(3f);
            mannequin.BeginChoking(true);
        }

        private void OnAlert()
        {
            hand.PlayOverride(HandPose.CallingHelp, 1.5f);
            if (step == 6) Advance();
        }

        private void OnVoice(string commandId, bool viaFallback)
        {
            feedback.ShowMessage(FeedbackLevel.Success, viaFallback ? "Commande choisie dans le menu vocal." : "Commande vocale reconnue.");
            if (step == 7) Advance();
        }

        private void OnCheckReleased(float duration)
        {
            if (step == 8) feedback.HideProgress();
        }

        private void OnPad()
        {
            hud.ToggleMemo();
            if (step == 9) Advance();
        }

        private void TogglePause()
        {
            paused = !paused;
            Time.timeScale = paused ? 0f : 1f;
            hud.ShowPause(paused);
        }

        private void Advance()
        {
            step++;
            gm.Haptics.Play(HapticCue.Success, 0.4f);
            if (trainer) trainer.TalkFor(2f);
            Refresh();
            if (step < Steps.Length) return;

            finished = true;
            feedback.ShowChoices("Tutoriel terminé ! Que voulez-vous faire ?", new[] { "Commencer le scénario « Étouffement »", "Retour à l'accueil" },
                choice => gm.LoadScene(choice == 0 ? SceneNames.Scenario : SceneNames.Accueil));
        }

        private void Refresh()
        {
            hud.SetTutorialSteps(Steps, step);
            if (step < Steps.Length) feedback.ShowInstruction($"Étape {step + 1}/{Steps.Length}", Steps[step]);
        }
    }
}
