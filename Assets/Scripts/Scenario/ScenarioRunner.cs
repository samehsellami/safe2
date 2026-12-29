using System;
using SafeGestures.Evaluation;
using UnityEngine;

namespace SafeGestures.Scenario
{
    /// <summary>
    /// Machine à états du scénario imposé : P1 Évaluation (obstruction partielle) > P2 Reconnaissance (totale) > P3 Désobstruction
    /// > P4 Alerte > P5 Surveillance > Débriefing.
    /// Gère aussi les interactions disponibles dans toutes les phases (consignes au témoin).
    /// Indépendant de la scène : piloté par ScenarioController en jeu et directement par les tests PlayMode.
    /// </summary>
    public sealed class ScenarioRunner
    {
        public const int PlayablePhaseCount = 5;

        private readonly ScenarioContext ctx;
        private readonly IScenarioPhase[] phases;
        private int index = -1;
        private bool witnessInstructed;

        public event Action<SharedEvaluationModel> Completed;

        public int PhaseIndex => index;
        public IScenarioPhase Current => index >= 0 && index < phases.Length ? phases[index] : null;
        public bool IsFinished { get; private set; }

        public ScenarioRunner(ScenarioContext context)
        {
            ctx = context ?? throw new ArgumentNullException(nameof(context));
            phases = new IScenarioPhase[]
            {
                new PhaseEvaluation(),
                new PhaseReconnaissance(),
                new PhaseDesobstruction(),
                new PhaseAlerte(),
                new PhaseSurveillance(),
                new PhaseDebriefing()
            };
        }

        /// <param name="startPhase">0 = début normal ; 1..4 = rejeu d'une sous-phase (les phases précédentes sont appliquées instantanément).</param>
        /// <param name="isReplay">Vrai si la session est un rejeu d'erreur (résultat non transmis au LMS).</param>
        public void Start(int startPhase, bool isReplay)
        {
            startPhase = Mathf.Clamp(startPhase, 0, PlayablePhaseCount - 1);
            ctx.IsReplay = isReplay;
            for (int i = 0; i < startPhase; i++)
            {
                ctx.PhaseIndex = i;
                phases[i].FastForward(ctx);
            }

            ctx.LogEvent(ScenarioEventType.ScenarioStarted);
            ctx.Gestures.PressReleased += OnGlobalPress;
            ctx.Gestures.PointedAt += OnPointed;
            ctx.Gestures.VoiceCommand += OnGlobalVoice;
            Enter(startPhase);
        }

        public void Tick()
        {
            if (IsFinished || Current == null) return;
            var phase = Current;
            phase.Tick(ctx);
            if (!phase.IsComplete) return;

            phase.Exit(ctx);
            if (phase is PhaseDebriefing debriefing)
            {
                IsFinished = true;
                ctx.Gestures.PressReleased -= OnGlobalPress;
                ctx.Gestures.PointedAt -= OnPointed;
                ctx.Gestures.VoiceCommand -= OnGlobalVoice;
                Completed?.Invoke(debriefing.Result);
                return;
            }
            Enter(index + 1);
        }

        private void Enter(int phaseIndex)
        {
            index = phaseIndex;
            ctx.PhaseIndex = phaseIndex;
            phases[phaseIndex].Enter(ctx);
        }

        private void OnGlobalPress(GestureSample sample)
        {
            if (sample.Zone == ZoneType.Witness) AskWitness();
        }

        private void OnPointed(ZoneType zone)
        {
            if (zone != ZoneType.Witness) return;
            ctx.Hand?.PlayOverride(HandPose.Pointing, 1.2f);
            AskWitness();
        }

        private void OnGlobalVoice(string commandId, bool viaFallback)
        {
            if (commandId == "instruct_witness" && !witnessInstructed) RecordWitness(true, true);
        }

        private void AskWitness()
        {
            if (witnessInstructed)
            {
                ctx.Feedback.ShowMessage(FeedbackLevel.Info, "Le témoin est déjà parti prévenir l'accueil.");
                return;
            }
            if (ctx.Feedback.ChoicesOpen) return;
            ctx.Feedback.ShowChoices("Que demandez-vous au témoin ?", new[]
            {
                "« Prévenez l'accueil, faites venir de l'aide et guidez les secours jusqu'ici ! »",
                "« Filmez la scène, ça pourra servir. »"
            }, choice => RecordWitness(choice == 0, false));
        }

        private void RecordWitness(bool appropriate, bool viaVoice)
        {
            var e = ctx.LogEvent(ScenarioEventType.WitnessInstructed);
            e.valid = appropriate;
            e.viaVoice = viaVoice;
            if (!appropriate)
            {
                ctx.RaiseError(ErrorCatalog.WitnessWrongInstruction, false);
                return;
            }
            witnessInstructed = true;
            ctx.Witness?.Instruct();
            ctx.Feedback.ShowMessage(FeedbackLevel.Success, "Le témoin part prévenir l'accueil.", "fb_temoin_part");
        }
    }
}
