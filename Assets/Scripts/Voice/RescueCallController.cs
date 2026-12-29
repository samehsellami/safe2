using System;
using System.Collections;
using System.Collections.Generic;
using SafeGestures.Core;
using SafeGestures.Data;
using SafeGestures.Scenario;
using SafeGestures.UI;
using UnityEngine;

namespace SafeGestures.Voice
{
    /// <summary>
    /// Appel des secours : choix du numéro (15 / 112), message structuré (lieu, victime, état, gestes) donné
    /// au clic sur le téléphone ou à la voix, consignes du régulateur, raccrochage autorisé après l'arrivée des secours.
    /// </summary>
    public sealed class RescueCallController : MonoBehaviour, IRescueCall
    {
        private enum CallState { Closed, Dialing, Message, Connected }

        private static readonly Dictionary<string, string> VoiceItemIds = new Dictionary<string, string>
        {
            { "msg_lieu", "lieu" }, { "msg_victime", "victime" }, { "msg_etat", "etat" }, { "msg_gestes", "gestes" }
        };

        [SerializeField] private AlertDialogController dialog;
        [SerializeField] private FeedbackController feedback;
        [Tooltip("Vide = définition du GameManager.")]
        [SerializeField] private ChokeScenarioDefinition definitionOverride;
        [Tooltip("Durée d'affichage des consignes du régulateur avant que le téléphone ne se range.")]
        [SerializeField] private float instructionDisplayTime = 5f;

        private readonly HashSet<string> givenItems = new HashSet<string>();
        private ChokeScenarioDefinition definition;
        private CallState state = CallState.Closed;
        private bool rescueArrived;
        private bool callViaVoice;
        private Coroutine minimize;

        public event Action<string, bool> NumberDialed;
        public event Action<string, bool, bool> MessageItemGiven;
        public event Action AlertCompleted;
        public event Action<bool> HungUp;

        public bool IsOpen => state != CallState.Closed;
        public bool IsConnected => state == CallState.Message || state == CallState.Connected;
        public bool IsDialogVisible => dialog != null && dialog.IsVisible;
        public string DialedNumber { get; private set; }

        private void Start()
        {
            definition = definitionOverride ? definitionOverride : GameManager.EnsureExists().ChokeScenario;
            dialog.NumberChosen += number => Dial(number, false);
            dialog.ItemChosen += (id, correct) => GiveItem(id, correct, false);
            dialog.MessageFinished += FinishMessage;
            dialog.HangUpClicked += HangUp;
            dialog.CloseClicked += dialog.Hide;
        }

        /// <summary>Ouvre le téléphone : compose un nouvel appel, ou réaffiche l'appel en cours.</summary>
        public void Open(string preselectedNumber, bool viaVoice)
        {
            StopMinimize();
            switch (state)
            {
                case CallState.Closed:
                    state = CallState.Dialing;
                    callViaVoice = viaVoice;
                    dialog.ShowDial();
                    if (!string.IsNullOrEmpty(preselectedNumber)) Dial(preselectedNumber, viaVoice);
                    break;
                case CallState.Dialing:
                    dialog.ShowDial();
                    if (!string.IsNullOrEmpty(preselectedNumber)) Dial(preselectedNumber, viaVoice);
                    break;
                case CallState.Message:
                    dialog.ShowMessage(definition.messageItems, definition.reliefOutcome);
                    break;
                case CallState.Connected:
                    dialog.ShowCall(RegulatorText(), rescueArrived);
                    break;
            }
        }

        public void HandleVoiceCommand(string commandId)
        {
            switch (commandId)
            {
                case "call_15":
                    if (state == CallState.Dialing) Dial("15", true);
                    break;
                case "call_112":
                    if (state == CallState.Dialing) Dial("112", true);
                    break;
                case "hang_up":
                    HangUp();
                    break;
                default:
                    if (VoiceItemIds.TryGetValue(commandId, out var itemId)) GiveItem(itemId, true, true);
                    break;
            }
        }

        public void NotifyRescueArrived()
        {
            rescueArrived = true;
            if (state != CallState.Connected) return;
            StopMinimize();
            dialog.ShowCall(RegulatorText(), true);
            feedback.ShowSubtitle("Régulateur : « Les secours sont avec vous. Vous pouvez raccrocher. Merci pour votre aide. »", 4f, "reg_raccrochez");
        }

        public void ConnectDirect(string number)
        {
            DialedNumber = number;
            state = CallState.Connected;
            dialog.Hide();
        }

        private void Dial(string number, bool viaVoice)
        {
            if (state != CallState.Dialing) return;
            DialedNumber = number;
            state = CallState.Message;
            NumberDialed?.Invoke(number, viaVoice || callViaVoice);
            bool samu = number == "15";
            feedback.ShowSubtitle(samu
                    ? "Régulateur du SAMU : « SAMU, j'écoute. Où êtes-vous, que se passe-t-il ? »"
                    : "Opérateur du 112 : « Numéro d'urgence, je vous mets en relation avec le SAMU. Que se passe-t-il ? »",
                4f, samu ? "reg_15_accueil" : "reg_112_accueil");
            dialog.ShowMessage(definition.messageItems, definition.reliefOutcome);
        }

        private void GiveItem(string itemId, bool correct, bool viaVoice)
        {
            if (state != CallState.Message) return;
            if (correct && givenItems.Contains(itemId)) return;
            MessageItemGiven?.Invoke(itemId, correct, viaVoice);
            dialog.MarkItem(itemId, correct);
            if (!correct)
            {
                feedback.ShowSubtitle("Régulateur : « Pouvez-vous préciser ? »", 2.5f, "reg_precisez");
                return;
            }
            givenItems.Add(itemId);
            if (givenItems.Count >= definition.messageItems.Count) FinishMessage();
        }

        private void FinishMessage()
        {
            if (state != CallState.Message) return;
            state = CallState.Connected;
            AlertCompleted?.Invoke();
            dialog.ShowCall(RegulatorText(), false);
            feedback.ShowSubtitle("Régulateur : « " + RegulatorText() + " »", 5f,
                definition.reliefOutcome == ReliefOutcome.UnconsciousBreathing ? "reg_consignes_pls" : "reg_consignes");
            minimize = StartCoroutine(MinimizeAfterDelay());
        }

        private void HangUp()
        {
            if (state != CallState.Connected) return;
            bool early = !rescueArrived;
            HungUp?.Invoke(early);
            if (early)
            {
                feedback.ShowSubtitle("Régulateur : « Ne raccrochez pas, restez en ligne jusqu'à l'arrivée des secours ! »", 3f, "reg_ne_raccrochez_pas");
                return;
            }
            state = CallState.Closed;
            dialog.Hide();
        }

        private string RegulatorText()
        {
            if (rescueArrived) return "Les secours sont avec vous. Vous pouvez raccrocher.";
            return definition.reliefOutcome == ReliefOutcome.UnconsciousBreathing
                ? "Je vous envoie une équipe. Laissez-la en PLS, surveillez sa respiration en permanence et ne raccrochez pas."
                : "Je vous envoie une équipe. Laissez-la dans la position où elle se sent le mieux, surveillez sa respiration, parlez-lui. Ne raccrochez pas.";
        }

        private IEnumerator MinimizeAfterDelay()
        {
            yield return new WaitForSeconds(instructionDisplayTime);
            if (state == CallState.Connected && !rescueArrived) dialog.Hide();
            minimize = null;
        }

        private void StopMinimize()
        {
            if (minimize == null) return;
            StopCoroutine(minimize);
            minimize = null;
        }
    }
}
