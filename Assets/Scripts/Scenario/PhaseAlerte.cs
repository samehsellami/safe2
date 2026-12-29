using SafeGestures.Data;
using SafeGestures.Evaluation;

namespace SafeGestures.Scenario
{
    /// <summary>
    /// P4 — Alerte : touche A (AZERTY) / bouton Y ou commande vocale (« Appelle le 15 », « Appelle les secours »)
    /// > dialogue téléphone (15 ou 112) puis message structuré : lieu, victime, état, gestes.
    /// S'éloigner d'une victime inconsciente qui respire sans l'avoir mise en PLS > avertissement rouge.
    /// </summary>
    public sealed class PhaseAlerte : IScenarioPhase
    {
        private ScenarioContext ctx;
        private bool completed;
        private float reliefTime;
        private bool slowWarned;

        public string Label => "Alerte";
        public bool IsComplete => completed;

        public void Enter(ScenarioContext context)
        {
            ctx = context;
            reliefTime = ctx.Log.FirstTime(ScenarioEventType.ObstructionRelieved);
            if (reliefTime < 0f) reliefTime = ctx.Now;

            ctx.Feedback.SetPhase(4, Label);
            bool unconscious = ctx.Definition.reliefOutcome == ReliefOutcome.UnconsciousBreathing;
            ctx.Feedback.ShowInstruction("4. Alerter",
                (unconscious ? "La victime a perdu connaissance mais respire : mettez-la en PLS (clic sur l'épaule) avant de vous éloigner. " : string.Empty) +
                "Appelez le 15 ou le 112 : touche A (bouton Y) ou maintenez V (LB) et dites « Appelle le 15 ».",
                unconscious ? "inst_alerte_pls" : "inst_alerte");
            ctx.SetVoiceContext?.Invoke(new[] { "call_15", "call_112", "call_help", "msg_lieu", "msg_victime", "msg_etat", "msg_gestes", "instruct_witness" });

            ctx.Gestures.AlertRequested += OnAlert;
            ctx.Gestures.VoiceCommand += OnVoice;
            ctx.Gestures.PressReleased += OnPress;
            ctx.RescueCall.NumberDialed += OnDialed;
            ctx.RescueCall.MessageItemGiven += OnItem;
            ctx.RescueCall.AlertCompleted += OnCompleted;
        }

        public void Tick(ScenarioContext context)
        {
            ctx.CheckLeavingVictim();
            bool dialed = ctx.Log.Any(ScenarioEventType.EmergencyNumberDialed);
            if (!dialed && !slowWarned && ctx.Now - reliefTime > ctx.Definition.alertTimeLimit)
            {
                slowWarned = true;
                ctx.RaiseError(ErrorCatalog.AlertSlow);
            }
        }

        private void OnAlert()
        {
            // Ouvre un nouvel appel ou réaffiche l'appel en cours.
            ctx.RescueCall.Open(null, false);
        }

        private void OnVoice(string commandId, bool viaFallback)
        {
            switch (commandId)
            {
                case "call_15":
                    OpenByVoice("15");
                    break;
                case "call_112":
                    OpenByVoice("112");
                    break;
                case "call_help":
                    OpenByVoice(null);
                    break;
                default:
                    if (ctx.RescueCall.IsOpen) ctx.RescueCall.HandleVoiceCommand(commandId);
                    break;
            }
        }

        private void OpenByVoice(string number)
        {
            if (!ctx.RescueCall.IsOpen) ctx.RescueCall.Open(number, true);
            else if (number != null) ctx.RescueCall.HandleVoiceCommand(number == "15" ? "call_15" : "call_112");
        }

        private void OnPress(GestureSample sample) => ctx.TryHandleRecoveryPosition(sample);

        private void OnDialed(string number, bool viaVoice)
        {
            var e = ctx.LogEvent(ScenarioEventType.EmergencyNumberDialed);
            e.text = number;
            e.viaVoice = viaVoice;
        }

        private void OnItem(string itemId, bool correct, bool viaVoice)
        {
            var e = ctx.LogEvent(ScenarioEventType.MessageItemGiven);
            e.text = itemId;
            e.valid = correct;
            e.viaVoice = viaVoice;
        }

        private void OnCompleted()
        {
            completed = true;
            ctx.LogEvent(ScenarioEventType.AlertCompleted);
            int distinctValid = 0;
            foreach (var item in ctx.Definition.messageItems)
                if (ctx.Log.Any(ScenarioEventType.MessageItemGiven, e => e.valid && e.text == item.id)) distinctValid++;
            if (distinctValid < ctx.Definition.messageItems.Count) ctx.RaiseError(ErrorCatalog.MessageIncomplete, false);
        }

        public void Exit(ScenarioContext context)
        {
            ctx.Gestures.AlertRequested -= OnAlert;
            ctx.Gestures.VoiceCommand -= OnVoice;
            ctx.Gestures.PressReleased -= OnPress;
            ctx.RescueCall.NumberDialed -= OnDialed;
            ctx.RescueCall.MessageItemGiven -= OnItem;
            ctx.RescueCall.AlertCompleted -= OnCompleted;
        }

        public void FastForward(ScenarioContext context) => context.RescueCall.ConnectDirect("15");
    }
}
