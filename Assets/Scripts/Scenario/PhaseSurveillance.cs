using SafeGestures.Data;
using SafeGestures.Evaluation;

namespace SafeGestures.Scenario
{
    /// <summary>
    /// P5 — Surveillance : victime consciente mais affaiblie (à genoux, respiration visible).
    /// L'apprenant vérifie la respiration (E maintenu 10 s en regardant la victime), reste auprès d'elle, lui parle,
    /// puis raccroche quand le régulateur l'y autorise (après l'arrivée des secours, Timeline P4).
    /// </summary>
    public sealed class PhaseSurveillance : IScenarioPhase
    {
        private ScenarioContext ctx;
        private bool breathingChecked;
        private bool talkedValid;
        private bool arrivalStarted;
        private bool rescueArrived;
        private bool completed;

        public string Label => "Surveillance";
        public bool IsComplete => completed;

        public void Enter(ScenarioContext context)
        {
            ctx = context;
            ctx.Feedback.SetPhase(5, Label);
            bool unconscious = ctx.Definition.reliefOutcome == ReliefOutcome.UnconsciousBreathing;
            ctx.Feedback.ShowInstruction("5. Surveiller",
                "Restez auprès de la victime. Vérifiez sa respiration : maintenez E (X) 10 s en la regardant. " +
                (unconscious ? "Maintenez-la en PLS. " : "Parlez-lui pour la rassurer (clic gauche sur la victime). ") +
                "Raccrochez seulement quand le régulateur vous l'autorise.", unconscious ? "inst_surveillance_pls" : "inst_surveillance");
            ctx.SetVoiceContext?.Invoke(new[] { "talk_reassure", "hang_up", "instruct_witness" });
            ctx.Target.SetBreathingVisible(true);
            ctx.Witness?.SetWaiting();

            ctx.Gestures.PressReleased += OnPress;
            ctx.Gestures.CheckReleased += OnCheckReleased;
            ctx.Gestures.VoiceCommand += OnVoice;
            ctx.Gestures.AlertRequested += OnShowPhone;
            ctx.RescueCall.HungUp += OnHungUp;
        }

        /// <summary>Touche A / bouton Y : ressort le téléphone (appel en cours) pour raccrocher.</summary>
        private void OnShowPhone()
        {
            ctx.RescueCall.Open(null, false);
        }

        public void Tick(ScenarioContext context)
        {
            ctx.CheckLeavingVictim();

            bool aimingVictim = ctx.Gestures.AimedZone != ZoneType.None && ctx.Gestures.AimedZone != ZoneType.Witness && ctx.Gestures.AimedZone != ZoneType.Phone;
            if (!breathingChecked && ctx.Gestures.IsCheckHeld)
            {
                bool inRange = ctx.DistanceToVictim() <= ctx.Definition.breathingCheckDistance;
                ctx.Hand?.SetHeldPose(HandPose.CheckingBreathing, true);
                if (inRange && aimingVictim)
                {
                    float p = ctx.Gestures.CheckHoldDuration / ctx.Definition.breathingCheckDuration;
                    ctx.Feedback.SetProgress("Respiration : regardez, écoutez, sentez", p);
                    if (p >= 1f) CompleteBreathingCheck();
                }
                else
                {
                    ctx.Feedback.SetProgress("Approchez-vous et regardez le visage de la victime", 0f);
                }
            }

            bool tasksDone = breathingChecked && (talkedValid || (ctx.Target.IsUnconscious && ctx.Target.IsInRecoveryPosition));
            if (tasksDone && !arrivalStarted)
            {
                arrivalStarted = true;
                ctx.Feedback.ShowMessage(FeedbackLevel.Info, "Le régulateur : « Restez avec elle, l'équipe arrive. »", "p4_equipe_arrive");
                ctx.Sequences.Play(SequenceId.RescueArrival, OnRescueArrived);
            }
        }

        private void CompleteBreathingCheck()
        {
            breathingChecked = true;
            ctx.LogEvent(ScenarioEventType.BreathingChecked);
            ctx.Feedback.HideProgress();
            ctx.Hand?.SetHeldPose(HandPose.CheckingBreathing, false);
            ctx.Feedback.ShowMessage(FeedbackLevel.Success, "La victime respire normalement.", "p4_respire");
            ctx.Haptics?.Play(HapticCue.Success, 0.5f);
        }

        private void OnCheckReleased(float duration)
        {
            ctx.Hand?.SetHeldPose(HandPose.CheckingBreathing, false);
            if (breathingChecked) return;
            ctx.Feedback.HideProgress();
            if (duration > 0.5f) ctx.RaiseError(ErrorCatalog.BreathingCheckInterrupted, false);
        }

        private void OnPress(GestureSample sample)
        {
            if (ctx.TryHandleRecoveryPosition(sample)) return;
            if (sample.Zone != ZoneType.Head && sample.Zone != ZoneType.Shoulder) return;
            if (talkedValid || ctx.Feedback.ChoicesOpen) return;
            AskTalk();
        }

        private void OnVoice(string commandId, bool viaFallback)
        {
            if (commandId == "talk_reassure" && !talkedValid) RecordTalk(true, true);
            else if (commandId == "hang_up") ctx.RescueCall.HandleVoiceCommand(commandId);
        }

        private void AskTalk()
        {
            ctx.Feedback.ShowChoices("Que dites-vous à la victime ?", new[]
            {
                "« Je reste avec vous, les secours arrivent. Restez assis, respirez calmement. »",
                "« Levez-vous, on va marcher un peu pour vous remettre. »"
            }, index => RecordTalk(index == 0, false));
        }

        private void RecordTalk(bool appropriate, bool viaVoice)
        {
            var e = ctx.LogEvent(ScenarioEventType.TalkedToVictim);
            e.valid = appropriate;
            e.viaVoice = viaVoice;
            if (appropriate)
            {
                talkedValid = true;
                ctx.Feedback.ShowMessage(FeedbackLevel.Success, "La victime se calme et reste au repos.", "p4_victime_calme");
            }
            else
            {
                ctx.RaiseError(ErrorCatalog.TalkInappropriate, false);
            }
        }

        private void OnRescueArrived()
        {
            rescueArrived = true;
            ctx.LogEvent(ScenarioEventType.RescueArrived);
            ctx.RescueCall.NotifyRescueArrived();
            ctx.Feedback.ShowMessage(FeedbackLevel.Info, "Les secours sont arrivés. Le régulateur vous autorise à raccrocher.", "p4_raccrochez");
        }

        private void OnHungUp(bool early)
        {
            if (early || !rescueArrived)
            {
                ctx.RaiseError(ErrorCatalog.HungUpEarly);
                return;
            }
            ctx.LogEvent(ScenarioEventType.HungUp);
            completed = true;
        }

        public void Exit(ScenarioContext context)
        {
            ctx.Gestures.PressReleased -= OnPress;
            ctx.Gestures.CheckReleased -= OnCheckReleased;
            ctx.Gestures.VoiceCommand -= OnVoice;
            ctx.Gestures.AlertRequested -= OnShowPhone;
            ctx.RescueCall.HungUp -= OnHungUp;
            ctx.Feedback.HideProgress();
        }

        /// <summary>Dernière phase jouable : aucun état à appliquer pour un rejeu ultérieur.</summary>
        public void FastForward(ScenarioContext context) { }
    }
}
