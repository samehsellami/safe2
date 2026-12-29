using UnityEngine;

namespace SafeGestures.Haptics
{
    /// <summary>
    /// Profil de vibration manette XInput (asset « HapticProfile » de Assets/Settings/HapticProfiles/).
    /// Moteur basse fréquence (gauche, lourd) et haute fréquence (droit, fin), en impulsions modulées par une courbe.
    /// </summary>
    [CreateAssetMenu(menuName = "SafeGestures/Haptic Profile (Gamepad Rumble)", fileName = "HapticProfile")]
    public sealed class GamepadRumbleProfile : ScriptableObject
    {
        public string profileId = "BackBlowRumble";
        [Range(0f, 1f)] public float lowFrequency = 0.9f;
        [Range(0f, 1f)] public float highFrequency = 0.3f;
        [Min(0.01f)] public float pulseDuration = 0.12f;
        [Min(1)] public int pulseCount = 1;
        [Min(0f)] public float pulseInterval = 0.08f;
        [Tooltip("Enveloppe d'une impulsion (temps normalisé 0–1 > intensité 0–1).")]
        public AnimationCurve envelope = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        [Tooltip("Si vrai, l'intensité suit la force du geste (durée d'appui).")]
        public bool scaleWithForce = true;

        public float TotalDuration => pulseCount * pulseDuration + (pulseCount - 1) * pulseInterval;

        /// <summary>Intensités des deux moteurs à l'instant t (secondes depuis le début du profil).</summary>
        public Vector2 Evaluate(float t, float intensity01)
        {
            if (t < 0f || t > TotalDuration) return Vector2.zero;
            float period = pulseDuration + pulseInterval;
            float local = period > 0f ? t % period : t;
            if (local > pulseDuration) return Vector2.zero;
            float k = envelope.Evaluate(local / pulseDuration) * (scaleWithForce ? Mathf.Clamp01(intensity01) : 1f);
            return new Vector2(lowFrequency * k, highFrequency * k);
        }
    }
}
