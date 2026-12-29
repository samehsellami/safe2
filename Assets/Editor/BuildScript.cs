using System;
using System.IO;
using System.Linq;
using SafeGestures.Core;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Build Windows x64 (S00_Boot en premier, 1920×1080 fenêtré). Utilisable depuis le menu ou en ligne de commande :
    /// Unity.exe -batchmode -quit -projectPath &lt;projet&gt; -executeMethod SafeGestures.Editor.BuildScript.BuildWindows -logFile build.log
    /// Option : -buildOutput &lt;dossier&gt; (défaut : Builds/Windows).
    /// </summary>
    public static class BuildScript
    {
        public const string DefaultOutput = "Builds/Windows";

        [MenuItem("SafeGestures/4. Build Windows x64", priority = 40)]
        public static void BuildWindowsMenu()
        {
            var report = Build(DefaultOutput);
            EditorUtility.DisplayDialog("SafeGestures — Build", report, "OK");
        }

        /// <summary>Point d'entrée -executeMethod (code de sortie 1 en cas d'échec).</summary>
        public static void BuildWindows()
        {
            string output = DefaultOutput;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-buildOutput") output = args[i + 1];
            try
            {
                Debug.Log(Build(output));
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        private static string Build(string outputFolder)
        {
            ProjectSettingsConfigurator.ApplyPlayerSettings();
            var scenes = SceneNames.All.Select(SgPaths.Scene).ToArray();
            var missing = scenes.Where(s => !File.Exists(SgPaths.ToFull(s))).ToList();
            if (missing.Count > 0)
                throw new InvalidOperationException("Scènes absentes : " + string.Join(", ", missing) + ". Lancez SafeGestures > Assistant d'installation.");

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(outputFolder, "SafeGestures.exe"),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Build échoué ({summary.result}) : {summary.totalErrors} erreur(s). Consultez la console.");
            return $"Build réussi : {Path.GetFullPath(options.locationPathName)} ({summary.totalSize / (1024 * 1024)} Mo, {summary.totalTime.TotalSeconds:0} s).";
        }
    }
}
