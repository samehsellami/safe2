using System;
using System.IO;
using UnityEngine;

namespace SafeGestures.Core
{
    /// <summary>
    /// Paramètres de remontée LMS, lus dans StreamingAssets/lms_config.json (modifiable sans recompiler)
    /// puis surchargés par la ligne de commande : -xapiEndpoint, -xapiUser, -xapiPassword.
    /// Aucun identifiant n'est codé en dur.
    /// </summary>
    [Serializable]
    public sealed class LmsConfig
    {
        public bool scormEnabled = true;
        public bool xapiEnabled;
        [Tooltip("URL de base de l'endpoint xAPI, ex. https://lrs.mon-lms.fr/xapi/ (le suffixe statements est ajouté).")]
        public string xapiEndpoint = string.Empty;
        public string xapiUsername = string.Empty;
        public string xapiPassword = string.Empty;
        public string activityIdBase = "https://safegestures.example/activities";
        public string accountHomePage = "https://lms.example";
        public string extensionBase = "https://safegestures.example/xapi/extensions";
        public string platform = "SafeGestures PC (Windows)";
        public string language = "fr-FR";

        public bool XapiReady => xapiEnabled && !string.IsNullOrWhiteSpace(xapiEndpoint);

        public string StatementsUrl
        {
            get
            {
                string baseUrl = xapiEndpoint.Trim();
                if (!baseUrl.EndsWith("/")) baseUrl += "/";
                return baseUrl + "statements";
            }
        }

        public static LmsConfig Load(string path, string[] args)
        {
            var config = new LmsConfig();
            try
            {
                if (File.Exists(path)) config = JsonUtility.FromJson<LmsConfig>(File.ReadAllText(path)) ?? new LmsConfig();
                else Debug.LogWarning($"[LmsConfig] {path} introuvable : valeurs par défaut (xAPI désactivé).");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LmsConfig] Lecture impossible ({ex.Message}) : valeurs par défaut.");
            }

            if (args != null)
            {
                for (int i = 0; i < args.Length - 1; i++)
                {
                    switch (args[i])
                    {
                        case "-xapiEndpoint": config.xapiEndpoint = args[i + 1]; config.xapiEnabled = true; break;
                        case "-xapiUser": config.xapiUsername = args[i + 1]; break;
                        case "-xapiPassword": config.xapiPassword = args[i + 1]; break;
                    }
                }
            }
            return config;
        }
    }
}
