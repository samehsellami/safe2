using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using NUnit.Framework;
using SafeGestures.Core;
using SafeGestures.Evaluation;
using UnityEngine;

namespace SafeGestures.Tests
{
    public sealed class ResultExporterTests
    {
        [Serializable]
        private sealed class ExportMirror
        {
            public string learnerId;
            public string sessionToken;
            public string scenarioId;
            public int scoreGlobal;
            public Scores scoresParCompetence;
            public int duree;
            public ErrorMirror[] erreurs;
            public string timestamp;
            public bool reussite;
        }

        [Serializable]
        private sealed class Scores
        {
            public int reactivite;
            public int precision;
            public int ordre;
            public int communication;
        }

        [Serializable]
        private sealed class ErrorMirror
        {
            public string code;
            public float timestamp;
        }

        private static SharedEvaluationModel SpecExample()
        {
            var m = new SharedEvaluationModel { scenarioId = "choking_adult", scoreGlobal = 82f, duree = 245.2f, passed = true };
            m.scoresParCompetence.Add(new CompetencyScore { key = "reactivite", score = 16f });
            m.scoresParCompetence.Add(new CompetencyScore { key = "precision", score = 26f });
            m.scoresParCompetence.Add(new CompetencyScore { key = "ordre", score = 26f });
            m.scoresParCompetence.Add(new CompetencyScore { key = "communication", score = 14f });
            m.erreurs.Add(new ErrorRecord { code = "POSITION_FRONT", timestamp = 12.3f });
            m.erreurs.Add(new ErrorRecord { code = "HEIMLICH_FORCE_LOW", timestamp = 45.1f });
            return m;
        }

        private static readonly DateTime When = new DateTime(2026, 11, 17, 10, 0, 0, DateTimeKind.Utc);

        [Test]
        public void Json_MatchesTheLmsExchangeFormat()
        {
            string json = ResultExporter.BuildJson(SpecExample(), "apprenant-42", "token-abc", When);
            var parsed = JsonUtility.FromJson<ExportMirror>(json);
            Assert.AreEqual("apprenant-42", parsed.learnerId);
            Assert.AreEqual("token-abc", parsed.sessionToken);
            Assert.AreEqual("choking_adult", parsed.scenarioId);
            Assert.AreEqual(82, parsed.scoreGlobal);
            Assert.AreEqual(16, parsed.scoresParCompetence.reactivite);
            Assert.AreEqual(26, parsed.scoresParCompetence.precision);
            Assert.AreEqual(26, parsed.scoresParCompetence.ordre);
            Assert.AreEqual(14, parsed.scoresParCompetence.communication);
            Assert.AreEqual(245, parsed.duree);
            Assert.AreEqual(2, parsed.erreurs.Length);
            Assert.AreEqual("POSITION_FRONT", parsed.erreurs[0].code);
            Assert.AreEqual(12.3f, parsed.erreurs[0].timestamp, 0.001f);
            Assert.AreEqual("2026-11-17T10:00:00Z", parsed.timestamp);
            Assert.IsTrue(parsed.reussite);
        }

        [Test]
        public void Json_UsesDecimalPointEvenWithFrenchCulture()
        {
            var previous = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("fr-FR");
                string json = ResultExporter.BuildJson(SpecExample(), "a", "b", When);
                StringAssert.Contains("\"timestamp\": 45.1", json);
                StringAssert.DoesNotContain("45,1", json);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }
        }

        [Test]
        public void Json_IncludesPostTestWhenAvailable()
        {
            var post = new PostTestResult { correct = 4, total = 5, ratio = 0.8f, passed = true };
            string json = ResultExporter.BuildJson(SpecExample(), "a", "b", When, post);
            StringAssert.Contains("\"postTest\"", json);
            StringAssert.Contains("\"correct\": 4", json);
        }

        [Test]
        public void SaveJson_WritesUtf8FileInResultsFolder()
        {
            string dir = Path.Combine(Path.GetTempPath(), "sg_tests_" + Guid.NewGuid().ToString("N"));
            try
            {
                var exporter = new ResultExporter(dir);
                var session = new SessionManager("élève-1", "Élève", "token");
                string path = exporter.SaveJson(SpecExample(), session, When);
                Assert.IsTrue(File.Exists(path));
                StringAssert.Contains("\"learnerId\": \"élève-1\"", File.ReadAllText(path, Encoding.UTF8));
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void Pdf_IsWellFormed()
        {
            var pdf = new SimplePdfWriter();
            pdf.Text(50, 50, 12, "Désobstruction réussie — score ≥ 70 (claques, compressions)");
            pdf.NewPage();
            pdf.Rect(50, 50, 100, 10, Color.green);
            byte[] bytes = pdf.Build();
            string text = Encoding.ASCII.GetString(bytes);
            StringAssert.StartsWith("%PDF-1.4", text);
            StringAssert.EndsWith("%%EOF\n", text);
            StringAssert.Contains("/Count 2", text);
            StringAssert.Contains("\\(claques, compressions\\)", text);
        }

        [Test]
        public void Badge_ContainsOpenBadgesChunkWithValidCrc()
        {
            byte[] png = BadgeBaker.CreateBadgePng(32);
            byte[] baked = BadgeBaker.Bake(png, "{\"type\":\"Assertion\"}");
            Assert.Greater(baked.Length, png.Length);
            string all = Encoding.ASCII.GetString(baked);
            int chunk = all.IndexOf("iTXtopenbadges", StringComparison.Ordinal);
            Assert.Greater(chunk, 0);
            int length = (baked[chunk - 4] << 24) | (baked[chunk - 3] << 16) | (baked[chunk - 2] << 8) | baked[chunk - 1];
            uint crc = BadgeBaker.Crc32(baked, chunk, 4 + length);
            uint stored = (uint)((baked[chunk + 4 + length] << 24) | (baked[chunk + 5 + length] << 16) | (baked[chunk + 6 + length] << 8) | baked[chunk + 7 + length]);
            Assert.AreEqual(stored, crc);
            Assert.AreEqual("IEND", Encoding.ASCII.GetString(baked, baked.Length - 8, 4));
        }

        [Test]
        public void ScormSessionTime_AndSuspendDataLimit()
        {
            Assert.AreEqual("00:04:05.00", LmsBridgeSCORM.FormatSessionTime(245f));
            var model = SpecExample();
            for (int i = 0; i < 400; i++) model.erreurs.Add(new ErrorRecord { code = "HEIMLICH_RHYTHM_FAST", timestamp = i });
            string data = LmsBridgeSCORM.BuildSuspendData(model, "a", "b", When, null);
            Assert.LessOrEqual(data.Length, LmsBridgeSCORM.SuspendDataLimit);
            StringAssert.Contains("\"scoreGlobal\":82", data);
        }

        [Test]
        public void ScormReport_WritesCmiValues()
        {
            string path = Path.Combine(Path.GetTempPath(), "sg_scorm_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var api = new FileScormApi(path);
                Assert.IsTrue(new LmsBridgeSCORM(api).Report(SpecExample(), "a", "b", When, null));
                string written = File.ReadAllText(path);
                StringAssert.Contains("\"cmi.core.score.raw\": \"82\"", written);
                StringAssert.Contains("\"cmi.core.lesson_status\": \"passed\"", written);
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Test]
        public void XapiStatement_HasCompletedVerbScoreAndSuccess()
        {
            var config = new LmsConfig();
            string json = LmsBridgeXAPI.BuildCompletedStatement(SpecExample(), "a", "Apprenant", Guid.NewGuid().ToString(), null, config,
                "Étouffement", When, Guid.NewGuid().ToString());
            StringAssert.Contains("http://adlnet.gov/expapi/verbs/completed", json);
            StringAssert.Contains("\"raw\": 82", json);
            StringAssert.Contains("\"scaled\": 0.82", json);
            StringAssert.Contains("\"success\": true", json);
            StringAssert.Contains("\"registration\"", json);
            Assert.AreEqual("PT4M5.2S", LmsBridgeXAPI.FormatDuration(245.2f));
        }

        [Test]
        public void OfflineQueue_EncryptionRoundTrips()
        {
            var key = new byte[32];
            for (int i = 0; i < key.Length; i++) key[i] = (byte)i;
            string cipher = OfflineQueue.Encrypt("{\"statement\":\"é\"}", key);
            StringAssert.DoesNotContain("statement", cipher);
            Assert.AreEqual("{\"statement\":\"é\"}", OfflineQueue.Decrypt(cipher, key));
        }
    }
}
