using System.Collections;
using SafeGestures.Scenario;
using UnityEngine;

namespace SafeGestures.Haptics
{
    /// <summary>
    /// « Poignée de main » haptique : joue sur la manette une séquence test reconnaissable
    /// (claque puis compression) pour que l'apprenant confirme qu'il la perçoit, et règle le gain.
    /// Si l'apprenant ne ressent rien ou s'il n'y a pas de manette, les retours passent en mode simulé (visuel).
    /// </summary>
    public sealed class HandshakeSimulator : MonoBehaviour
    {
        [SerializeField] private float gapBetweenCues = 0.6f;

        private HapticFeedbackManager haptics;

        public bool IsRunning { get; private set; }

        public void Initialize(HapticFeedbackManager manager) => haptics = manager;

        /// <summary>Joue la séquence test : 1 claque dorsale, puis 1 compression abdominale.</summary>
        public void RunHandshake()
        {
            if (haptics == null || IsRunning) return;
            StartCoroutine(Sequence());
        }

        /// <summary>Réponse de l'apprenant : vibration perçue ? Le gain est ajusté selon la force ressentie.</summary>
        public void Confirm(bool felt, float preferredGain)
        {
            if (haptics == null) return;
            haptics.PhysicalEnabled = felt;
            if (felt) haptics.Gain = preferredGain;
        }

        private IEnumerator Sequence()
        {
            IsRunning = true;
            haptics.Play(HapticCue.BackBlow, 1f);
            yield return new WaitForSecondsRealtime(haptics.ProfileFor(HapticCue.BackBlow).TotalDuration + gapBetweenCues);
            haptics.Play(HapticCue.Heimlich, 1f);
            yield return new WaitForSecondsRealtime(haptics.ProfileFor(HapticCue.Heimlich).TotalDuration);
            IsRunning = false;
        }
    }
}
