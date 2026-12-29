using System.Collections.Generic;
using SafeGestures.Data;
using SafeGestures.Evaluation;
using SafeGestures.Haptics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UIElements;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Crée les ScriptableObjects avec leurs valeurs par défaut (barème 100 points, KPI, étapes, scénario, post-test),
    /// les profils haptiques, les PanelSettings UI Toolkit et les RenderTextures des interfaces en World Space.
    /// Les assets existants ne sont pas écrasés (les réglages faits à la main sont conservés).
    /// </summary>
    public static class DataAssetFactory
    {
        public sealed class DataAssets
        {
            public SharedScoreConfig ScoreConfig;
            public ChokeScenarioDefinition Scenario;
            public PostTestDefinition PostTest;
            public readonly List<KpiDefinition> Kpis = new List<KpiDefinition>();
            public GamepadRumbleProfile BackBlow, Heimlich, Success, Error;
            public PanelSettings ScreenPanel, WorldPanel, PhonePanel, ReportPanel;
            public Material WorldMaterial, PhoneMaterial, ReportMaterial;
        }

        public static DataAssets CreateAll(SetupReport report)
        {
            report.Section("Données (ScriptableObjects), profils haptiques, panneaux UI");
            SgPaths.EnsureFolder(SgPaths.Data);
            SgPaths.EnsureFolder(SgPaths.HapticProfiles);
            SgPaths.EnsureFolder(SgPaths.Panels);
            var a = new DataAssets();

            var reactivite = Competency("Competency_Reactivite", "reactivite", "Réactivité", 20, 12,
                "Depuis le passage en obstruction totale : analyse < 10 s, première claque < 15 s ; appel des secours < 30 s après l'expulsion.",
                ("reco_time", "Reconnaissance en moins de 10 s", 7), ("first_blow_time", "Première claque en moins de 15 s", 7), ("alert_time", "Appel en moins de 30 s", 6));
            var precision = Competency("Competency_Precision", "precision", "Précision", 30, 18,
                "Analyse juste de l'obstruction (partielle puis totale, sans frapper une victime qui tousse), placement dos/abdomen, force, 5 gestes maximum par série, relâchement.",
                ("assessment", "Analyse partielle / totale", 8), ("placement", "Placement des mains", 8), ("force", "Force suffisante", 6),
                ("count", "Nombre de gestes par série", 4), ("release", "Relâchement entre les compressions", 4));
            var ordre = Competency("Competency_Ordre", "ordre", "Ordre", 30, 18,
                "Évaluer > Reconnaître l'obstruction totale > Claques > Heimlich > Alerter > Surveiller.",
                ("order", "Respect de l'ordre de la procédure", 30));
            var communication = Competency("Competency_Communication", "communication", "Communication", 20, 12,
                "Encourager la toux, dialogue avec la victime, consignes au témoin, message complet au régulateur, appel vocal.",
                ("encourage_cough", "Encourager à tousser", 4), ("talk_victim", "Parler à la victime", 4), ("witness", "Consigne au témoin", 4),
                ("regulator_message", "Message complet au régulateur", 4), ("voice_call", "Appel par commande vocale", 4));

            a.ScoreConfig = LoadOrCreate<SharedScoreConfig>("SharedScoreConfig", c =>
                c.competencies = new List<CompetencyDefinition> { reactivite, precision, ordre, communication });

            var steps = new List<ScenarioStep>
            {
                Step("Step_0_Evaluer", StepId.Evaluer, 0, "Évaluer l'obstruction partielle", "Interpeller la victime qui tousse, l'encourager à tousser, ne pas frapper.", "precision"),
                Step("Step_1_Reconnaitre", StepId.Reconnaitre, 1, "Reconnaître l'obstruction totale", "Interpeller, constater qu'elle ne parle, ne tousse ni ne respire plus.", "reactivite"),
                Step("Step_2_Claques", StepId.Claques, 2, "Claques dans le dos", "Jusqu'à 5 claques entre les omoplates, victime penchée en avant.", "precision"),
                Step("Step_3_Heimlich", StepId.Heimlich, 3, "Compressions abdominales", "Jusqu'à 5 compressions au creux de l'estomac, 1 toutes les 2 s.", "precision"),
                Step("Step_4_Alerter", StepId.Alerter, 4, "Alerter les secours", "15 ou 112 : lieu, victime, état, gestes effectués.", "communication"),
                Step("Step_5_Surveiller", StepId.Surveiller, 5, "Surveiller la victime", "Vérifier la respiration, rassurer, rester auprès d'elle.", "ordre")
            };

            a.Scenario = LoadOrCreate<ChokeScenarioDefinition>("ChokeScenarioDefinition", s =>
            {
                s.steps = steps;
                s.ResetMessageItemsToDefault();
            });
            a.PostTest = LoadOrCreate<PostTestDefinition>("PostTest_Etouffement", p => p.ResetToDefault());

            a.Kpis.Add(Kpi("Kpi_Completion", "completion", "Complétion", 90, "%", "Sessions terminées (post-test validé) / sessions démarrées."));
            a.Kpis.Add(Kpi("Kpi_Progression", "progression", "Progression", 95, "%", "Phases P1→P4 atteintes / phases prévues."));
            a.Kpis.Add(Kpi("Kpi_ScoreCompetence", "competency_score", "Score par compétence", 70, "%", "Score de chaque compétence / maximum de la compétence."));
            a.Kpis.Add(Kpi("Kpi_RetentionJ30", "retention_d30", "Rétention J+30", 75, "%", "Score au post-test rejoué 30 jours après la session."));
            a.Kpis.Add(Kpi("Kpi_RemonteeLMS", "lms_upload", "Remontée LMS", 98, "%", "Statements xAPI acceptés par le LRS / statements émis."));
            a.Kpis.Add(Kpi("Kpi_Satisfaction", "satisfaction", "Satisfaction", 4f, "/5", "Moyenne du questionnaire de satisfaction à chaud."));

            a.BackBlow = Haptic("BackBlowRumble", 0.95f, 0.35f, 0.12f, 1, 0.05f, true,
                new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.12f, 1f), new Keyframe(1f, 0f)));
            a.Heimlich = Haptic("HeimlichRumble", 0.55f, 0.12f, 0.45f, 1, 0.05f, true,
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f)));
            a.Success = Haptic("SuccessRumble", 0.3f, 0.55f, 0.12f, 2, 0.1f, false, AnimationCurve.Constant(0f, 1f, 1f));
            a.Error = Haptic("ErrorRumble", 0.2f, 0.85f, 0.07f, 3, 0.06f, false, AnimationCurve.Constant(0f, 1f, 1f));

            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(SgPaths.UI + "/SafeGesturesTheme.tss");
            if (theme == null) report.Error("Assets/UI/SafeGesturesTheme.tss introuvable.");
            a.ScreenPanel = Panel("PS_Screen", theme, null);
            var worldRt = RenderTex("RT_WorldInstructions", 1024, 640);
            var reportRt = RenderTex("RT_WorldReport", 1600, 900);
            a.ReportPanel = Panel("PS_WorldReport", theme, reportRt);
            a.ReportMaterial = UrpMaterialFactory.CreateRenderTextureMaterial(SgPaths.Panels + "/M_WorldReport.mat", reportRt);
            var phoneRt = RenderTex("RT_Phone", 512, 1024);
            a.WorldPanel = Panel("PS_WorldInstructions", theme, worldRt);
            a.PhonePanel = Panel("PS_Phone", theme, phoneRt);
            a.WorldMaterial = UrpMaterialFactory.CreateRenderTextureMaterial(SgPaths.Panels + "/M_WorldInstructions.mat", worldRt);
            a.PhoneMaterial = UrpMaterialFactory.CreateRenderTextureMaterial(SgPaths.Panels + "/M_PhoneScreen.mat", phoneRt);

            AssetDatabase.SaveAssets();
            report.Info("4 compétences (20/30/30/20, seuils 12/18/18/12), 6 KPI, 6 étapes, scénario, post-test, 4 profils haptiques, 4 PanelSettings (écran, consignes 3D, téléphone, rapport mural).");
            return a;
        }

        private static T LoadOrCreate<T>(string name, System.Action<T> init, string folder = SgPaths.Data) where T : ScriptableObject
        {
            string path = $"{folder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            init?.Invoke(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static CompetencyDefinition Competency(string asset, string key, string label, float max, float threshold, string description,
            params (string id, string label, float points)[] criteria) =>
            LoadOrCreate<CompetencyDefinition>(asset, c =>
            {
                c.key = key;
                c.displayName = label;
                c.maxPoints = max;
                c.passThreshold = threshold;
                c.description = description;
                c.criteria = new List<CriterionDefinition>();
                foreach (var (id, l, p) in criteria) c.criteria.Add(new CriterionDefinition(id, l, p));
            });

        private static ScenarioStep Step(string asset, StepId id, int order, string label, string description, string competency) =>
            LoadOrCreate<ScenarioStep>(asset, s =>
            {
                s.stepId = id;
                s.order = order;
                s.label = label;
                s.description = description;
                s.competencyKey = competency;
            });

        private static KpiDefinition Kpi(string asset, string id, string label, float target, string unit, string measurement) =>
            LoadOrCreate<KpiDefinition>(asset, k =>
            {
                k.kpiId = id;
                k.label = label;
                k.targetValue = target;
                k.unit = unit;
                k.comparison = KpiComparison.AtLeast;
                k.measurement = measurement;
            });

        private static GamepadRumbleProfile Haptic(string id, float low, float high, float duration, int pulses, float interval, bool scale, AnimationCurve envelope) =>
            LoadOrCreate<GamepadRumbleProfile>(id, p =>
            {
                p.profileId = id;
                p.lowFrequency = low;
                p.highFrequency = high;
                p.pulseDuration = duration;
                p.pulseCount = pulses;
                p.pulseInterval = interval;
                p.scaleWithForce = scale;
                p.envelope = envelope;
            }, SgPaths.HapticProfiles);

        private static RenderTexture RenderTex(string name, int width, int height)
        {
            string path = $"{SgPaths.Panels}/{name}.renderTexture";
            var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
            if (rt != null) return rt;
            rt = new RenderTexture(width, height, 24, GraphicsFormat.R8G8B8A8_SRGB) { name = name, useMipMap = false, antiAliasing = 1 };
            AssetDatabase.CreateAsset(rt, path);
            return rt;
        }

        private static PanelSettings Panel(string name, ThemeStyleSheet theme, RenderTexture target)
        {
            var panel = LoadOrCreate<PanelSettings>(name, p =>
            {
                if (target == null)
                {
                    p.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                    p.referenceResolution = new Vector2Int(1920, 1080);
                    p.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                    p.match = 0.5f;
                }
                else
                {
                    p.scaleMode = PanelScaleMode.ConstantPixelSize;
                    p.scale = 1f;
                    p.targetTexture = target;
                    p.clearColor = true;
                    p.colorClearValue = new Color(0f, 0f, 0f, 0f);
                }
            }, SgPaths.Panels);
            if (panel.themeStyleSheet == null && theme != null)
            {
                panel.themeStyleSheet = theme;
                EditorUtility.SetDirty(panel);
            }
            return panel;
        }
    }
}
