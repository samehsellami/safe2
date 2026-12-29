using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SafeGestures.Input
{
    public enum ControlScheme { KeyboardMouse, Gamepad }

    /// <summary>
    /// Garantit le fallback clavier/souris : la map Gameplay reste toujours active ; la map Gamepad n'est activée
    /// que si une manette est branchée. Suit le dernier périphérique utilisé pour adapter les invites (GamepadPromptUI).
    /// </summary>
    public sealed class GamepadFallback : MonoBehaviour
    {
        [Tooltip("Seuil d'actionnement des sticks pour considérer que la manette est utilisée.")]
        [SerializeField] private float stickThreshold = 0.25f;
        [Tooltip("Mouvement souris minimal (pixels) pour basculer sur le schéma clavier/souris.")]
        [SerializeField] private float mouseThreshold = 3f;

        private SafeGesturesInputActions controls;

        public ControlScheme ActiveScheme { get; private set; } = ControlScheme.KeyboardMouse;
        public bool HasGamepad => UnityEngine.InputSystem.Gamepad.all.Count > 0;

        public event Action<ControlScheme> SchemeChanged;
        public event Action<bool> GamepadAvailabilityChanged;

        public void Initialize(SafeGesturesInputActions inputActions)
        {
            controls = inputActions;
            InputSystem.onDeviceChange -= OnDeviceChange;
            InputSystem.onDeviceChange += OnDeviceChange;
            Refresh();
        }

        private void OnDestroy() => InputSystem.onDeviceChange -= OnDeviceChange;

        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is UnityEngine.InputSystem.Gamepad) Refresh();
        }

        /// <summary>Réévalue la disponibilité de la manette et (dés)active la map Gamepad.</summary>
        public void Refresh()
        {
            if (controls == null) return;
            bool available = HasGamepad;
            controls.ApplyAvailability(available);
            if (!available) SetScheme(ControlScheme.KeyboardMouse);
            GamepadAvailabilityChanged?.Invoke(available);
        }

        private void Update()
        {
            if (controls == null) return;
            if (controls.Gamepad.enabled && GamepadUsedThisFrame()) SetScheme(ControlScheme.Gamepad);
            else if (KeyboardMouseUsedThisFrame()) SetScheme(ControlScheme.KeyboardMouse);
        }

        private bool GamepadUsedThisFrame()
        {
            foreach (var action in controls.Gamepad.actions)
            {
                if (action.expectedControlType == "Vector2")
                {
                    if (action.ReadValue<Vector2>().sqrMagnitude > stickThreshold * stickThreshold) return true;
                }
                else if (action.IsPressed()) return true;
            }
            return false;
        }

        private bool KeyboardMouseUsedThisFrame()
        {
            foreach (var action in controls.Gameplay.actions)
            {
                if (action.expectedControlType == "Vector2")
                {
                    float threshold = action.name == nameof(InputActionId.Look) ? mouseThreshold : 0.1f;
                    if (action.ReadValue<Vector2>().sqrMagnitude > threshold * threshold) return true;
                }
                else if (action.IsPressed()) return true;
            }
            return false;
        }

        private void SetScheme(ControlScheme scheme)
        {
            if (ActiveScheme == scheme) return;
            ActiveScheme = scheme;
            SchemeChanged?.Invoke(scheme);
        }
    }
}
