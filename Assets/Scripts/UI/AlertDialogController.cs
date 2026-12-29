using System;
using System.Collections.Generic;
using SafeGestures.Core;
using SafeGestures.Data;
using SafeGestures.Input;
using UnityEngine;
using UnityEngine.UIElements;

namespace SafeGestures.UI
{
    /// <summary>
    /// Dialogue d'alerte en World Space : AlertDialog.uxml est rendu dans une RenderTexture affichée sur l'écran du
    /// téléphone tenu par la main FPS. La souris est projetée sur l'écran du téléphone (raycast caméra Overlay >
    /// coordonnées de texture > panneau UI Toolkit). Raccourcis : 1 = 15, 2 = 112, 1–4 = éléments, Retour arrière = ranger.
    /// </summary>
    public sealed class AlertDialogController : MonoBehaviour
    {
        [SerializeField] private UIDocument document;
        [Tooltip("Caméra Overlay qui rend la main et le téléphone (layer FirstPersonArms).")]
        [SerializeField] private Camera overlayCamera;
        [Tooltip("MeshCollider de l'écran du téléphone (coordonnées de texture).")]
        [SerializeField] private Collider screenCollider;

        private VisualElement phoneRoot, dialView, messageView, callView, itemsList;
        private Label headerTitle, regulatorText, callStatus, messagePrompt;
        private Button btn15, btn112, finishButton, hangUpButton;
        private readonly Dictionary<string, VisualElement> itemRows = new Dictionary<string, VisualElement>();
        private readonly List<(string id, bool correct)> keyboardTargets = new List<(string, bool)>();
        private SafeGesturesInputActions controls;

        public event Action<string> NumberChosen;
        public event Action<string, bool> ItemChosen;
        public event Action MessageFinished;
        public event Action HangUpClicked;
        public event Action CloseClicked;

        public bool IsVisible { get; private set; }

        private bool onScreen;

        private void OnEnable()
        {
            if (document.panelSettings == null)
            {
                // Réglages du téléphone perdus : le téléphone s'affiche à l'écran (à droite) au lieu de sa texture.
                Debug.LogWarning("[SafeGestures] PhoneDialog : PanelSettings manquant, téléphone affiché à l'écran.");
                document.panelSettings = UiBootstrap.FallbackPanel();
                document.enabled = false;
                document.enabled = true;
            }
            onScreen = document.panelSettings.targetTexture == null;
            var root = document.rootVisualElement;
            phoneRoot = root.Q("phone-root");
            dialView = root.Q("dial-view");
            messageView = root.Q("message-view");
            callView = root.Q("call-view");
            itemsList = root.Q("items-list");
            headerTitle = root.Q<Label>("header-title");
            regulatorText = root.Q<Label>("regulator-text");
            callStatus = root.Q<Label>("call-status");
            messagePrompt = root.Q<Label>("message-prompt");
            btn15 = root.Q<Button>("btn-15");
            btn112 = root.Q<Button>("btn-112");
            finishButton = root.Q<Button>("finish-button");
            hangUpButton = root.Q<Button>("hangup-button");

            btn15.clicked += () => NumberChosen?.Invoke("15");
            btn112.clicked += () => NumberChosen?.Invoke("112");
            finishButton.clicked += () => MessageFinished?.Invoke();
            hangUpButton.clicked += () => HangUpClicked?.Invoke();
            root.Q<Button>("close-button").clicked += () => CloseClicked?.Invoke();

            if (!onScreen) document.panelSettings.SetScreenToPanelSpaceFunction(ScreenToPanel);
            else
            {
                phoneRoot.style.position = Position.Absolute;
                phoneRoot.style.right = 40;
                phoneRoot.style.top = 20;
                phoneRoot.style.scale = new Scale(new Vector3(0.85f, 0.85f, 1f));
                phoneRoot.style.transformOrigin = new TransformOrigin(Length.Percent(100), Length.Percent(0));
            }
            Hide();
        }

        private void Start() => controls = GameManager.EnsureExists().Controls;

        private void Update()
        {
            if (!IsVisible || controls == null || GuidePrefs.XrActive) return; // XR : boutons A / B
            if (controls.WasPressedThisFrame(UIActionId.Cancel)) { CloseClicked?.Invoke(); return; }
            // En XR : A / B des manettes, et aussi touches 1 / 2 (non utilisées par le simulateur).

            if (dialView.style.display.value == DisplayStyle.Flex)
            {
                if (controls.WasPressedThisFrame(UIActionId.Choice1)) NumberChosen?.Invoke("15");
                else if (controls.WasPressedThisFrame(UIActionId.Choice2)) NumberChosen?.Invoke("112");
            }
            else if (messageView.style.display.value == DisplayStyle.Flex)
            {
                // 1–4 : choisit la bonne/mauvaise réponse dans l'ordre d'affichage des boutons de la première ligne non validée.
                for (int i = 0; i < 4 && i < keyboardTargets.Count; i++)
                {
                    if (!controls.WasPressedThisFrame(UIActionId.Choice1 + i)) continue;
                    ItemChosen?.Invoke(keyboardTargets[i].id, keyboardTargets[i].correct);
                    return;
                }
            }
        }

        public void ShowDial()
        {
            Show();
            headerTitle.text = "Appel d'urgence";
            SetView(dialView);
            btn15.Focus();
        }

        public void ShowMessage(IReadOnlyList<MessageItemDefinition> items, ReliefOutcome outcome)
        {
            Show();
            headerTitle.text = "En ligne avec le régulateur";
            messagePrompt.text = "Transmettez votre message (bouton ou voix) :";
            itemsList.Clear();
            itemRows.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var row = new VisualElement();
                row.AddToClassList("item-row");
                var label = new Label(item.label);
                label.AddToClassList("item-label");
                row.Add(label);

                // Ordre alterné pour que la bonne réponse ne soit pas toujours au même endroit.
                bool correctFirst = i % 2 == 0;
                AddChoice(row, item.id, correctFirst ? item.CorrectFor(outcome) : item.wrongText, correctFirst);
                AddChoice(row, item.id, correctFirst ? item.wrongText : item.CorrectFor(outcome), !correctFirst);
                itemsList.Add(row);
                itemRows[item.id] = row;
            }
            RefreshKeyboardTargets();
            SetView(messageView);
        }

        public void MarkItem(string itemId, bool correct)
        {
            if (!itemRows.TryGetValue(itemId, out var row)) return;
            row.EnableInClassList("item-row--ok", correct);
            row.EnableInClassList("item-row--wrong", !correct);
            if (correct) row.Query<Button>().ForEach(b => b.SetEnabled(false));
            RefreshKeyboardTargets();
        }

        public void ShowCall(string text, bool canHangUp)
        {
            Show();
            headerTitle.text = "Appel en cours";
            regulatorText.text = text;
            callStatus.text = canHangUp ? "Vous pouvez raccrocher." : "Restez en ligne.";
            hangUpButton.EnableInClassList("hangup--allowed", canHangUp);
            SetView(callView);
            hangUpButton.Focus();
        }

        public void Hide()
        {
            IsVisible = false;
            if (phoneRoot != null) phoneRoot.style.display = DisplayStyle.None;
        }

        private void Show()
        {
            IsVisible = true;
            phoneRoot.style.display = DisplayStyle.Flex;
        }

        private void SetView(VisualElement view)
        {
            dialView.style.display = view == dialView ? DisplayStyle.Flex : DisplayStyle.None;
            messageView.style.display = view == messageView ? DisplayStyle.Flex : DisplayStyle.None;
            callView.style.display = view == callView ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void AddChoice(VisualElement row, string itemId, string text, bool correct)
        {
            var button = new Button(() => ItemChosen?.Invoke(itemId, correct)) { text = text };
            button.AddToClassList("item-choice");
            button.userData = correct;
            row.Add(button);
        }

        public bool InDial => IsVisible && dialView.style.display.value == DisplayStyle.Flex;
        public bool InCall => IsVisible && callView.style.display.value == DisplayStyle.Flex;

        /// <summary>Boutons A (0) / B (1) des manettes XR : numéro, réponse au régulateur, fin du message, raccrocher.</summary>
        public void XrButton(int index)
        {
            if (!IsVisible) return;
            if (InDial) { NumberChosen?.Invoke(index == 0 ? "15" : "112"); return; }
            if (InCall) { if (index == 0) HangUpClicked?.Invoke(); return; }
            if (InMessage)
            {
                if (keyboardTargets.Count == 0) { if (index == 0) MessageFinished?.Invoke(); return; }
                if (index < keyboardTargets.Count) ItemChosen?.Invoke(keyboardTargets[index].id, keyboardTargets[index].correct);
            }
        }

        /// <summary>Défilement manuel de la liste (molette relayée par le mode XR).</summary>
        public void ScrollBy(float pixels)
        {
            var scroll = itemsList?.GetFirstAncestorOfType<ScrollView>();
            if (scroll != null) scroll.scrollOffset += new Vector2(0f, pixels);
        }

        public Texture PhoneTexture => document.panelSettings ? document.panelSettings.targetTexture : null;

        /// <summary>Question en cours du régulateur et ses deux réponses (affichées aussi sous le viseur par le guide).</summary>
        public string CurrentQuestion { get; private set; }
        public readonly List<string> CurrentAnswers = new List<string>();
        public bool InMessage => IsVisible && messageView != null && messageView.style.display.value == DisplayStyle.Flex;

        private void RefreshKeyboardTargets()
        {
            keyboardTargets.Clear();
            CurrentAnswers.Clear();
            CurrentQuestion = null;
            foreach (var kv in itemRows)
            {
                if (kv.Value.ClassListContains("item-row--ok")) continue;
                CurrentQuestion = kv.Value.Q<Label>()?.text;
                // Fait défiler la liste jusqu'à la question en cours (la molette ne passe pas toujours, en XR notamment).
                var row = kv.Value;
                var scroll = itemsList.GetFirstAncestorOfType<ScrollView>();
                if (scroll != null) row.schedule.Execute(() => scroll.ScrollTo(row)).StartingIn(50);
                kv.Value.Query<Button>().ForEach(b =>
                {
                    keyboardTargets.Add((kv.Key, b.userData is bool c && c));
                    CurrentAnswers.Add(b.text);
                });
                break;
            }
        }

        /// <summary>Projection écran > panneau : renvoie NaN si la souris ne survole pas l'écran du téléphone.</summary>
        private Vector2 ScreenToPanel(Vector2 screenPosition)
        {
            var invalid = new Vector2(float.NaN, float.NaN);
            if (!IsVisible || overlayCamera == null || screenCollider == null || document.panelSettings.targetTexture == null) return invalid;
            screenPosition.y = Screen.height - screenPosition.y;
            Ray ray = overlayCamera.ScreenPointToRay(screenPosition);
            if (!screenCollider.Raycast(ray, out RaycastHit hit, 3f)) return invalid;
            var rt = document.panelSettings.targetTexture;
            return new Vector2(hit.textureCoord.x * rt.width, (1f - hit.textureCoord.y) * rt.height);
        }
    }
}
