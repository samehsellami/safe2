using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SafeGestures.Data;
using SafeGestures.Haptics;
using SafeGestures.Input;
using SafeGestures.Voice;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SafeGestures.Core
{
    /// <summary>Noms des scènes (Build Settings, dans cet ordre).</summary>
    public static class SceneNames
    {
        public const string Boot = "S00_Boot";
        public const string Accueil = "S01_Accueil";
        public const string Tutoriel = "S02_Tutoriel";
        public const string Scenario = "S03_Scenario_Etouffement";
        public const string Debriefing = "S04_Debriefing";
        public const string PostTest = "S05_PostTest";

        public static readonly string[] All = { Boot, Accueil, Tutoriel, Scenario, Debriefing, PostTest };
    }

    /// <summary>Bilan de la transmission finale (après le post-test).</summary>
    public sealed class FinalReport
    {
        public string JsonPath;
        public bool ScormWritten;
        public bool XapiConfigured;
        public int XapiPending;
        public string AttestationPath;
        public string BadgePath;
        public bool Certified;
        public bool OfficialResultAvailable;

        public string Summary
        {
            get
            {
                if (!OfficialResultAvailable) return "Aucun passage officiel du scénario : seuls les résultats du post-test sont enregistrés.";
                var sb = new StringBuilder();
                sb.Append(Certified ? "Module validé : attestation et badge délivrés. " : "Module non validé : attestation non délivrée. ");
                sb.Append(ScormWritten ? "SCORM : valeurs cmi enregistrées. " : "SCORM : écriture impossible. ");
                if (!XapiConfigured) sb.Append("xAPI : LRS non configuré (statement conservé en file locale).");
                else sb.Append(XapiPending == 0 ? "xAPI : statement envoyé au LRS." : $"xAPI : {XapiPending} statement(s) en attente de réseau, renvoi automatique.");
                return sb.ToString();
            }
        }

        public string FileList
        {
            get
            {
                var sb = new StringBuilder();
                if (!string.IsNullOrEmpty(JsonPath)) sb.Append("Résultat JSON : ").Append(JsonPath).Append('\n');
                if (!string.IsNullOrEmpty(AttestationPath)) sb.Append("Attestation : ").Append(AttestationPath).Append('\n');
                if (!string.IsNullOrEmpty(BadgePath)) sb.Append("Badge : ").Append(BadgePath);
                return sb.ToString();
            }
        }
    }

    /// <summary>
    /// Service persistant (créé dans S00_Boot, ou depuis Resources si une scène est lancée seule dans l'éditeur) :
    /// données, session, entrées, voix, haptique, export et ponts LMS.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameManager : MonoBehaviour
    {
        public const string ResourcePath = "SafeGestures/GameManager";

        [Header("Données")]
        [SerializeField] private SharedScoreConfig scoreConfig;
        [SerializeField] private ChokeScenarioDefinition chokeScenario;
        [SerializeField] private PostTestDefinition postTest;
        [SerializeField] private List<KpiDefinition> kpis = new List<KpiDefinition>();
        [SerializeField] private InputActionAsset inputActions;

        [Header("Services (composants de ce GameObject)")]
        [SerializeField] private HapticFeedbackManager haptics;
        [SerializeField] private HandshakeSimulator handshake;
        [SerializeField] private GamepadFallback fallback;
        [SerializeField] private VoiceCommandRecognizer voice;
        [SerializeField] private LmsBridgeXAPI xapi;

        public static GameManager Instance { get; private set; }

        public SharedScoreConfig ScoreConfig => scoreConfig;
        public ChokeScenarioDefinition ChokeScenario => chokeScenario;
        public PostTestDefinition PostTest => postTest;
        public IReadOnlyList<KpiDefinition> Kpis => kpis;
        public InputActionAsset InputActionsAsset => inputActions;
        public HapticFeedbackManager Haptics => haptics;
        public HandshakeSimulator Handshake => handshake;
        public GamepadFallback Fallback => fallback;
        public VoiceCommandRecognizer Voice => voice;
        public LmsBridgeXAPI Xapi => xapi;

        public SafeGesturesInputActions Controls { get; private set; }
        public SessionManager Session { get; private set; }
        public ResultExporter Exporter { get; private set; }
        public LmsConfig LmsConfig { get; private set; }
        public LmsBridgeSCORM Scorm { get; private set; }
        public string DataDirectory { get; private set; }

        /// <summary>Renvoie l'instance, en l'instanciant depuis Resources/SafeGestures/GameManager si besoin.</summary>
        public static GameManager EnsureExists()
        {
            if (Instance != null) return Instance;
            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null)
                throw new InvalidOperationException($"Prefab Resources/{ResourcePath} introuvable : lancez SafeGestures > Assistant d'installation.");
            Instantiate(prefab).name = "GameManager";
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Initialize();
        }

        private void Initialize()
        {
            string[] args = Environment.GetCommandLineArgs();
            DataDirectory = Path.Combine(Application.persistentDataPath, "SafeGestures");
            Session = SessionManager.FromCommandLine(args);
            Exporter = new ResultExporter(DataDirectory);
            LmsConfig = LmsConfig.Load(Path.Combine(Application.streamingAssetsPath, "lms_config.json"), args);
            Scorm = new LmsBridgeSCORM(LmsBridgeSCORM.CreateDefaultApi(Path.Combine(DataDirectory, "lms")));

            Controls = new SafeGesturesInputActions(inputActions);
            fallback.Initialize(Controls);
            voice.Initialize(Controls);
            handshake.Initialize(haptics);
            xapi.Configure(LmsConfig, new OfflineQueue("sg_xapi_queue", SystemInfo.deviceUniqueIdentifier + "|SafeGestures"), Path.Combine(DataDirectory, "lms"));
        }

        public void LoadScene(string sceneName)
        {
            haptics.StopAll();
            voice.StopListening();
            Time.timeScale = 1f;
            if (Application.CanStreamedLevelBeLoaded(sceneName))
            {
                SceneManager.LoadScene(sceneName);
                return;
            }
#if UNITY_EDITOR
            // Scène présente sur le disque mais absente des Build Settings : on la charge quand même dans l'éditeur.
            string path = "Assets/Scenes/" + sceneName + ".unity";
            if (System.IO.File.Exists(path))
            {
                Debug.LogWarning($"[SafeGestures] {sceneName} n'est pas dans File > Build Profiles (Scene List) : chargée directement. Relancez l'étape 3 de l'assistant pour corriger.");
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            string message = $"La scène « {sceneName} » est introuvable. Arrêtez Play, puis lancez SafeGestures > Assistant d'installation > 3. Générer (elle recrée toutes les scènes).";
            Debug.LogError("[SafeGestures] " + message);
            SafeGestures.UI.GuideOverlay.ShowError(message);
        }

        /// <summary>
        /// Transmission finale après le post-test : JSON d'export, SCORM 1.2, statement xAPI (file d'attente hors ligne),
        /// et, si le module est validé (scénario + post-test), attestation PDF et badge Open Badges.
        /// Seul le premier passage complet (hors rejeu) est transmis.
        /// </summary>
        public FinalReport SubmitFinalResults()
        {
            var report = new FinalReport();
            var model = Session.OfficialEvaluation;
            report.OfficialResultAvailable = model != null;
            if (model == null) return report;

            DateTime now = DateTime.UtcNow;
            report.JsonPath = Exporter.SaveJson(model, Session, now);

            if (LmsConfig.scormEnabled)
                report.ScormWritten = Scorm.Report(model, Session.LearnerId, Session.SessionToken, now, Session.PostTest);

            string statementId = Guid.NewGuid().ToString();
            string statement = LmsBridgeXAPI.BuildCompletedStatement(model, Session.LearnerId, Session.LearnerName, Session.SessionToken,
                Session.PostTest, LmsConfig, chokeScenario.title, now, statementId);
            xapi.Send(statement, statementId);
            report.XapiConfigured = xapi.IsReady;
            report.XapiPending = xapi.PendingCount;

            report.Certified = Session.IsCertified;
            if (report.Certified)
            {
                report.AttestationPath = Exporter.ExportAttestationPdf(model, Session, scoreConfig, now);
                report.BadgePath = Exporter.ExportBadge(model, Session, scoreConfig, now);
            }
            return report;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Controls?.Dispose();
            Instance = null;
        }
    }
}
