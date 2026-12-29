using System;
using System.Collections.Generic;
using SafeGestures.Animations;
using SafeGestures.Core;
using SafeGestures.Evaluation;
using UnityEngine;
using UnityEngine.UIElements;

namespace SafeGestures.UI
{
    /// <summary>
    /// S04 — Débriefing : score par compétence (barre + seuil), verdict, timeline interactive des événements,
    /// relecture graphique des gestes (durée d'appui de chaque claque/compression vs seuils), liste des erreurs
    /// avec « Rejouer l'erreur » (recharge S03 sur la sous-phase), export du rapport PDF, accès au post-test.
    /// </summary>
    public sealed class DebriefingUI : MonoBehaviour
    {
        [SerializeField] private UIDocument document;
        [SerializeField] private MixamoAnimationDriver trainer;
        [SerializeField] private float pixelsPerSecond = 12f;

        private GameManager gm;
        private VisualElement root;
        private Label eventDetail, exportStatus;

        private void Start()
        {
            gm = GameManager.EnsureExists();
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            root = document.rootVisualElement;
            eventDetail = root.Q<Label>("event-detail");
            exportStatus = root.Q<Label>("export-status");
            root.Q<Button>("home-button").clicked += () => gm.LoadScene(SceneNames.Accueil);
            root.Q<Button>("posttest-button").clicked += () => gm.LoadScene(SceneNames.PostTest);
            root.Q<Button>("export-button").clicked += ExportPdf;

            var model = gm.Session.LastEvaluation;
            var log = gm.Session.LastLog;
            if (model == null || log == null)
            {
                root.Q<Label>("verdict-label").text = "Aucun résultat : jouez d'abord le scénario.";
                root.Q<Button>("export-button").SetEnabled(false);
                root.Q<Button>("posttest-button").SetEnabled(false);
                return;
            }

            BuildHeader(model);
            BuildScores(model);
            BuildTimeline(model, log);
            BuildGestureGraph(log);
            BuildErrors(model);

            if (trainer)
            {
                if (model.passed) trainer.Clap();
                else trainer.TalkFor(4f);
            }
        }

        private void BuildHeader(SharedEvaluationModel model)
        {
            root.Q<Label>("learner-label").text = $"{gm.Session.LearnerName} — durée {ResultExporter.FormatDuration(model.duree)}" +
                                                  (model.isReplay ? " — rejeu d'entraînement (non transmis)" : string.Empty);
            root.Q<Label>("total-label").text = $"{Mathf.RoundToInt(model.scoreGlobal)} / 100";
            var verdict = root.Q<Label>("verdict-label");
            verdict.text = model.passed ? "Scénario réussi" : "Scénario non validé : il faut au moins 70/100 et chaque compétence au-dessus de son seuil";
            verdict.EnableInClassList("verdict--ok", model.passed);
            verdict.EnableInClassList("verdict--ko", !model.passed);
        }

        private void BuildScores(SharedEvaluationModel model)
        {
            var list = root.Q("scores-list");
            list.Clear();
            foreach (var s in model.scoresParCompetence)
            {
                var row = new VisualElement();
                row.AddToClassList("score-row");
                var label = new Label($"{s.label}");
                label.AddToClassList("score-label");
                var value = new Label($"{Mathf.RoundToInt(s.score)} / {Mathf.RoundToInt(s.maxPoints)}");
                value.AddToClassList("score-value");

                var bar = new VisualElement();
                bar.AddToClassList("bar-bg");
                var fill = new VisualElement();
                fill.AddToClassList("bar-fill");
                fill.EnableInClassList("bar-fill--low", !s.passed);
                fill.style.width = Length.Percent(100f * Mathf.Clamp01(s.score / Mathf.Max(1f, s.maxPoints)));
                var threshold = new VisualElement();
                threshold.AddToClassList("threshold-marker");
                threshold.style.left = Length.Percent(100f * Mathf.Clamp01(s.passThreshold / Mathf.Max(1f, s.maxPoints)));
                bar.Add(fill);
                bar.Add(threshold);

                row.Add(label);
                row.Add(bar);
                row.Add(value);
                row.tooltip = s.details;
                list.Add(row);
            }
        }

        private void BuildTimeline(SharedEvaluationModel model, ScenarioEventLog log)
        {
            var track = root.Q("timeline-track");
            track.Clear();
            float width = Mathf.Max(900f, (model.duree + 5f) * pixelsPerSecond);
            track.style.width = width;

            for (int s = 0; s <= model.duree + 5f; s += 10)
            {
                var tick = new Label($"{s} s");
                tick.AddToClassList("timeline-tick");
                tick.style.left = s * pixelsPerSecond;
                track.Add(tick);
            }

            foreach (var e in log.Events)
            {
                if (!IsTimelineEvent(e.type)) continue;
                var marker = new Button(() => eventDetail.text = Describe(e)) { text = Symbol(e.type) };
                marker.AddToClassList("timeline-marker");
                marker.EnableInClassList("timeline-marker--error", e.type == ScenarioEventType.Error || !e.valid);
                marker.EnableInClassList("timeline-marker--gesture", e.type == ScenarioEventType.BackBlow || e.type == ScenarioEventType.AbdominalThrust);
                marker.style.left = e.time * pixelsPerSecond;
                marker.style.top = e.type == ScenarioEventType.Error ? 46 : 22;
                marker.tooltip = Describe(e);
                track.Add(marker);
            }
            eventDetail.text = "Cliquez sur un repère de la timeline pour le détail.";
        }

        private void BuildGestureGraph(ScenarioEventLog log)
        {
            var host = root.Q("gesture-graph-host");
            host.Clear();
            var def = gm.ChokeScenario;
            var graph = new GestureGraphElement(log, def.backBlowMinHold, def.thrustMinHold, Mathf.Max(def.backBlowFirmHold, def.thrustDeepHold) * 1.4f);
            graph.AddToClassList("gesture-graph");
            host.Add(graph);
        }

        private void BuildErrors(SharedEvaluationModel model)
        {
            var list = root.Q("errors-list");
            list.Clear();
            if (model.erreurs.Count == 0)
            {
                list.Add(new Label("Aucune erreur relevée. Bravo !"));
                return;
            }
            foreach (var e in model.erreurs)
            {
                var row = new VisualElement();
                row.AddToClassList("error-row");
                row.Add(new Label($"{e.timestamp:0.0} s — {e.message}") { tooltip = e.code });
                int phase = Mathf.Clamp(e.phaseIndex, 0, SafeGestures.Scenario.ScenarioRunner.PlayablePhaseCount - 1);
                var replay = new Button(() =>
                {
                    gm.Session.RequestReplay(phase);
                    gm.LoadScene(SceneNames.Scenario);
                }) { text = "Refaire ce passage" };
                replay.AddToClassList("replay-button");
                row.Add(replay);
                list.Add(row);
            }
        }

        private void ExportPdf()
        {
            try
            {
                string path = gm.Exporter.ExportDebriefingPdf(gm.Session.LastEvaluation, gm.Session, gm.ChokeScenario, DateTime.UtcNow);
                exportStatus.text = "Rapport enregistré : " + path;
                Application.OpenURL(new Uri(path).AbsoluteUri);
            }
            catch (Exception ex)
            {
                exportStatus.text = "Export impossible : " + ex.Message;
                Debug.LogException(ex);
            }
        }

        private static bool IsTimelineEvent(ScenarioEventType type) =>
            type != ScenarioEventType.ScenarioStarted && type != ScenarioEventType.ScenarioEnded && type != ScenarioEventType.AlertCompleted;

        private static string Symbol(ScenarioEventType type)
        {
            switch (type)
            {
                case ScenarioEventType.BackBlow: return "C";
                case ScenarioEventType.AbdominalThrust: return "H";
                case ScenarioEventType.ShoulderTapped: return "i";
                case ScenarioEventType.ObstructionAssessed: return "E";
                case ScenarioEventType.TotalObstructionOnset: return "T";
                case ScenarioEventType.ObstructionRelieved: return "OK";
                case ScenarioEventType.EmergencyNumberDialed: return "15";
                case ScenarioEventType.BreathingChecked: return "S";
                case ScenarioEventType.Error: return "!";
                default: return "•";
            }
        }

        private static string Describe(ScenarioEvent e)
        {
            string t = $"{e.time:0.0} s — ";
            switch (e.type)
            {
                case ScenarioEventType.BackBlow:
                case ScenarioEventType.AbdominalThrust:
                    string kind = e.type == ScenarioEventType.BackBlow ? "Claque dans le dos" : "Compression abdominale";
                    return t + $"{kind} : appui {e.value:0.00} s, placement {Mathf.RoundToInt(e.placement * 100f)} %" +
                           (e.placementOk ? string.Empty : ", mauvaise zone") + (e.forceOk ? string.Empty : ", force insuffisante") +
                           (e.releaseOk ? string.Empty : ", relâchement incomplet") + (e.rhythmOk ? string.Empty : ", rythme incorrect");
                case ScenarioEventType.Error:
                    return t + ErrorCatalog.Get(e.text).Message + $" [{e.text}]";
                case ScenarioEventType.EmergencyNumberDialed:
                    return t + $"Appel du {e.text}" + (e.viaVoice ? " (commande vocale)" : string.Empty);
                case ScenarioEventType.ObstructionAssessed:
                    return t + (e.text == CompetencyScorer.PartialTag ? "Analyse : obstruction partielle" : "Analyse : obstruction totale") +
                           (e.valid ? " (juste)" : " (erronée)") + (e.viaVoice ? " — à la voix" : string.Empty);
                case ScenarioEventType.TotalObstructionOnset:
                    return t + "L'obstruction devient totale (départ du chrono de reconnaissance).";
                case ScenarioEventType.CoughEncouraged:
                    return t + "Encourage la victime à tousser.";
                case ScenarioEventType.ExtraTaskDone:
                    return t + "Tâche complémentaire : " + e.text;
                case ScenarioEventType.MessageItemGiven:
                    return t + $"Message au régulateur : {e.text}" + (e.valid ? string.Empty : " (inexact)");
                default:
                    return t + e.type + (e.valid ? string.Empty : " (inapproprié)");
            }
        }

        /// <summary>Relecture des gestes : une barre par geste (hauteur = durée d'appui), lignes de seuil de force.</summary>
        private sealed class GestureGraphElement : VisualElement
        {
            private readonly List<ScenarioEvent> gestures = new List<ScenarioEvent>();
            private readonly float backBlowMin;
            private readonly float thrustMin;
            private readonly float scaleMax;

            public GestureGraphElement(ScenarioEventLog log, float backBlowMin, float thrustMin, float scaleMax)
            {
                foreach (var e in log.Events)
                    if (e.type == ScenarioEventType.BackBlow || e.type == ScenarioEventType.AbdominalThrust) gestures.Add(e);
                this.backBlowMin = backBlowMin;
                this.thrustMin = thrustMin;
                this.scaleMax = Mathf.Max(0.1f, scaleMax);
                generateVisualContent += Draw;
            }

            private void Draw(MeshGenerationContext ctx)
            {
                var r = contentRect;
                if (r.width <= 0f || r.height <= 0f) return;
                var p = ctx.painter2D;

                DrawLine(p, r, backBlowMin, new Color(0.35f, 0.65f, 1f));
                DrawLine(p, r, thrustMin, new Color(1f, 0.7f, 0.25f));
                if (gestures.Count == 0) return;

                float slot = r.width / gestures.Count;
                float barWidth = Mathf.Min(24f, slot * 0.7f);
                for (int i = 0; i < gestures.Count; i++)
                {
                    var g = gestures[i];
                    float h = Mathf.Clamp01(g.value / scaleMax) * r.height;
                    float x = r.x + i * slot + (slot - barWidth) * 0.5f;
                    p.fillColor = g.valid ? new Color(0.2f, 0.7f, 0.45f) : new Color(0.85f, 0.3f, 0.3f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(x, r.yMax));
                    p.LineTo(new Vector2(x + barWidth, r.yMax));
                    p.LineTo(new Vector2(x + barWidth, r.yMax - h));
                    p.LineTo(new Vector2(x, r.yMax - h));
                    p.ClosePath();
                    p.Fill();
                    if (g.type == ScenarioEventType.AbdominalThrust)
                    {
                        // Liseré supérieur pour distinguer les compressions des claques.
                        p.strokeColor = Color.white;
                        p.lineWidth = 2f;
                        p.BeginPath();
                        p.MoveTo(new Vector2(x, r.yMax - h));
                        p.LineTo(new Vector2(x + barWidth, r.yMax - h));
                        p.Stroke();
                    }
                }
            }

            private void DrawLine(Painter2D p, Rect r, float value, Color color)
            {
                float y = r.yMax - Mathf.Clamp01(value / scaleMax) * r.height;
                p.strokeColor = color;
                p.lineWidth = 1.5f;
                p.BeginPath();
                p.MoveTo(new Vector2(r.x, y));
                p.LineTo(new Vector2(r.xMax, y));
                p.Stroke();
            }
        }
    }
}
