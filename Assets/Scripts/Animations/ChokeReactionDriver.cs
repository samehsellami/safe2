using System.Collections;
using SafeGestures.Data;
using SafeGestures.Scenario;
using UnityEngine;

namespace SafeGestures.Animations
{
    /// <summary>
    /// Pilote l'Animator d'une cible de désobstruction (victime Mixamo « VictimeEtouffement » ou « MannequinEtouffement ») :
    /// état de suffocation, réactions aux claques (Hit React) et aux compressions (Pushed), expulsion, récupération,
    /// et respiration procédurale visible (thorax) pendant la surveillance.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class ChokeReactionDriver : MonoBehaviour, IChokeTarget
    {
        [Tooltip("Position de l'apprenant derrière la cible (enfant créé par PrefabBuilder).")]
        [SerializeField] private Transform lockAnchor;
        [Tooltip("Durée pendant laquelle backBlowActive / heimlichActive restent vrais pour déclencher la réaction.")]
        [SerializeField] private float reactionPulse = 0.2f;
        [Header("Respiration procédurale")]
        [SerializeField] private float breathsPerMinute = 16f;
        [SerializeField] private float chestAmplitudeDegrees = 2.5f;

        private Animator animator;
        private AnimatorParameterBridge bridge;
        private Transform chest;
        private Coroutine backBlowPulse;
        private Coroutine thrustPulse;
        private bool breathingVisible;

        public Transform Root => transform;
        public Transform LockAnchor => lockAnchor ? lockAnchor : transform;
        public bool IsChoking { get; private set; }
        public bool IsUnconscious { get; private set; }
        public bool IsInRecoveryPosition { get; private set; }
        public Animator Animator => animator;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            bridge = new AnimatorParameterBridge(animator);
            if (animator.isHuman)
            {
                chest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
                if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            }
        }

        public void BeginPartial()
        {
            // Obstruction partielle : main à la gorge puis toux efficace (état Coughing), pas encore de suffocation.
            IsChoking = false;
            IsUnconscious = false;
            IsInRecoveryPosition = false;
            bridge.SetBool(AnimParams.IsChoking, false);
            bridge.SetBool(AnimParams.IsPanicking, false);
            bridge.SetBool(AnimParams.IsHoldingThroat, true);
            bridge.SetTrigger(AnimParams.IsCoughing);
        }

        public void BeginChoking(bool immediate)
        {
            IsChoking = true;
            IsUnconscious = false;
            IsInRecoveryPosition = false;
            bridge.SetBool(AnimParams.IsKneeling, false);
            bridge.SetBool(AnimParams.IsUnconscious, false);
            bridge.SetBool(AnimParams.IsRecoveryPosition, false);
            bridge.SetBool(AnimParams.IsChoking, true);
            bridge.SetBool(AnimParams.IsHoldingThroat, true);
            if (!immediate) return;
            // Rejeu : on enchaîne HoldingThroat > Coughing > Panicking sans attendre la Timeline P1.
            bridge.SetTrigger(AnimParams.IsCoughing);
            bridge.SetBool(AnimParams.IsPanicking, true);
        }

        public void ReactToBackBlow(float force01) => Restart(ref backBlowPulse, AnimParams.BackBlowActive);

        public void ReactToThrust(float force01) => Restart(ref thrustPulse, AnimParams.HeimlichActive);

        public void Relieve()
        {
            IsChoking = false;
            bridge.SetBool(AnimParams.IsChoking, false);
            bridge.SetBool(AnimParams.IsPanicking, false);
            bridge.SetBool(AnimParams.IsHoldingThroat, false);
            bridge.SetTrigger(AnimParams.IsCoughing);
        }

        public void SetRecovery(ReliefOutcome outcome)
        {
            if (outcome == ReliefOutcome.UnconsciousBreathing)
            {
                IsUnconscious = true;
                bridge.SetBool(AnimParams.IsUnconscious, true);
            }
            else
            {
                bridge.SetBool(AnimParams.IsKneeling, true);
            }
        }

        public void SetRecoveryPosition()
        {
            IsInRecoveryPosition = true;
            bridge.SetBool(AnimParams.IsRecoveryPosition, true);
        }

        public void SetBreathingVisible(bool visible) => breathingVisible = visible;

        private void LateUpdate()
        {
            if (!breathingVisible || chest == null) return;
            // Ajout après l'Animator : légère ampliation thoracique, visible lors de la vérification de la respiration.
            float phase = Time.time * breathsPerMinute / 60f * Mathf.PI * 2f;
            chest.localRotation *= Quaternion.Euler(Mathf.Sin(phase) * chestAmplitudeDegrees, 0f, 0f);
        }

        private void Restart(ref Coroutine routine, string parameter)
        {
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Pulse(parameter));
        }

        private IEnumerator Pulse(string parameter)
        {
            bridge.SetBool(parameter, true);
            yield return new WaitForSeconds(reactionPulse);
            bridge.SetBool(parameter, false);
        }
    }
}
