using SafeGestures.Evaluation;
using SafeGestures.UI;
using UnityEngine;

namespace SafeGestures.Scenario
{
    /// <summary>
    /// P3 — Désobstruction : séries de 5 claques dans le dos (collider dos, force = durée d'appui), puis 5 compressions
    /// abdominales (collider abdomen, 1 toutes les 2 s, profondeur = durée d'appui, relâchement complet), en alternance.
    /// Scénario imposé : les claques n'expulsent pas l'objet ; il est expulsé au 5e appui abdominal valide (cumulé).
    /// </summary>
    public sealed class PhaseDesobstruction : IScenarioPhase
    {
        private ScenarioContext ctx;
        private int validThrusts;
        private bool relieved;
        private bool reliefSequenceDone;
        private bool switchAnnounced;

        public string Label => "Désobstruction";
        public bool IsComplete => relieved && reliefSequenceDone;

        public void Enter(ScenarioContext context)
        {
            ctx = context;
            ctx.Feedback.SetPhase(3, Label);
            int nb = ctx.BackBlows.MaxPerSeries, nt = ctx.Thrusts.MaxPerSeries;
            bool psc1 = nb == 5 && nt == 5; // les voix off pré-enregistrées disent « cinq » : sinon on lit le texte affiché
            // Guide simplifié : la série de claques dans le dos suffit à expulser l'objet (pas de compressions abdominales).
            ctx.Feedback.ShowInstruction("3. Désobstruer",
                $"Placez-vous derrière la victime et penchez-la en avant. {Cap(GestureText.Blows(nb))} entre les omoplates : l'objet va sortir.",
                null);
            ctx.SetVoiceContext?.Invoke(new[] { "instruct_witness" });
            ctx.UpdateGestureHud();
            ctx.Gestures.PressReleased += OnPress;
            ctx.Gestures.LockChanged += ctx.HandleLock;
            ctx.Gestures.AlertRequested += OnAlertTooEarly;
        }

        public void Tick(ScenarioContext context) => ctx.UpdateGestureHud();

        private void OnAlertTooEarly() => ctx.RaiseError(ErrorCatalog.AlertTooEarly, false);

        private void OnPress(GestureSample sample)
        {
            if (relieved) return;
            if (sample.Zone == ZoneType.Witness || sample.Zone == ZoneType.Phone || sample.Zone == ZoneType.None) return;

            if (!ctx.Pose.IsLocked && !ctx.TryAutoLock())
            {
                ctx.RaiseError(ErrorCatalog.NotLockedBehind, false);
                return;
            }

            if (ctx.SimpleGestures)
            {
                // Mode simplifié : un clic n'importe où sur la victime = le geste attendu (claque, puis compression).
                var zone = ctx.BackBlows.SeriesComplete ? ZoneType.Abdomen : ZoneType.Back;
                sample = new GestureSample(zone, Mathf.Max(sample.HoldDuration, 0.5f), 1f, sample.Time);
            }

            switch (sample.Zone)
            {
                case ZoneType.Back:
                    HandleBackBlow(sample);
                    break;
                case ZoneType.Abdomen:
                    HandleThrust(sample);
                    break;
                default:
                    ctx.RaiseError(ErrorCatalog.BackBlowZoneWrong);
                    ctx.Hand?.Tremble(0.6f, 0.4f);
                    break;
            }
        }

        private static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        private void HandleBackBlow(in GestureSample sample)
        {
            var verdict = ctx.BackBlows.Validate(sample);
            var e = ctx.LogEvent(ScenarioEventType.BackBlow);
            Fill(e, sample, verdict);

            ctx.Quality.Add(GestureKind.BackBlow, sample, verdict, ctx.Definition.backBlowMinHold);
            ctx.Target.ReactToBackBlow(verdict.Force01);
            ctx.Haptics?.Play(HapticCue.BackBlow, Mathf.Max(0.35f, verdict.Force01));
            ctx.Hand?.Impulse(new Vector3(0f, -0.06f, 0.02f) * Mathf.Max(0.3f, verdict.Force01));

            if (verdict.CountExceeded) ctx.RaiseError(ErrorCatalog.BackBlowCountExceeded);
            else if (!verdict.PlacementOk) { ctx.RaiseError(ErrorCatalog.BackBlowZoneWrong); ctx.Hand?.Tremble(0.6f, 0.4f); }
            else if (!verdict.ForceOk) { ctx.RaiseError(ErrorCatalog.BackBlowForceLow, false); ctx.Hand?.Tremble(0.8f, 0.5f); }
            else ctx.Feedback.ShowMessage(FeedbackLevel.Success, ctx.BackBlows.MaxPerSeries == 1 ? "Claque donnée." : $"Claque {verdict.SeriesCount} sur {ctx.BackBlows.MaxPerSeries}");

            // Série de claques terminée : l'objet est expulsé (guide simplifié, uniquement les claques dans le dos).
            if (ctx.BackBlows.SeriesComplete && !switchAnnounced)
            {
                switchAnnounced = true;
                if (!relieved) Relieve();
            }
            ctx.UpdateGestureHud();
        }

        private void HandleThrust(in GestureSample sample)
        {
            bool seriesReady = ctx.BackBlows.SeriesComplete;
            if (!seriesReady && ctx.BackBlows.TotalCount == 0) ctx.RaiseError(ErrorCatalog.HeimlichBeforeBackBlows);
            else if (!seriesReady) ctx.Feedback.ShowMessage(FeedbackLevel.Warning, $"Donnez d'abord {GestureText.Blows(ctx.BackBlows.MaxPerSeries)} dans le dos.", null);

            var verdict = ctx.Thrusts.Validate(sample);
            var e = ctx.LogEvent(ScenarioEventType.AbdominalThrust);
            Fill(e, sample, verdict);
            if (!seriesReady) e.valid = false;

            ctx.Quality.Add(GestureKind.AbdominalThrust, sample, verdict, ctx.Definition.thrustMinHold);
            ctx.Target.ReactToThrust(verdict.Force01);
            ctx.Haptics?.Play(HapticCue.Heimlich, Mathf.Max(0.35f, verdict.Force01));
            ctx.Hand?.Impulse(new Vector3(0f, 0.03f, 0.07f) * Mathf.Max(0.3f, verdict.Force01));

            if (!seriesReady)
            {
                ctx.UpdateGestureHud();
                return;
            }

            if (verdict.CountExceeded) ctx.RaiseError(ErrorCatalog.HeimlichCountExceeded);
            else if (!verdict.PlacementOk) { ctx.RaiseError(ErrorCatalog.HeimlichZoneWrong); ctx.Hand?.Tremble(0.6f, 0.4f); }
            else if (!verdict.ForceOk) { ctx.RaiseError(ErrorCatalog.HeimlichForceLow, false); ctx.Hand?.Tremble(0.8f, 0.5f); }
            else if (!verdict.ReleaseOk) ctx.RaiseError(ErrorCatalog.HeimlichNoRelease, false);
            else if (verdict.TooFast) ctx.RaiseError(ErrorCatalog.HeimlichRhythmFast, false);
            else if (verdict.TooSlow) ctx.RaiseError(ErrorCatalog.HeimlichRhythmSlow, false);
            else
            {
                validThrusts++;
                ctx.Feedback.ShowMessage(FeedbackLevel.Success, ctx.Thrusts.MaxPerSeries == 1 ? "Compression donnée." : $"Compression {verdict.SeriesCount} sur {ctx.Thrusts.MaxPerSeries}");
            }

            if (validThrusts >= ctx.Definition.validThrustsForRelief)
            {
                Relieve();
                return;
            }

            if (ctx.Thrusts.SeriesComplete)
            {
                ctx.Feedback.ShowMessage(FeedbackLevel.Info, $"L'objet n'est toujours pas expulsé : reprenez {GestureText.Blows(ctx.BackBlows.MaxPerSeries)} dans le dos.", null);
                ctx.BackBlows.ResetSeries();
                ctx.Thrusts.ResetSeries();
                switchAnnounced = false;
            }
            ctx.UpdateGestureHud();
        }

        private void Relieve()
        {
            relieved = true;
            ctx.LogEvent(ScenarioEventType.ObstructionRelieved);
            ctx.Target.Relieve();
            ctx.Haptics?.Play(HapticCue.Success, 1f);
            ctx.Feedback.ShowMessage(FeedbackLevel.Success, "L'objet est expulsé ! Vérifiez la bouche.", "p2_verifiez_bouche");
            ctx.Sequences.Play(SequenceId.Relief, () => reliefSequenceDone = true);
            ctx.UpdateGestureHud();
        }

        private static void Fill(ScenarioEvent e, in GestureSample sample, in GestureVerdict verdict)
        {
            e.valid = verdict.Valid;
            e.placementOk = verdict.PlacementOk;
            e.forceOk = verdict.ForceOk;
            e.releaseOk = verdict.ReleaseOk;
            e.rhythmOk = verdict.RhythmOk;
            e.value = sample.HoldDuration;
            e.placement = sample.Placement01;
        }

        public void Exit(ScenarioContext context)
        {
            ctx.Gestures.PressReleased -= OnPress;
            ctx.Gestures.LockChanged -= ctx.HandleLock;
            ctx.Gestures.AlertRequested -= OnAlertTooEarly;
            ctx.Pose.Unlock();
            ctx.Hand?.SetHeldPose(HandPose.BehindVictim, false);
            ctx.Target.SetRecovery(ctx.Definition.reliefOutcome);
        }

        public void FastForward(ScenarioContext context)
        {
            context.Target.Relieve();
            context.Target.SetRecovery(context.Definition.reliefOutcome);
            context.LogEvent(ScenarioEventType.ObstructionRelieved);
        }
    }
}
