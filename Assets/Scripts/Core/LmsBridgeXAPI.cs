using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using SafeGestures.Evaluation;
using UnityEngine;
using UnityEngine.Networking;

namespace SafeGestures.Core
{
    /// <summary>
    /// Envoi d'un statement xAPI « completed » (result.score, result.success) vers le LRS.
    /// Chaque statement est d'abord mis en file d'attente chiffrée puis envoyé ; en cas d'échec réseau il est rejoué
    /// au prochain démarrage ou au prochain envoi. Une copie locale est écrite dans lms/xapi/.
    /// </summary>
    public sealed class LmsBridgeXAPI : MonoBehaviour
    {
        private LmsConfig config;
        private OfflineQueue queue;
        private string localDirectory;
        private bool flushing;

        public int PendingCount => queue?.Count ?? 0;
        public bool IsReady => config != null && config.XapiReady;

        public void Configure(LmsConfig lmsConfig, OfflineQueue offlineQueue, string lmsDirectory)
        {
            config = lmsConfig;
            queue = offlineQueue;
            localDirectory = Path.Combine(lmsDirectory, "xapi");
        }

        private void Start() => StartFlush();

        public void Send(string statementJson, string statementId)
        {
            Directory.CreateDirectory(localDirectory);
            File.WriteAllText(Path.Combine(localDirectory, statementId + ".json"), statementJson, new UTF8Encoding(false));
            queue.Enqueue(statementJson);
            StartFlush();
        }

        public void StartFlush()
        {
            if (queue == null || queue.Count == 0 || !IsReady || flushing) return;
            StartCoroutine(Flush());
        }

        private IEnumerator Flush()
        {
            flushing = true;
            while (queue.Count > 0)
            {
                var request = BuildRequest(queue.Peek());
                try
                {
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        queue.Dequeue();
                    }
                    else
                    {
                        Debug.LogWarning($"[xAPI] Envoi différé ({request.responseCode} {request.error}) : {queue.Count} statement(s) en attente.");
                        break;
                    }
                }
                finally
                {
                    request.Dispose();
                }
            }
            flushing = false;
        }

        private UnityWebRequest BuildRequest(string json)
        {
            var request = new UnityWebRequest(config.StatementsUrl, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 15
            };
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("X-Experience-API-Version", "1.0.3");
            if (!string.IsNullOrEmpty(config.xapiUsername))
            {
                string token = Convert.ToBase64String(Encoding.UTF8.GetBytes(config.xapiUsername + ":" + config.xapiPassword));
                request.SetRequestHeader("Authorization", "Basic " + token);
            }
            return request;
        }

        /// <summary>Statement xAPI 1.0.3 « completed » pour un scénario.</summary>
        public static string BuildCompletedStatement(SharedEvaluationModel model, string learnerId, string learnerName,
            string sessionToken, PostTestResult postTest, LmsConfig config, string scenarioTitle, DateTime utc, string statementId)
        {
            string ext = config.extensionBase.TrimEnd('/');
            int raw = Mathf.RoundToInt(model.scoreGlobal);

            var j = new JsonBuilder();
            j.BeginObject().Prop("id", statementId);

            j.Key("actor").BeginObject()
                .Prop("objectType", "Agent")
                .Prop("name", learnerName ?? learnerId);
            j.Key("account").BeginObject().Prop("homePage", config.accountHomePage).Prop("name", learnerId).EndObject();
            j.EndObject();

            j.Key("verb").BeginObject().Prop("id", "http://adlnet.gov/expapi/verbs/completed");
            j.Key("display").BeginObject().Prop("fr-FR", "a terminé").Prop("en-US", "completed").EndObject();
            j.EndObject();

            j.Key("object").BeginObject()
                .Prop("objectType", "Activity")
                .Prop("id", config.activityIdBase.TrimEnd('/') + "/scenarios/" + model.scenarioId);
            j.Key("definition").BeginObject();
            j.Key("name").BeginObject().Prop("fr-FR", scenarioTitle).EndObject();
            j.Prop("type", "http://adlnet.gov/expapi/activities/simulation");
            j.EndObject();
            j.EndObject();

            j.Key("result").BeginObject();
            j.Key("score").BeginObject()
                .Prop("raw", raw).Prop("min", 0).Prop("max", 100).Prop("scaled", raw / 100f, 2)
                .EndObject();
            j.Prop("success", model.passed).Prop("completion", true).Prop("duration", FormatDuration(model.duree));
            j.Key("extensions").BeginObject();
            j.Key(ext + "/scores-par-competence").BeginObject();
            foreach (var s in model.scoresParCompetence) j.Prop(s.key, Mathf.RoundToInt(s.score));
            j.EndObject();
            j.Key(ext + "/erreurs").BeginArray();
            foreach (var e in model.erreurs) j.BeginObject().Prop("code", e.code).Prop("timestamp", e.timestamp, 1).EndObject();
            j.EndArray();
            if (postTest != null)
            {
                j.Key(ext + "/post-test").BeginObject()
                    .Prop("correct", postTest.correct).Prop("total", postTest.total).Prop("passed", postTest.passed)
                    .EndObject();
            }
            j.EndObject();
            j.EndObject();

            j.Key("context").BeginObject();
            if (Guid.TryParse(sessionToken, out var registration)) j.Prop("registration", registration.ToString());
            j.Prop("platform", config.platform).Prop("language", config.language);
            j.Key("extensions").BeginObject().Prop(ext + "/session-token", sessionToken ?? string.Empty).EndObject();
            j.EndObject();

            j.Prop("timestamp", ResultExporter.FormatIso(utc));
            j.EndObject();
            return j.ToString();
        }

        /// <summary>Durée ISO 8601 (ex. PT4M5S).</summary>
        public static string FormatDuration(float seconds)
        {
            seconds = Mathf.Max(0f, seconds);
            int h = (int)(seconds / 3600f);
            int m = (int)(seconds % 3600f / 60f);
            float s = seconds % 60f;
            var sb = new StringBuilder("PT");
            if (h > 0) sb.Append(h).Append('H');
            if (h > 0 || m > 0) sb.Append(m).Append('M');
            sb.Append(Math.Round(s, 1).ToString(CultureInfo.InvariantCulture)).Append('S');
            return sb.ToString();
        }
    }
}
