using System;
using System.Collections;
using SafeGestures.Scenario;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SafeGestures.Haptics
{
    /// <summary>
    /// Joue les profils de vibration (BackBlowRumble, HeimlichRumble, SuccessRumble, ErrorRumble) sur la manette.
    /// Sans manette (ou vibration désactivée/non perçue) : émet SimulatedPulse, rendu visuellement par le HUD (fallback).
    /// Gain de calibration persistant (PlayerPrefs « sg_haptic_gain »), réglé par HandshakeSimulator.
    /// </summary>
    public sealed class HapticFeedbackManager : MonoBehaviour, IHapticSink
    {
        public const string GainKey = "sg_haptic_gain";
        public const string EnabledKey = "sg_haptic_enabled";

        [SerializeField] private GamepadRumbleProfile backBlow;
        [SerializeField] private GamepadRumbleProfile heimlich;
        [SerializeField] private GamepadRumbleProfile success;
        [SerializeField] private GamepadRumbleProfile error;

        private Coroutine current;

        /// <summary>Intensité et durée d'une impulsion simulée (aucune manette ou vibration désactivée).</summary>
        public event Action<float, float> SimulatedPulse;

        public float Gain
        {
            get => PlayerPrefs.GetFloat(GainKey, 1f);
            set { PlayerPrefs.SetFloat(GainKey, Mathf.Clamp(value, 0.2f, 1.5f)); PlayerPrefs.Save(); }
        }

        public bool PhysicalEnabled
        {
            get => PlayerPrefs.GetInt(EnabledKey, 1) == 1;
            set { PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public bool CanRumble => PhysicalEnabled && Gamepad.current != null;

        public GamepadRumbleProfile ProfileFor(HapticCue cue)
        {
            switch (cue)
            {
                case HapticCue.BackBlow: return backBlow;
                case HapticCue.Heimlich: return heimlich;
                case HapticCue.Success: return success;
                default: return error;
            }
        }

        public bool HasAllProfiles => backBlow && heimlich && success && error;

        public void Play(HapticCue cue, float intensity01) => Play(ProfileFor(cue), intensity01);

        public void Play(GamepadRumbleProfile profile, float intensity01)
        {
            if (profile == null) return;
            if (!CanRumble)
            {
                SimulatedPulse?.Invoke(Mathf.Clamp01(intensity01), profile.TotalDuration);
                return;
            }
            if (current != null) StopCoroutine(current);
            current = StartCoroutine(Run(profile, intensity01));
        }

        public void StopAll()
        {
            if (current != null) StopCoroutine(current);
            current = null;
            Gamepad.current?.ResetHaptics();
        }

        private IEnumerator Run(GamepadRumbleProfile profile, float intensity01)
        {
            float start = Time.unscaledTime;
            float gain = Gain;
            while (Time.unscaledTime - start <= profile.TotalDuration)
            {
                var pad = Gamepad.current;
                if (pad == null) break;
                Vector2 m = profile.Evaluate(Time.unscaledTime - start, intensity01) * gain;
                pad.SetMotorSpeeds(Mathf.Clamp01(m.x), Mathf.Clamp01(m.y));
                yield return null;
            }
            Gamepad.current?.ResetHaptics();
            current = null;
        }

        private void OnDisable() => StopAll();
        private void OnApplicationPause(bool pause) { if (pause) StopAll(); }
    }
}
