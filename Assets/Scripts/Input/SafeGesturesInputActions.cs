using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SafeGestures.Input
{
    /// <summary>Actions de jeu (mêmes noms dans les maps Gameplay et Gamepad).</summary>
    public enum InputActionId
    {
        Move,
        Look,
        Interact,
        Point,
        Shortcut_Alert,
        Shortcut_Check,
        Shortcut_BackBlow,
        Shortcut_Heimlich,
        OpenPad,
        VoiceActivation,
        Pause,
        LockPosition
    }

    /// <summary>Actions de la map UI.</summary>
    public enum UIActionId { Navigate, Submit, Cancel, Choice1, Choice2, Choice3, Choice4 }

    /// <summary>
    /// Enveloppe typée de SafeGesturesInputActions.inputactions.
    /// Map Gameplay = clavier/souris (toujours active : fallback obligatoire), map Gamepad = manette XInput
    /// (active seulement si une manette est branchée), map UI = navigation des dialogues.
    /// Les requêtes combinent les deux maps de jeu : l'apprenant peut alterner librement.
    /// </summary>
    public sealed class SafeGesturesInputActions : IDisposable
    {
        public const string GameplayMapName = "Gameplay";
        public const string GamepadMapName = "Gamepad";
        public const string UIMapName = "UI";

        private static readonly int GameplayCount = Enum.GetValues(typeof(InputActionId)).Length;
        private static readonly int UICount = Enum.GetValues(typeof(UIActionId)).Length;

        private readonly bool ownsAsset;
        private readonly InputAction[] gameplay = new InputAction[GameplayCount];
        private readonly InputAction[] gamepad = new InputAction[GameplayCount];
        private readonly InputAction[] ui = new InputAction[UICount];

        public InputActionAsset Asset { get; }
        public InputActionMap Gameplay { get; }
        public InputActionMap Gamepad { get; }
        public InputActionMap UI { get; }

        /// <param name="source">Asset .inputactions. Il est cloné pour ne pas modifier l'asset du projet en Play Mode.</param>
        public SafeGesturesInputActions(InputActionAsset source, bool cloneAsset = true)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            Asset = cloneAsset ? UnityEngine.Object.Instantiate(source) : source;
            ownsAsset = cloneAsset;

            Gameplay = Asset.FindActionMap(GameplayMapName, true);
            Gamepad = Asset.FindActionMap(GamepadMapName, true);
            UI = Asset.FindActionMap(UIMapName, true);

            foreach (InputActionId id in Enum.GetValues(typeof(InputActionId)))
            {
                gameplay[(int)id] = Gameplay.FindAction(id.ToString(), true);
                gamepad[(int)id] = Gamepad.FindAction(id.ToString(), true);
            }
            foreach (UIActionId id in Enum.GetValues(typeof(UIActionId)))
                ui[(int)id] = UI.FindAction(id.ToString(), true);
        }

        public InputAction GameplayAction(InputActionId id) => gameplay[(int)id];
        public InputAction GamepadAction(InputActionId id) => gamepad[(int)id];
        public InputAction UIAction(UIActionId id) => ui[(int)id];

        /// <summary>Déplacement normalisé : le plus ample des deux périphériques.</summary>
        public Vector2 ReadMove()
        {
            Vector2 a = gameplay[(int)InputActionId.Move].ReadValue<Vector2>();
            if (!Gamepad.enabled) return Vector2.ClampMagnitude(a, 1f);
            Vector2 b = gamepad[(int)InputActionId.Move].ReadValue<Vector2>();
            return Vector2.ClampMagnitude(b.sqrMagnitude > a.sqrMagnitude ? b : a, 1f);
        }

        /// <summary>Delta souris en pixels pour cette image.</summary>
        public Vector2 ReadMouseLook() => gameplay[(int)InputActionId.Look].ReadValue<Vector2>();

        /// <summary>Stick droit (-1..1) ; nul si la manette est absente.</summary>
        public Vector2 ReadStickLook() => Gamepad.enabled ? gamepad[(int)InputActionId.Look].ReadValue<Vector2>() : Vector2.zero;

        public bool IsPressed(InputActionId id) =>
            gameplay[(int)id].IsPressed() || (Gamepad.enabled && gamepad[(int)id].IsPressed());

        public bool WasPressedThisFrame(InputActionId id) =>
            gameplay[(int)id].WasPressedThisFrame() || (Gamepad.enabled && gamepad[(int)id].WasPressedThisFrame());

        public bool WasReleasedThisFrame(InputActionId id) =>
            gameplay[(int)id].WasReleasedThisFrame() || (Gamepad.enabled && gamepad[(int)id].WasReleasedThisFrame());

        public bool WasPressedThisFrame(UIActionId id) => UI.enabled && ui[(int)id].WasPressedThisFrame();

        public Vector2 ReadNavigate() => UI.enabled ? ui[(int)UIActionId.Navigate].ReadValue<Vector2>() : Vector2.zero;

        /// <summary>Active les maps : Gameplay et UI toujours, Gamepad seulement si une manette est disponible.</summary>
        public void ApplyAvailability(bool gamepadAvailable)
        {
            Gameplay.Enable();
            UI.Enable();
            if (gamepadAvailable) Gamepad.Enable();
            else Gamepad.Disable();
        }

        public void Dispose()
        {
            Asset.Disable();
            if (!ownsAsset) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(Asset);
            else UnityEngine.Object.DestroyImmediate(Asset);
        }
    }
}
