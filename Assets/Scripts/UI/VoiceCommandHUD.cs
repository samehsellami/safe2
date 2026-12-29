using System.Collections.Generic;
using SafeGestures.Core;
using SafeGestures.Input;
using SafeGestures.Voice;
using UnityEngine;
using UnityEngine.UIElements;

namespace SafeGestures.UI
{
    /// <summary>
    /// Indicateur vocal du HUD : micro actif, dernière phrase entendue et sa confiance.
    /// En mode repli (pas de reconnaissance Windows), affiche les commandes du contexte : 1–4, flèches + Entrée,
    /// croix directionnelle + A, ou clic.
    /// </summary>
    public sealed class VoiceCommandHUD : MonoBehaviour
    {
        [SerializeField] private HudController hud;

        private VisualElement panel, list;
        private Label status, last;
        private VoiceCommandRecognizer voice;
        private SafeGesturesInputActions controls;
        private readonly List<Button> buttons = new List<Button>();
        private readonly List<string> ids = new List<string>();
        private int selected;
        private float lastNavigate;

        /// <summary>Vrai quand le menu de repli est ouvert (bloque les gestes).</summary>
        public bool MenuOpen => voice != null && voice.IsListening && voice.UsesFallback;

        private void Start()
        {
            var gm = GameManager.EnsureExists();
            voice = gm.Voice;
            controls = gm.Controls;
            panel = hud.Root.Q("voice-panel");
            list = hud.Root.Q("voice-list");
            status = hud.Root.Q<Label>("voice-status");
            last = hud.Root.Q<Label>("voice-last");
            panel.style.display = DisplayStyle.None;

            voice.ListeningChanged += OnListeningChanged;
            voice.CommandRecognized += OnRecognized;
            voice.ContextChanged += Rebuild;
        }

        private void OnDestroy()
        {
            if (voice == null) return;
            voice.ListeningChanged -= OnListeningChanged;
            voice.CommandRecognized -= OnRecognized;
            voice.ContextChanged -= Rebuild;
        }

        private bool heardSomething;

        private void OnListeningChanged(bool listening)
        {
            panel.style.display = listening ? DisplayStyle.Flex : DisplayStyle.None;
            if (!listening)
            {
                // Rien de reconnu : on le dit, avec la solution, au lieu de ne rien afficher.
                if (!heardSomething && !voice.UsesFallback)
                {
                    var fb = FindAnyObjectByType<FeedbackController>();
                    if (fb != null)
                        fb.ShowMessage(SafeGestures.Scenario.FeedbackLevel.Warning,
                            string.IsNullOrEmpty(voice.LastHeard)
                                ? "Micro : rien entendu. Maintenez V et dites « Appelle le quinze », ou appelez avec la touche " + GuideOverlay.K(UnityEngine.InputSystem.Key.Q) + "."
                                : $"Commande non comprise (« {voice.LastHeard} »). Dites « Appelle le quinze », ou appelez avec la touche " + GuideOverlay.K(UnityEngine.InputSystem.Key.Q) + ".",
                            null);
                }
                return;
            }
            heardSomething = false;
            status.text = voice.UsesFallback
                ? "Menu vocal (repli) — choisissez une phrase :"
                : "Micro actif — parlez maintenant (ex. « Appelle le quinze »)";
            Rebuild();
        }

        private void OnRecognized(string id, float confidence, bool viaFallback)
        {
            heardSomething = true;
            last.text = viaFallback ? $"Choisi : {voice.LastHeard}" : $"Entendu : « {voice.LastHeard} » ({Mathf.RoundToInt(confidence * 100f)} %)";
        }

        private void Rebuild()
        {
            list.Clear();
            buttons.Clear();
            ids.Clear();
            selected = 0;
            bool fallback = voice.UsesFallback;
            int index = 0;
            foreach (var command in voice.ContextCommands)
            {
                string id = command.id;
                string example = command.phrases.Count > 0 ? command.phrases[0] : command.label;
                if (fallback)
                {
                    var button = new Button(() => voice.SubmitFallback(id)) { text = (index < 4 ? $"{index + 1}. " : "   ") + $"« {example} »" };
                    button.AddToClassList("voice-choice");
                    list.Add(button);
                    buttons.Add(button);
                    ids.Add(id);
                }
                else
                {
                    var hint = new Label($"« {example} »");
                    hint.AddToClassList("voice-hint");
                    list.Add(hint);
                }
                index++;
            }
            Highlight();
        }

        private void Update()
        {
            if (!MenuOpen || controls == null || ids.Count == 0 || GuidePrefs.XrActive) return;

            for (int i = 0; i < 4 && i < ids.Count; i++)
                if (controls.WasPressedThisFrame(UIActionId.Choice1 + i)) { voice.SubmitFallback(ids[i]); return; }

            float y = controls.ReadNavigate().y;
            if (Mathf.Abs(y) > 0.5f && Time.unscaledTime - lastNavigate > 0.2f)
            {
                lastNavigate = Time.unscaledTime;
                selected = (selected + (y < 0f ? 1 : -1) + ids.Count) % ids.Count;
                Highlight();
            }
            if (controls.WasPressedThisFrame(UIActionId.Submit)) voice.SubmitFallback(ids[selected]);
        }

        private void Highlight()
        {
            for (int i = 0; i < buttons.Count; i++) buttons[i].EnableInClassList("voice-choice--selected", i == selected);
        }
    }
}
