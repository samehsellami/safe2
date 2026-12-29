using SafeGestures.Core;
using SafeGestures.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace SafeGestures.UI
{
    /// <summary>
    /// Barre d'invites de commandes en bas du HUD, adaptée au dernier périphérique utilisé
    /// (clavier/souris AZERTY ou manette XInput). Indique aussi l'absence de manette (fallback actif).
    /// </summary>
    public sealed class GamepadPromptUI : MonoBehaviour
    {
        [SerializeField] private HudController hud;

        private VisualElement bar;
        private GamepadFallback fallback;

        private void Start()
        {
            if (!hud) hud = FindAnyObjectByType<HudController>();
            bar = hud.Root.Q("prompts-bar");
            fallback = GameManager.EnsureExists().Fallback;
            fallback.SchemeChanged += Render;
            fallback.GamepadAvailabilityChanged += OnAvailabilityChanged;
            Render(fallback.ActiveScheme);
        }

        private void OnDestroy()
        {
            if (fallback == null) return;
            fallback.SchemeChanged -= Render;
            fallback.GamepadAvailabilityChanged -= OnAvailabilityChanged;
        }

        private void OnAvailabilityChanged(bool available) => Render(fallback.ActiveScheme);

        private void Render(ControlScheme scheme)
        {
            bar.Clear();
            if (scheme == ControlScheme.Gamepad)
            {
                Add("LT", "Derrière la victime");
                Add("RT", "Claque / compression");
                Add("A", "Interagir");
                Add("Y", "Alerter");
                Add("X", "Respiration");
                Add("LB", "Voix");
                Add("View", "Mémo");
            }
            else
            {
                Add("C", "Derrière la victime");
                Add("Clic G", "Claque / compression");
                Add("A", "Alerter");
                Add("E", "Respiration");
                Add("V", "Voix");
                Add("Tab", "Mémo");
                if (!fallback.HasGamepad) Add("", "Manette absente : clavier/souris");
            }
        }

        private void Add(string key, string action)
        {
            var item = new VisualElement();
            item.AddToClassList("prompt");
            if (!string.IsNullOrEmpty(key))
            {
                var k = new Label(key);
                k.AddToClassList("prompt-key");
                item.Add(k);
            }
            var a = new Label(action);
            a.AddToClassList("prompt-action");
            item.Add(a);
            bar.Add(item);
        }
    }
}
