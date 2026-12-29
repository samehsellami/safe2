using System;
using System.Globalization;
using System.IO;
using System.Text;
using SafeGestures.Data;
using SafeGestures.Evaluation;
using UnityEngine;

namespace SafeGestures.Core
{
    /// <summary>
    /// Sérialise le résultat au format d'échange LMS (JSON), produit le rapport PDF de débriefing,
    /// l'attestation PDF et le badge Open Badges cuit dans un PNG.
    /// </summary>
    public sealed class ResultExporter
    {
        public string OutputDirectory { get; }

        public ResultExporter(string outputDirectory)
        {
            OutputDirectory = outputDirectory;
        }

        public static string FormatIso(DateTime utc) =>
            utc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

        /// <summary>
        /// JSON d'export : learnerId, sessionToken, scenarioId, scoreGlobal, scoresParCompetence, duree, erreurs[], timestamp,
        /// complété par « reussite » et, si disponible, « postTest ».
        /// </summary>
        public static string BuildJson(SharedEvaluationModel model, string learnerId, string sessionToken, DateTime utc,
            PostTestResult postTest = null, bool pretty = true, int maxErrors = int.MaxValue)
        {
            var j = new JsonBuilder(pretty);
            j.BeginObject()
                .Prop("learnerId", learnerId ?? string.Empty)
                .Prop("sessionToken", sessionToken ?? string.Empty)
                .Prop("scenarioId", model.scenarioId ?? string.Empty)
                .Prop("scoreGlobal", Mathf.RoundToInt(model.scoreGlobal));

            j.Key("scoresParCompetence").BeginObject();
            foreach (var s in model.scoresParCompetence) j.Prop(s.key, Mathf.RoundToInt(s.score));
            j.EndObject();

            j.Prop("duree", Mathf.RoundToInt(model.duree));

            j.Key("erreurs").BeginArray();
            int written = 0;
            foreach (var e in model.erreurs)
            {
                if (written++ >= maxErrors) break;
                j.BeginObject().Prop("code", e.code).Prop("timestamp", e.timestamp, 1).EndObject();
            }
            j.EndArray();

            j.Prop("timestamp", FormatIso(utc));
            j.Prop("reussite", model.passed);

            if (postTest != null)
            {
                j.Key("postTest").BeginObject()
                    .Prop("correct", postTest.correct)
                    .Prop("total", postTest.total)
                    .Prop("ratio", postTest.ratio, 2)
                    .Prop("passed", postTest.passed)
                    .EndObject();
            }

            j.EndObject();
            return j.ToString();
        }

        public string SaveJson(SharedEvaluationModel model, SessionManager session, DateTime utc)
        {
            string path = Path.Combine(OutputDirectory, "results", FileStem(model, session, utc) + ".json");
            WriteText(path, BuildJson(model, session.LearnerId, session.SessionToken, utc, session.PostTest));
            return path;
        }

        public string ExportDebriefingPdf(SharedEvaluationModel model, SessionManager session, ChokeScenarioDefinition scenario, DateTime utc)
        {
            var pdf = new SimplePdfWriter();
            var green = new Color(0.14f, 0.6f, 0.38f);
            var red = new Color(0.8f, 0.2f, 0.2f);
            var grey = new Color(0.45f, 0.45f, 0.45f);
            var light = new Color(0.9f, 0.9f, 0.9f);

            float y = 50f;
            pdf.Text(50, y, 20, "SafeGestures — Rapport de débriefing", true); y += 26;
            pdf.Text(50, y, 11, scenario != null ? scenario.title : model.scenarioId, false, grey); y += 22;
            pdf.Text(50, y, 11, $"Apprenant : {session.LearnerName} ({session.LearnerId})"); y += 15;
            pdf.Text(50, y, 11, $"Date : {utc.ToLocalTime().ToString("dd/MM/yyyy HH:mm", CultureInfo.GetCultureInfo("fr-FR"))}"
                                + $"   Durée : {FormatDuration(model.duree)}" + (model.isReplay ? "   (rejeu d'entraînement)" : string.Empty)); y += 26;

            pdf.Text(50, y, 16, $"Score global : {Mathf.RoundToInt(model.scoreGlobal)} / 100", true);
            pdf.Text(330, y, 16, model.passed ? "RÉUSSI" : "NON VALIDÉ", true, model.passed ? green : red); y += 30;

            foreach (var s in model.scoresParCompetence)
            {
                pdf.Text(50, y, 11, $"{s.label}", true);
                pdf.Text(470, y, 11, $"{Mathf.RoundToInt(s.score)} / {Mathf.RoundToInt(s.maxPoints)}  (seuil {Mathf.RoundToInt(s.passThreshold)})");
                y += 6;
                float barWidth = 400f;
                pdf.Rect(50, y, barWidth, 9, light);
                pdf.Rect(50, y, barWidth * Mathf.Clamp01(s.score / Mathf.Max(1f, s.maxPoints)), 9, s.passed ? green : red);
                float tx = 50 + barWidth * Mathf.Clamp01(s.passThreshold / Mathf.Max(1f, s.maxPoints));
                pdf.Line(tx, y - 2, tx, y + 11, Color.black, 1.2f);
                y += 24;
            }

            y += 6;
            pdf.Text(50, y, 13, "Étapes de la procédure", true); y += 18;
            foreach (var st in model.steps)
            {
                string status = !st.completed ? "non réalisée" : (st.inExpectedOrder ? "dans l'ordre" : "hors ordre");
                pdf.Text(60, y, 10, $"• {st.label} — {status}" + (st.completed ? $" (t = {st.timestamp:0.0} s)" : string.Empty),
                    false, st.completed && st.inExpectedOrder ? Color.black : red);
                y += 14;
            }

            y += 10;
            pdf.Text(50, y, 13, $"Erreurs relevées ({model.erreurs.Count})", true); y += 18;
            if (model.erreurs.Count == 0)
            {
                pdf.Text(60, y, 10, "Aucune erreur relevée.", false, green);
            }
            foreach (var e in model.erreurs)
            {
                if (y > SimplePdfWriter.PageHeight - 60f)
                {
                    pdf.NewPage();
                    y = 50f;
                }
                pdf.Text(60, y, 10, $"{e.timestamp,6:0.0} s", true);
                y = pdf.Paragraph(110, y, 10, $"{e.code} — {e.message}", 85);
                y += 2;
            }

            string path = Path.Combine(OutputDirectory, "reports", FileStem(model, session, utc) + "_debriefing.pdf");
            pdf.Save(path);
            return path;
        }

        public string ExportAttestationPdf(SharedEvaluationModel model, SessionManager session, SharedScoreConfig config, DateTime utc)
        {
            var pdf = new SimplePdfWriter();
            var green = new Color(0.14f, 0.6f, 0.38f);
            pdf.Rect(30, 30, SimplePdfWriter.PageWidth - 60, 6, green);
            pdf.Text(140, 120, 26, "ATTESTATION DE FORMATION", true);
            pdf.Text(170, 150, 12, "Simulation SafeGestures — Gestes de premiers secours");
            pdf.Text(80, 230, 13, "Nous attestons que");
            pdf.Text(80, 260, 20, session.LearnerName, true);
            pdf.Text(80, 282, 11, $"Identifiant : {session.LearnerId}");
            float y = pdf.Paragraph(80, 320, 13, "a validé en simulation le module « " + config.badgeName + " » :", 70);
            y = pdf.Paragraph(80, y + 6, 11, config.badgeDescription, 85);
            y += 16;
            pdf.Text(80, y, 12, $"Score de simulation : {Mathf.RoundToInt(model.scoreGlobal)} / 100", true); y += 18;
            if (session.PostTest != null)
            {
                pdf.Text(80, y, 12, $"Post-test : {session.PostTest.correct} / {session.PostTest.total}", true); y += 18;
            }
            foreach (var s in model.scoresParCompetence)
            {
                pdf.Text(95, y, 11, $"• {s.label} : {Mathf.RoundToInt(s.score)} / {Mathf.RoundToInt(s.maxPoints)}");
                y += 15;
            }
            pdf.Text(80, y + 30, 11, $"Délivrée le {utc.ToLocalTime().ToString("dd MMMM yyyy", CultureInfo.GetCultureInfo("fr-FR"))} par {config.issuerName}.");
            pdf.Paragraph(80, 760, 8, "Cette attestation certifie la réussite d'une simulation de formation. Elle ne remplace pas le certificat PSC1/SST délivré par un organisme habilité à l'issue d'une formation en présentiel.", 120, false, new Color(0.4f, 0.4f, 0.4f));
            pdf.Rect(30, SimplePdfWriter.PageHeight - 36, SimplePdfWriter.PageWidth - 60, 6, green);

            string path = Path.Combine(OutputDirectory, "certificates", FileStem(model, session, utc) + "_attestation.pdf");
            pdf.Save(path);
            return path;
        }

        /// <summary>Badge PNG avec l'assertion Open Badges 2.0 intégrée ; écrit aussi l'assertion JSON à côté (à héberger).</summary>
        public string ExportBadge(SharedEvaluationModel model, SessionManager session, SharedScoreConfig config, DateTime utc)
        {
            string assertionId = Guid.NewGuid().ToString();
            string assertionUrl = config.issuerUrl.TrimEnd('/') + "/assertions/" + assertionId + ".json";
            string evidence = $"Simulation {model.scenarioId} : {Mathf.RoundToInt(model.scoreGlobal)}/100 ; post-test {session.PostTest?.correct ?? 0}/{session.PostTest?.total ?? 0}.";
            string assertion = BadgeBaker.BuildAssertion(assertionUrl, session.LearnerId, config, utc, evidence);

            string dir = Path.Combine(OutputDirectory, "badges");
            Directory.CreateDirectory(dir);
            string stem = FileStem(model, session, utc);
            File.WriteAllText(Path.Combine(dir, stem + "_assertion_" + assertionId + ".json"), assertion, new UTF8Encoding(false));
            string pngPath = Path.Combine(dir, stem + "_badge.png");
            File.WriteAllBytes(pngPath, BadgeBaker.Bake(BadgeBaker.CreateBadgePng(), assertion));
            return pngPath;
        }

        public static string FormatDuration(float seconds)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return $"{s / 60} min {s % 60:00} s";
        }

        private static string FileStem(SharedEvaluationModel model, SessionManager session, DateTime utc) =>
            $"{Sanitize(model.scenarioId)}_{Sanitize(session.LearnerId)}_{utc.ToUniversalTime().ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture)}";

        private static string Sanitize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "x";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            return sb.ToString();
        }

        private static void WriteText(string path, string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            File.WriteAllText(path, content, new UTF8Encoding(false));
        }
    }
}
