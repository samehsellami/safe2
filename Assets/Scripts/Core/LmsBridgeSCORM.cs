using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using SafeGestures.Evaluation;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace SafeGestures.Core
{
    /// <summary>API d'exécution SCORM 1.2 (LMSInitialize, LMSSetValue…).</summary>
    public interface IScormApi
    {
        bool Initialize();
        bool SetValue(string element, string value);
        bool Commit();
        bool Finish();
    }

    /// <summary>
    /// Implémentation « poste Windows » : un exécutable natif ne peut pas joindre l'API JavaScript SCORM du LMS.
    /// Les valeurs cmi.* sont écrites dans un fichier JSON (lms/scorm_cmi.json) récupérable par un lanceur/connecteur LMS.
    /// Le canal temps réel recommandé sur PC est xAPI (voir README_LMS.md).
    /// </summary>
    public sealed class FileScormApi : IScormApi
    {
        private readonly string path;
        private readonly Dictionary<string, string> values = new Dictionary<string, string>();
        private bool initialized;

        public FileScormApi(string path) { this.path = path; }

        public bool Initialize()
        {
            initialized = true;
            return true;
        }

        public bool SetValue(string element, string value)
        {
            if (!initialized) return false;
            values[element] = value ?? string.Empty;
            return true;
        }

        public bool Commit()
        {
            if (!initialized) return false;
            var j = new JsonBuilder();
            j.BeginObject().Prop("version", "SCORM 1.2").Prop("writtenAt", ResultExporter.FormatIso(DateTime.UtcNow));
            j.Key("cmi").BeginObject();
            foreach (var kv in values) j.Prop(kv.Key, kv.Value);
            j.EndObject().EndObject();
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            File.WriteAllText(path, j.ToString(), new UTF8Encoding(false));
            return true;
        }

        public bool Finish()
        {
            bool ok = Commit();
            initialized = false;
            return ok;
        }
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    /// <summary>Implémentation navigateur (build WebGL lancé par le LMS) : appelle window.API via ScormBridge.jslib.</summary>
    public sealed class WebGLScormApi : IScormApi
    {
        [DllImport("__Internal")] private static extern int SG_ScormInitialize();
        [DllImport("__Internal")] private static extern int SG_ScormSetValue(string element, string value);
        [DllImport("__Internal")] private static extern int SG_ScormCommit();
        [DllImport("__Internal")] private static extern int SG_ScormFinish();

        public bool Initialize() => SG_ScormInitialize() == 1;
        public bool SetValue(string element, string value) => SG_ScormSetValue(element, value) == 1;
        public bool Commit() => SG_ScormCommit() == 1;
        public bool Finish() => SG_ScormFinish() == 1;
    }
#endif

    /// <summary>
    /// Pont SCORM 1.2 : cmi.core.score.raw/min/max, cmi.core.lesson_status (passed/failed),
    /// cmi.core.session_time et cmi.suspend_data = JSON d'export (limité à 4096 caractères en SCORM 1.2).
    /// </summary>
    public sealed class LmsBridgeSCORM
    {
        public const int SuspendDataLimit = 4096;
        private readonly IScormApi api;

        public LmsBridgeSCORM(IScormApi api)
        {
            this.api = api ?? throw new ArgumentNullException(nameof(api));
        }

        public static IScormApi CreateDefaultApi(string lmsDirectory)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return new WebGLScormApi();
#else
            return new FileScormApi(Path.Combine(lmsDirectory, "scorm_cmi.json"));
#endif
        }

        public bool Report(SharedEvaluationModel model, string learnerId, string sessionToken, DateTime utc, PostTestResult postTest)
        {
            if (model == null) return false;
            if (!api.Initialize())
            {
                Debug.LogWarning("[SCORM] LMSInitialize a échoué.");
                return false;
            }

            bool ok = true;
            ok &= api.SetValue("cmi.core.score.min", "0");
            ok &= api.SetValue("cmi.core.score.max", "100");
            ok &= api.SetValue("cmi.core.score.raw", Mathf.RoundToInt(model.scoreGlobal).ToString(CultureInfo.InvariantCulture));
            ok &= api.SetValue("cmi.core.lesson_status", model.passed ? "passed" : "failed");
            ok &= api.SetValue("cmi.core.session_time", FormatSessionTime(model.duree));
            ok &= api.SetValue("cmi.core.exit", string.Empty);
            ok &= api.SetValue("cmi.suspend_data", BuildSuspendData(model, learnerId, sessionToken, utc, postTest));
            ok &= api.Commit();
            ok &= api.Finish();
            if (!ok) Debug.LogWarning("[SCORM] Au moins une écriture cmi a échoué.");
            return ok;
        }

        /// <summary>JSON compact ; si &gt; 4096 caractères, les dernières erreurs sont retirées jusqu'à tenir.</summary>
        public static string BuildSuspendData(SharedEvaluationModel model, string learnerId, string sessionToken, DateTime utc, PostTestResult postTest)
        {
            int maxErrors = model.erreurs.Count;
            string json = ResultExporter.BuildJson(model, learnerId, sessionToken, utc, postTest, false, maxErrors);
            while (json.Length > SuspendDataLimit && maxErrors > 0)
            {
                maxErrors = Math.Max(0, maxErrors - Math.Max(1, maxErrors / 4));
                json = ResultExporter.BuildJson(model, learnerId, sessionToken, utc, postTest, false, maxErrors);
            }
            if (json.Length > SuspendDataLimit) Debug.LogWarning("[SCORM] suspend_data dépasse 4096 caractères.");
            return json;
        }

        /// <summary>Format CMITimespan SCORM 1.2 : HH:MM:SS.SS.</summary>
        public static string FormatSessionTime(float seconds)
        {
            seconds = Mathf.Max(0f, seconds);
            int h = (int)(seconds / 3600f);
            int m = (int)(seconds % 3600f / 60f);
            float s = seconds % 60f;
            return h.ToString("00", CultureInfo.InvariantCulture) + ":" + m.ToString("00", CultureInfo.InvariantCulture) + ":" +
                   s.ToString("00.00", CultureInfo.InvariantCulture);
        }
    }
}
