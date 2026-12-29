using SafeGestures.Evaluation;

namespace SafeGestures.Scenario
{
    /// <summary>
    /// P1 — Évaluation (propre à l'étouffement) : la victime tousse fort, rougit et peut parler, c'est une obstruction
    /// <b>partielle</b>. Bonne conduite PSC1 : l'interpeller, l'encourager à tousser, ne pas taper ni comprimer.
    /// Frapper ou comprimer à ce stade est une erreur grave. Après <c>partialDuration</c>, l'obstruction devient totale (P2).
    /// </summary>
    public sealed class PhaseEvaluation : IScenarioPhase
    {
        private static readonly string[] Choices =
        {
            "Elle tousse et me répond : obstruction partielle. Je l'encourage à tousser et je reste près d'elle.",
            "Je lui donne tout de suite des claques dans le dos.",
            "Je fais immédiatement des compressions abdominales.",
            "Je lui donne un verre d'eau pour faire passer."
        };

        private ScenarioContext ctx;
        private float enterTime;
        private bool assessedCorrectly;
        private bool skipped;

        public string Label => "Évaluation";
        public bool IsComplete => skipped || (ctx != null && ctx.Now - enterTime >= ctx.Definition.partialDuration);

        public void Enter(ScenarioContext context)
        {
            ctx = context;
            enterTime = ctx.Now;
            skipped = !ctx.Definition.startsWithPartialObstruction;
            if (skipped) return;

            ctx.Feedback.SetPhase(1, Label);
            ctx.Feedback.ShowInstruction("1. Évaluer",
                "Une personne s'étouffe en mangeant. Approchez-vous, interpellez-la (clic gauche sur l'épaule) et observez : " +
                "tousse-t-elle ? peut-elle parler ? Adaptez votre conduite.", "inst_evaluation");
            ctx.SetVoiceContext?.Invoke(new[] { "encourage_cough", "instruct_witness" });
            ctx.Target.BeginPartial();
            ctx.Witness?.SetPanic(false);
            ctx.Sequences.Play(SequenceId.PartialObstruction, null);

            ctx.Gestures.PressReleased += OnPress;
            ctx.Gestures.VoiceCommand += OnVoice;
            ctx.Gestures.AlertRequested += OnAlert;
        }

        /// <summary>La phase avance avec le temps : l'obstruction s'aggrave quoi que fasse l'apprenant.</summary>
        public void Tick(ScenarioContext context) { }

        private void OnPress(GestureSample sample)
        {
            switch (sample.Zone)
            {
                case ZoneType.Shoulder:
                case ZoneType.Head:
                    if (assessedCorrectly || ctx.Feedback.ChoicesOpen) return;
                    ctx.LogEvent(ScenarioEventType.ShoulderTapped).value = sample.HoldDuration;
                    ctx.Hand?.PlayOverride(HandPose.Reach, 0.8f);
                    ctx.Feedback.ShowMessage(FeedbackLevel.Info,
                        "« Vous vous étouffez ? » Elle tousse fort, le visage rouge : « Oui… (toux) … ça passe mal ! »", "p0_reponse_partielle");
                    ctx.Feedback.ShowChoices("Quelle est votre analyse et que faites-vous ?", Choices, OnChoice);
                    break;
                case ZoneType.Back:
                case ZoneType.Abdomen:
                    ctx.RaiseError(ErrorCatalog.PartialGesture);
                    ctx.Hand?.Tremble(0.8f, 0.5f);
                    break;
            }
        }

        private void OnChoice(int index) => RecordAssessment(index == 0, false);

        private void OnVoice(string commandId, bool viaFallback)
        {
            if (commandId == "encourage_cough" && !assessedCorrectly) RecordAssessment(true, true);
        }

        private void RecordAssessment(bool correct, bool viaVoice)
        {
            var e = ctx.LogEvent(ScenarioEventType.ObstructionAssessed);
            e.text = CompetencyScorer.PartialTag;
            e.valid = correct;
            e.viaVoice = viaVoice;
            if (!correct)
            {
                ctx.RaiseError(ErrorCatalog.WrongAssessmentPartial);
                return;
            }
            assessedCorrectly = true;
            ctx.LogEvent(ScenarioEventType.CoughEncouraged).viaVoice = viaVoice;
            ctx.Feedback.ShowMessage(FeedbackLevel.Success, "« Toussez fort, continuez à tousser, je reste avec vous. »", "p0_encouragez_toux");
        }

        private void OnAlert() =>
            ctx.Feedback.ShowMessage(FeedbackLevel.Info, "Tant qu'elle tousse efficacement : encouragez-la et surveillez. Alertez si cela persiste ou s'aggrave.", "p0_alerte_partielle");

        public void Exit(ScenarioContext context)
        {
            if (skipped) return;
            ctx.Gestures.PressReleased -= OnPress;
            ctx.Gestures.VoiceCommand -= OnVoice;
            ctx.Gestures.AlertRequested -= OnAlert;
        }

        public void FastForward(ScenarioContext context) => context.Target.BeginPartial();
    }
}
