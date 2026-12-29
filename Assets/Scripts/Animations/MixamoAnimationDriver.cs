using System.Collections;
using SafeGestures.Scenario;
using UnityEngine;

namespace SafeGestures.Animations
{
    /// <summary>
    /// Pilote les personnages Mixamo non-victimes : le témoin (Idle > Talking > Panic / LookingAround > CallingEmergency)
    /// et le formateur (Idle > Talking > Idle, Clapping en fin de débriefing réussi).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class MixamoAnimationDriver : MonoBehaviour, IWitness
    {
        [Tooltip("Durée de la réplique du témoin quand on lui donne une consigne.")]
        [SerializeField] private float instructionTalkDuration = 2f;
        [Tooltip("Durée de l'appel du témoin à l'accueil.")]
        [SerializeField] private float receptionCallDuration = 8f;

        private AnimatorParameterBridge bridge;
        private Coroutine routine;

        private void Awake() => bridge = new AnimatorParameterBridge(GetComponent<Animator>());

        public void SetTalking(bool value) => bridge.SetBool(AnimParams.IsTalking, value);
        public void SetLookingAround(bool value) => bridge.SetBool(AnimParams.IsLookingAround, value);
        public void SetCallingEmergency(bool value) => bridge.SetBool(AnimParams.IsCallingEmergency, value);
        public void Clap() => bridge.SetTrigger(AnimParams.Clap);

        public void SetPanic(bool panic)
        {
            StopRoutine();
            bridge.SetBool(AnimParams.IsPanicking, panic);
        }

        /// <summary>Le témoin répond, puis appelle l'accueil pour guider les secours.</summary>
        public void Instruct()
        {
            StopRoutine();
            routine = StartCoroutine(InstructSequence());
        }

        /// <summary>Le témoin attend les secours en regardant autour de lui.</summary>
        public void SetWaiting()
        {
            if (routine != null) return; // l'appel à l'accueil se termine d'abord
            bridge.SetBool(AnimParams.IsPanicking, false);
            SetCallingEmergency(false);
            SetLookingAround(true);
        }

        /// <summary>Le formateur parle pendant <paramref name="seconds"/> puis revient à Idle.</summary>
        public void TalkFor(float seconds)
        {
            StopRoutine();
            routine = StartCoroutine(TalkSequence(seconds));
        }

        private IEnumerator InstructSequence()
        {
            bridge.SetBool(AnimParams.IsPanicking, false);
            SetLookingAround(false);
            SetTalking(true);
            yield return new WaitForSeconds(instructionTalkDuration);
            SetTalking(false);
            SetCallingEmergency(true);
            yield return new WaitForSeconds(receptionCallDuration);
            SetCallingEmergency(false);
            SetLookingAround(true);
            routine = null;
        }

        private IEnumerator TalkSequence(float seconds)
        {
            SetTalking(true);
            yield return new WaitForSeconds(seconds);
            SetTalking(false);
            routine = null;
        }

        private void StopRoutine()
        {
            if (routine == null) return;
            StopCoroutine(routine);
            routine = null;
        }
    }
}
