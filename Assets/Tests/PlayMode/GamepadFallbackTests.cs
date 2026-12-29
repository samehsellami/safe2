using System.Collections;
using NUnit.Framework;
using SafeGestures.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SafeGestures.Tests
{
    /// <summary>
    /// Fallback clavier/souris obligatoire : sans manette, seule la map Gameplay est active et fonctionnelle ;
    /// une manette branchée active la map Gamepad ; débranchée, le clavier/souris reste opérationnel.
    /// </summary>
    public sealed class GamepadFallbackTests : InputTestFixture
    {
        private const string AssetPath = "Assets/Scripts/Input/SafeGesturesInputActions.inputactions";

        private SafeGesturesInputActions controls;
        private GameObject host;

        private SafeGesturesInputActions LoadControls()
        {
#if UNITY_EDITOR
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
            Assert.IsNotNull(asset, "Asset .inputactions introuvable");
            return new SafeGesturesInputActions(asset);
#else
            Assert.Ignore("Test exécutable uniquement dans l'éditeur (chargement de l'asset).");
            return null;
#endif
        }

        public override void TearDown()
        {
            controls?.Dispose();
            if (host) Object.DestroyImmediate(host);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator WithoutGamepad_KeyboardAndMouseDriveTheActions()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            controls = LoadControls();
            host = new GameObject("Fallback");
            var fallback = host.AddComponent<GamepadFallback>();
            fallback.Initialize(controls);
            yield return null;

            Assert.IsFalse(fallback.HasGamepad);
            Assert.IsTrue(controls.Gameplay.enabled);
            Assert.IsFalse(controls.Gamepad.enabled);
            Assert.AreEqual(ControlScheme.KeyboardMouse, fallback.ActiveScheme);

            Press(keyboard.wKey);                           // Z sur AZERTY
            yield return null;
            Assert.Greater(controls.ReadMove().y, 0.5f);
            Release(keyboard.wKey);

            Press(mouse.leftButton);
            yield return null;
            Assert.IsTrue(controls.IsPressed(InputActionId.Shortcut_BackBlow));
            Release(mouse.leftButton);

            Press(keyboard.qKey);                           // touche « A » sur AZERTY
            yield return null;
            Assert.IsTrue(controls.IsPressed(InputActionId.Shortcut_Alert));
            Release(keyboard.qKey);

            Press(mouse.rightButton);
            yield return null;
            Assert.IsTrue(controls.IsPressed(InputActionId.LockPosition));
            Release(mouse.rightButton);
        }

        [UnityTest]
        public IEnumerator GamepadPluggedThenUnplugged_FallsBackToKeyboard()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            controls = LoadControls();
            host = new GameObject("Fallback");
            var fallback = host.AddComponent<GamepadFallback>();
            fallback.Initialize(controls);

            var gamepad = InputSystem.AddDevice<Gamepad>();
            yield return null;
            Assert.IsTrue(fallback.HasGamepad);
            Assert.IsTrue(controls.Gamepad.enabled);

            Press(gamepad.rightTrigger);
            yield return null;
            Assert.IsTrue(controls.IsPressed(InputActionId.Shortcut_Heimlich));
            Assert.AreEqual(ControlScheme.Gamepad, fallback.ActiveScheme);
            Release(gamepad.rightTrigger);

            InputSystem.RemoveDevice(gamepad);
            yield return null;
            Assert.IsFalse(fallback.HasGamepad);
            Assert.IsFalse(controls.Gamepad.enabled);
            Assert.AreEqual(ControlScheme.KeyboardMouse, fallback.ActiveScheme);

            Press(keyboard.eKey);
            yield return null;
            Assert.IsTrue(controls.IsPressed(InputActionId.Shortcut_Check), "le clavier fonctionne après débranchement");
            Release(keyboard.eKey);
        }
    }
}
