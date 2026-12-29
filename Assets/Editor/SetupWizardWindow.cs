using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Assistant d'installation (menu SafeGestures) : 1. vérifier les sources, 2. importer et configurer les assets,
    /// 3. générer données, Animators, prefabs, timelines et scènes, 4. build Windows. « Tout installer » enchaîne 1 à 3.
    /// </summary>
    public sealed class SetupWizardWindow : EditorWindow
    {
        private SetupSettings settings;
        private SetupReport lastReport;
        private Vector2 scroll;
        private List<string> characters = new List<string>();

        [MenuItem("SafeGestures/Assistant d'installation", priority = 0)]
        public static void Open() => GetWindow<SetupWizardWindow>("SafeGestures").minSize = new Vector2(620, 560);

        [MenuItem("SafeGestures/Tout installer (1 → 3)", priority = 1)]
        public static void InstallAllMenu() => ShowReport(SetupPipeline.InstallAll(SetupSettings.LoadOrCreate()));

        private void OnEnable()
        {
            settings = SetupSettings.LoadOrCreate();
            RefreshCharacters();
        }

        private void RefreshCharacters()
        {
            characters = AssetDatabase.IsValidFolder(SgPaths.Mixamo)
                ? MixamoImportPipeline.Classify(new SetupReport()).Characters
                : new List<string>();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("SafeGestures — scénario « Étouffement »", EditorStyles.boldLabel);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("Arrêtez d'abord le mode Play (bouton ■ en haut au centre) : les scènes ne peuvent pas être générées pendant Play.", MessageType.Error);
                if (GUILayout.Button("Arrêter Play")) EditorApplication.isPlaying = false;
                return;
            }
            EditorGUILayout.HelpBox("Les assets sont lus dans le dossier source, copiés dans Assets/ThirdParty puis configurés. " +
                                    "Relancer une étape est sans risque : les fichiers identiques ne sont pas recopiés.", MessageType.None);

            using (new EditorGUILayout.HorizontalScope())
            {
                settings.sourceRoot = EditorGUILayout.TextField("Dossier source", settings.sourceRoot);
                if (GUILayout.Button("…", GUILayout.Width(28)))
                {
                    string picked = EditorUtility.OpenFolderPanel("Dossier des assets SafeGestures", settings.sourceRoot, string.Empty);
                    if (!string.IsNullOrEmpty(picked)) settings.sourceRoot = picked;
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                settings.handSourceRoot = EditorGUILayout.TextField("Dossier de la main", settings.handSourceRoot);
                if (GUILayout.Button("…", GUILayout.Width(28)))
                {
                    string picked = EditorUtility.OpenFolderPanel("Dossier de la main CGTrader", settings.handSourceRoot, string.Empty);
                    if (!string.IsNullOrEmpty(picked)) settings.handSourceRoot = picked;
                }
            }

            EditorGUILayout.LabelField("Dimensions de l'hôpital (m)", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                settings.roomWidth = Mathf.Max(6f, EditorGUILayout.FloatField("Salle : largeur", settings.roomWidth));
                settings.roomDepth = Mathf.Max(6f, EditorGUILayout.FloatField("profondeur", settings.roomDepth));
            }
            settings.corridorDepth = Mathf.Max(2.5f, EditorGUILayout.FloatField("Couloir : profondeur", settings.corridorDepth));

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Personnages Mixamo (With Skin) par rôle", EditorStyles.boldLabel);
            if (characters.Count == 0)
            {
                EditorGUILayout.HelpBox("Aucun personnage importé : exécutez l'étape 2 puis revenez choisir les rôles.", MessageType.Info);
            }
            else
            {
                settings.victimModel = RolePopup("Victime", settings.victimModel);
                settings.witnessModel = RolePopup("Témoin", settings.witnessModel);
                settings.trainerModel = RolePopup("Formateur / secours", settings.trainerModel);
                settings.mannequinModel = RolePopup("Mannequin d'étouffement", settings.mannequinModel);
            }
            if (GUI.changed) settings.Save();

            EditorGUILayout.Space();
            if (GUILayout.Button("1. Vérifier les sources", GUILayout.Height(26))) Run(() => SetupPipeline.VerifySources(settings));
            if (GUILayout.Button("2. Importer et configurer les assets (URP, Mixamo, main)", GUILayout.Height(26)))
            {
                Run(() => SetupPipeline.ImportAndConfigure(settings));
                RefreshCharacters();
            }
            if (GUILayout.Button("3. Générer données, Animators, prefabs, timelines, scènes", GUILayout.Height(26))) Run(() => SetupPipeline.Generate(settings, null));
            if (GUILayout.Button("Tout installer (1 → 3)", GUILayout.Height(32)))
            {
                Run(() => SetupPipeline.InstallAll(settings));
                RefreshCharacters();
            }
            if (GUILayout.Button("4. Build Windows x64", GUILayout.Height(26))) BuildScript.BuildWindowsMenu();
            if (GUILayout.Button("5. Générer les voix off (Windows)", GUILayout.Height(26))) Run(VoiceOverGenerator.Generate);

            if (lastReport == null) return;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(lastReport.HasErrors ? "Rapport : erreurs à corriger" : "Rapport : OK", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var (level, text) in lastReport.Lines)
            {
                var type = level == SetupReport.Level.Error ? MessageType.Error : level == SetupReport.Level.Warning ? MessageType.Warning : MessageType.None;
                if (text.StartsWith("## ")) EditorGUILayout.LabelField(text.Substring(3), EditorStyles.boldLabel);
                else EditorGUILayout.HelpBox(text, type);
            }
            EditorGUILayout.EndScrollView();
        }

        private string RolePopup(string label, string current)
        {
            var names = characters.Select(Path.GetFileName).ToArray();
            int index = Mathf.Max(0, characters.IndexOf(current));
            index = EditorGUILayout.Popup(label, index, names);
            return characters[index];
        }

        private void Run(System.Func<SetupReport> step)
        {
            lastReport = step();
            ShowReport(lastReport);
        }

        private static void ShowReport(SetupReport report)
        {
            string path = report.Save();
            Debug.Log($"[SafeGestures Setup] Rapport : {path}");
            if (report.HasErrors)
                EditorUtility.DisplayDialog("SafeGestures", "L'étape s'est terminée avec des erreurs. Détail dans la fenêtre et dans Logs/SafeGesturesSetup.md.", "OK");
        }
    }

    /// <summary>Enchaînement des étapes d'installation (utilisable aussi en ligne de commande via InstallAllBatch).</summary>
    public static class SetupPipeline
    {
        public static SetupReport VerifySources(SetupSettings settings)
        {
            var report = new SetupReport();
            AssetSourceLocator.Scan(settings.sourceRoot, settings.handSourceRoot, report);
            return report;
        }

        public static SetupReport ImportAndConfigure(SetupSettings settings) => ImportAndConfigure(settings, out _);

        public static SetupReport ImportAndConfigure(SetupSettings settings, out MixamoImportPipeline.Result mixamoResult)
        {
            var report = new SetupReport();
            mixamoResult = null;
            // Les sources absentes sont signalées mais n'empêchent pas de configurer ce qui est déjà dans Assets/ThirdParty.
            var inventory = AssetSourceLocator.Scan(settings.sourceRoot, settings.handSourceRoot, report);
            AssetSourceLocator.CopyToProject(inventory, report);
            ProjectSettingsConfigurator.Run(report);
            HospitalImportPipeline.Run(report);

            var mixamo = MixamoImportPipeline.Classify(report);
            MixamoImportPipeline.SuggestRoles(mixamo, settings);
            mixamoResult = MixamoImportPipeline.Run(mixamo, settings, report);
            MixamoMappingWriter.Write(settings, mixamoResult);
            HandImportPipeline.Run(settings, report);
            AssetDatabase.SaveAssets();
            return report;
        }

        /// <param name="resolved">Résultat Mixamo de l'étape 2 (null = reconfiguration des FBX Mixamo).</param>
        public static SetupReport Generate(SetupSettings settings, MixamoImportPipeline.Result resolved = null)
        {
            var report = new SetupReport();
            var result = resolved;
            if (result == null)
            {
                var mixamo = MixamoImportPipeline.Classify(report);
                MixamoImportPipeline.SuggestRoles(mixamo, settings);
                result = MixamoImportPipeline.Run(mixamo, settings, report);
                MixamoMappingWriter.Write(settings, result);
            }
            if (string.IsNullOrEmpty(settings.handModel)) HandImportPipeline.Run(settings, report);

            var data = DataAssetFactory.CreateAll(report);
            var handClips = HandClipFactory.CreateAll(report);
            var controllers = AnimatorControllerBuilder.BuildAll(result.Clips, handClips, report);
            var prefabs = PrefabBuilder.BuildAll(settings, controllers, data, settings.handModel, report);
            var timelines = TimelineFactory.CreateAll(report);
            SceneBuilder.BuildAll(settings, prefabs, data, timelines, report);
            AssetDatabase.SaveAssets();
            if (Application.platform == RuntimePlatform.WindowsEditor)
                foreach (var (level, text) in VoiceOverGenerator.Generate().Lines)
                    if (level == SetupReport.Level.Warning || level == SetupReport.Level.Error) report.Warn("Voix off : " + text);
                    else report.Info(text);
            report.Section("Terminé");
            report.Info(report.HasErrors
                ? "Des erreurs subsistent : corrigez-les (souvent un clip Mixamo manquant) puis relancez l'étape 3."
                : "Installation complète : ouvrez Assets/Scenes/S00_Boot.unity et lancez Play.");
            return report;
        }

        public static SetupReport InstallAll(SetupSettings settings)
        {
            var first = ImportAndConfigure(settings, out var mixamo);
            var second = Generate(settings, mixamo);
            foreach (var (level, text) in second.Lines)
            {
                if (level == SetupReport.Level.Error) first.Error(text);
                else if (level == SetupReport.Level.Warning) first.Warn(text);
                else first.Info(text);
            }
            return first;
        }

        /// <summary>
        /// Ligne de commande : Unity.exe -batchmode -quit -projectPath &lt;projet&gt;
        /// -executeMethod SafeGestures.Editor.SetupPipeline.InstallAllBatch [-sourceRoot "&lt;dossier&gt;"]
        /// </summary>
        public static void InstallAllBatch()
        {
            var settings = SetupSettings.LoadOrCreate();
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-sourceRoot") settings.sourceRoot = args[i + 1];
                if (args[i] == "-handRoot") settings.handSourceRoot = args[i + 1];
            }
            var report = InstallAll(settings);
            Debug.Log(report.ToMarkdown());
            report.Save();
            if (report.HasErrors) EditorApplication.Exit(1);
        }
    }
}
