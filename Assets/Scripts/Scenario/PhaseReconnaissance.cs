using SafeGestures.Evaluation;

namespace SafeGestures.Scenario
{
    /// <summary>
    /// P2 — Reconnaissance de l'obstruction totale : la victime cesse de tousser, porte les mains à la gorge, ne parle plus
    /// (Timeline « passage en obstruction totale »). L'apprenant l'interpelle et pose l'analyse (choix), se place derrière
    /// (clic droit maintenu). Chrono &lt; 10 s depuis le passage en obstruction totale, sinon alerte orange ;
    /// plus de 3 s devant la victime > « Placez-vous derrière la victime ».
    /// </summary>
    public sealed class PhaseReconnaissance : IScenarioPhase
    {
        private static readonly string[] Choices =
        {
            "Elle ne peut plus parler, ni tousser, ni respirer : obstruction totale. Je me place derrière elle pour les claques dans le dos.",
            "Elle s'étouffe un peu : je continue à l'encourager à tousser.",
            "Elle fait un malaise : je l'allonge par terre."
        };

        private ScenarioContext ctx;
        private float enterTime;
        private float frontSince = -1f;
        private bool frontWarned;
        private bool slowWarned;
        private bool recognized;

        public string Label => "Reconnaissance";
        public bool IsComplete => recognized && ctx != null && ctx.Pose.IsLocked;

        public void Enter(ScenarioContext context)
        {
            ctx = context;
            enterTime = ctx.Now;
            ctx.LogEvent(ScenarioEventType.TotalObstructionOnset);
            ctx.Feedback.SetPhase(2, Label);
            ctx.Feedback.ShowInstruction("2. Reconnaître",
                "La situation change ! Interpellez de nouveau la victime (clic gauche sur l'épaule), analysez, " +
                "puis placez-vous DERRIÈRE elle en appuyant sur C (LT à la manette).", "inst_reconnaissance");
            ctx.SetVoiceContext?.Invoke(new[] { "instruct_witness" });
            ctx.Target.BeginChoking(false);
            ctx.Witness?.SetPanic(true);
            ctx.Sequences.Play(SequenceId.TotalObstructionOnset, null);

            ctx.Gestures.PressReleased += OnPress;
            ctx.Gestures.LockChanged += ctx.HandleLock;
        }

        public void Tick(ScenarioContext context)
        {
            if (recognized && !ctx.Pose.IsLocked) ctx.TryAutoLock(); // mode simplifié : placement automatique derrière
            if (!recognized && !slowWarned && ctx.Now - enterTime > ctx.Definition.recognitionTimeLimit)
            {
                slowWarned = true;
                ctx.RaiseError(ErrorCatalog.RecognitionSlow);
            }

            if (ctx.IsInFrontOfVictim())
            {
                if (frontSince < 0f) frontSince = ctx.Now;
                else if (!frontWarned && ctx.Now - frontSince > ctx.Definition.frontTolerance)
                {
                    frontWarned = true;
                    ctx.RaiseError(ErrorCatalog.PositionFront, false);
                }
            }
            else
            {
                frontSince = -1f;
                frontWarned = false;
            }
        }

        private void OnPress(GestureSample sample)
        {
            switch (sample.Zone)
            {
                case ZoneType.Shoulder:
                case ZoneType.Head:
                    if (recognized || ctx.Feedback.ChoicesOpen) return;
                    ctx.LogEvent(ScenarioEventType.ShoulderTapped).value = sample.HoldDuration;
                    ctx.Hand?.PlayOverride(HandPose.Reach, 0.8f);
                    ctx.Feedback.ShowMessage(FeedbackLevel.Info,
                        "« Vous vous étouffez ? » Elle fait oui de la tête, sans un son, les mains à la gorge.", "p1_reponse_totale");
                    ctx.Feedback.ShowChoices("Quelle est votre analyse ?", Choices, OnChoice);
                    break;
                case ZoneType.Back:
                case ZoneType.Abdomen:
                    if (!recognized)
                        ctx.Feedback.ShowMessage(FeedbackLevel.Info, "Interpellez d'abord la victime : touchez son épaule.", "p1_touchez_epaule");
                    break;
            }
        }

        private void OnChoice(int index)
        {
            var e = ctx.LogEvent(ScenarioEventType.ObstructionAssessed);
            e.text = CompetencyScorer.TotalTag;
            e.valid = index == 0;
            recognized = true;
            if (index != 0) ctx.RaiseError(ErrorCatalog.WrongAssessmentTotal);
            else ctx.Feedback.ShowMessage(FeedbackLevel.Success, "Obstruction totale : agissez vite !", "p1_obstruction_totale");
            if (!ctx.Pose.IsLocked)
                ctx.Feedback.ShowInstruction("2. Reconnaître", "Placez-vous derrière la victime et appuyez sur C (LT).", "inst_placez_derriere");
        }

        public void Exit(ScenarioContext context)
        {
            ctx.Gestures.PressReleased -= OnPress;
            ctx.Gestures.LockChanged -= ctx.HandleLock;
        }

        public void FastForward(ScenarioContext context)
        {
            context.Target.BeginChoking(true);
            context.Witness?.SetPanic(true);
            context.LogEvent(ScenarioEventType.TotalObstructionOnset);
            var anchor = context.Target.LockAnchor;
            context.Pose.Teleport(anchor.position, context.Target.Root.position);
        }
    }
}
