using System;
using System.Collections.Generic;
using SafeGestures.Data;
using SafeGestures.Evaluation;
using UnityEngine;

namespace SafeGestures.Scenario
{
    /// <summary>
    /// Tout ce dont les phases ont besoin, derrière des interfaces : le même code tourne dans la scène réelle
    /// et dans les tests PlayMode (victime factice, horloge manuelle, gestes scriptés).
    /// </summary>
    public sealed class ScenarioContext
    {
        private readonly Dictionary<string, float> lastErrorTime = new Dictionary<string, float>();
        private bool leaveWarned;

        public ChokeScenarioDefinition Definition { get; }
        public SharedScoreConfig ScoreConfig { get; }
        public IScenarioClock Clock { get; }
        public IGestureSource Gestures { get; }
        public ILearnerPose Pose { get; }
        public IChokeTarget Target { get; }
        public IFeedbackSink Feedback { get; }
        public IRescueCall RescueCall { get; }
        public ISequencePlayer Sequences { get; }
        public IHandPresenter Hand { get; }
        public IHapticSink Haptics { get; }
        public IWitness Witness { get; }
        /// <summary>Restreint les commandes vocales proposées (menu de repli) au contexte de la phase.</summary>
        public Action<string[]> SetVoiceContext { get; }

        public ScenarioEventLog Log { get; } = new ScenarioEventLog();
        public ChokeQualityMeter Quality { get; } = new ChokeQualityMeter();
        public BackBlowValidator BackBlows { get; }
        public HeimlichValidator Thrusts { get; }

        /// <summary>Index de la phase courante (0 = Reconnaissance … 3 = Surveillance).</summary>
        public int PhaseIndex { get; set; }
        public bool IsReplay { get; set; }

        /// <summary>Intervalle minimal entre deux affichages du même code d'erreur (le journal, lui, enregistre tout).</summary>
        public float ErrorMessageCooldown { get; set; } = 2.5f;

        public ScenarioContext(ChokeScenarioDefinition definition, SharedScoreConfig scoreConfig, IScenarioClock clock,
            IGestureSource gestures, ILearnerPose pose, IChokeTarget target, IFeedbackSink feedback, IRescueCall rescueCall,
            ISequencePlayer sequences, IHandPresenter hand = null, IHapticSink haptics = null, IWitness witness = null,
            Action<string[]> setVoiceContext = null)
        {
            Definition = definition ? definition : throw new ArgumentNullException(nameof(definition));
            ScoreConfig = scoreConfig ? scoreConfig : throw new ArgumentNullException(nameof(scoreConfig));
            Clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Gestures = gestures ?? throw new ArgumentNullException(nameof(gestures));
            Pose = pose ?? throw new ArgumentNullException(nameof(pose));
            Target = target ?? throw new ArgumentNullException(nameof(target));
            Feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
            RescueCall = rescueCall ?? throw new ArgumentNullException(nameof(rescueCall));
            Sequences = sequences ?? throw new ArgumentNullException(nameof(sequences));
            Hand = hand;
            Haptics = haptics;
            Witness = witness;
            SetVoiceContext = setVoiceContext;

            BackBlows = definition.CreateBackBlowValidator();
            Thrusts = definition.CreateHeimlichValidator();
        }

        public float Now => Clock.Now;

        public ScenarioEvent LogEvent(ScenarioEventType type) => Log.Add(type, Now, PhaseIndex);

        /// <summary>Enregistre l'erreur et affiche le message pédagogique associé (orange ou rouge).</summary>
        public void RaiseError(string code, bool withHaptic = true)
        {
            Log.AddError(code, Now, PhaseIndex);
            if (lastErrorTime.TryGetValue(code, out float last) && Now - last < ErrorMessageCooldown) return;
            lastErrorTime[code] = Now;

            var entry = ErrorCatalog.Get(code);
            Feedback.ShowMessage(entry.Severity == ErrorSeverity.Error ? FeedbackLevel.Error : FeedbackLevel.Warning, entry.Message, entry.VoiceId);
            if (withHaptic) Haptics?.Play(HapticCue.Error, entry.Severity == ErrorSeverity.Error ? 1f : 0.6f);
        }

        public Vector3 VictimPosition => Target.Root.position;

        public float DistanceToVictim()
        {
            Vector3 d = Pose.Position - VictimPosition;
            d.y = 0f;
            return d.magnitude;
        }

        /// <summary>Produit scalaire entre l'avant de la victime et la direction victime > apprenant (1 = pile devant).</summary>
        public float FacingDot()
        {
            Vector3 toLearner = Pose.Position - VictimPosition;
            toLearner.y = 0f;
            if (toLearner.sqrMagnitude < 0.0001f) return 0f;
            Vector3 forward = Target.Root.forward;
            forward.y = 0f;
            return Vector3.Dot(forward.normalized, toLearner.normalized);
        }

        public bool IsInFrontOfVictim() => DistanceToVictim() <= Definition.proximityDistance && FacingDot() > 0.3f;
        public bool IsBehindVictim() => DistanceToVictim() <= Definition.proximityDistance && FacingDot() < -0.3f;

        /// <summary>Gestes simplifiés (réglage de l'accueil) : un clic suffit, placement automatique derrière la victime.</summary>
        public bool SimpleGestures { get; set; }

        /// <summary>
        /// Mode gestes simplifiés : si l'apprenant est près de la victime, il est placé derrière elle automatiquement
        /// (plus besoin de la touche C). Renvoie vrai si l'apprenant est placé.
        /// </summary>
        public bool TryAutoLock()
        {
            if (Pose.IsLocked) return true;
            if (!SimpleGestures || DistanceToVictim() > 2.5f) return false;
            if (!Pose.TryLock(Target.LockAnchor, Target.Root)) return false;
            LogEvent(ScenarioEventType.LockedBehind);
            Hand?.SetHeldPose(HandPose.BehindVictim, true);
            return true;
        }

        /// <summary>Traitement commun du clic droit (verrouillage derrière la victime).</summary>
        public void HandleLock(bool pressed)
        {
            if (!pressed)
            {
                Pose.Unlock();
                return;
            }

            Vector3 toAnchor = Target.LockAnchor.position - Pose.Position;
            toAnchor.y = 0f;
            if (IsBehindVictim() && toAnchor.magnitude <= Definition.lockDistance)
            {
                if (Pose.TryLock(Target.LockAnchor, Target.Root))
                {
                    LogEvent(ScenarioEventType.LockedBehind);
                    Hand?.SetHeldPose(HandPose.BehindVictim, true);
                }
            }
            else if (IsInFrontOfVictim())
            {
                Feedback.ShowMessage(FeedbackLevel.Warning, ErrorCatalog.Get(ErrorCatalog.PositionFront).Message, "fb_placez_derriere");
            }
            else
            {
                Feedback.ShowMessage(FeedbackLevel.Info, "Approchez-vous de la victime, par l'arrière.", "fb_approchez");
            }
        }

        /// <summary>
        /// Surveille l'éloignement : quitter une victime inconsciente qui respire sans PLS > rouge ; sinon > orange.
        /// </summary>
        public void CheckLeavingVictim()
        {
            bool away = DistanceToVictim() > Definition.leaveDistance;
            if (!away)
            {
                leaveWarned = false;
                return;
            }
            if (leaveWarned) return;
            leaveWarned = true;
            RaiseError(Target.IsUnconscious && !Target.IsInRecoveryPosition ? ErrorCatalog.LeftWithoutPls : ErrorCatalog.LeftVictim);
        }

        /// <summary>Variante inconsciente : clic sur l'épaule = mise en PLS.</summary>
        public bool TryHandleRecoveryPosition(in GestureSample sample)
        {
            if (sample.Zone != ZoneType.Shoulder || !Target.IsUnconscious || Target.IsInRecoveryPosition) return false;
            Target.SetRecoveryPosition();
            LogEvent(ScenarioEventType.RecoveryPosition);
            Feedback.ShowMessage(FeedbackLevel.Success, "Victime installée en position latérale de sécurité.", "fb_pls_ok");
            Haptics?.Play(HapticCue.Success, 0.6f);
            return true;
        }

        public void UpdateGestureHud()
        {
            Feedback.SetCounters(BackBlows.SeriesCount, BackBlows.MaxPerSeries, Thrusts.SeriesCount, Thrusts.MaxPerSeries);
            Feedback.SetQuality(Quality.Quality);
        }
    }
}
