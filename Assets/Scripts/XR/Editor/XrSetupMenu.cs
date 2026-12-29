using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SafeGestures.XR.Editor
{
    /// <summary>
    /// SafeGestures > 6. Configurer le mode XR : retrouve les prefabs des échantillons XR Interaction Toolkit
    /// (XR Origin mains/manettes, simulateur) et les enregistre dans Resources/SafeGestures/XrRigConfig.
    /// </summary>
    public static class XrSetupMenu
    {
        private const string AssetPath = "Assets/Resources/SafeGestures/XrRigConfig.asset";

        [MenuItem("SafeGestures/Lancer S03 - Mains et gel XR", priority = 10)]
        public static void LaunchScenario()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            const string path = "Assets/Scenes/S03_Scenario_Etouffement.unity";
            var config = AssetDatabase.LoadAssetAtPath<XrRigConfig>(AssetPath);
            if (!config || !config.xrOrigin || !AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
            {
                Debug.LogError("[SafeGestures XR] Scène S03 ou configuration XR introuvable.");
                return;
            }
            if (EditorSceneManager.playModeStartScene != null &&
                AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) != path)
            {
                Debug.LogError("[SafeGestures XR] Une autre scène est imposée au démarrage : " + EditorSceneManager.playModeStartScene.name);
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            if (scene.isLoaded && scene.path == path) EditorApplication.isPlaying = true;
        }

        [MenuItem("SafeGestures/6. Configurer le mode XR", priority = 60)]
        public static void Configure()
        {
            string origin = Prefab("XR Origin Hands (XR Rig)") ?? Prefab("XR Origin (XR Rig)") ?? PrefabContaining("XR Origin");
            string simulator = Prefab("XR Interaction Simulator") ?? Prefab("XR Device Simulator") ?? PrefabContaining("Simulator");

            if (origin == null)
            {
                EditorUtility.DisplayDialog("SafeGestures — mode XR",
                    "Aucun « XR Origin » trouvé.\n\nWindow > Package Manager > XR Interaction Toolkit > onglet Samples : importez « Starter Assets » (et « Hands Interaction Demo »), puis relancez ce menu.",
                    "OK");
                return;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder("Assets/Resources/SafeGestures")) AssetDatabase.CreateFolder("Assets/Resources", "SafeGestures");
            var config = AssetDatabase.LoadAssetAtPath<XrRigConfig>(AssetPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<XrRigConfig>();
                AssetDatabase.CreateAsset(config, AssetPath);
            }
            config.xrOrigin = AssetDatabase.LoadAssetAtPath<GameObject>(origin);
            config.simulator = simulator != null ? AssetDatabase.LoadAssetAtPath<GameObject>(simulator) : null;
            config.leftControllerHand = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Hands/1.10.0/HandVisualizer/Models/LeftHand.fbx");
            config.rightControllerHand = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Hands/1.10.0/HandVisualizer/Models/RightHand.fbx");
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();

            PlayerPrefs.SetInt("sg_xr", 1);
            PlayerPrefs.Save();

            EditorUtility.DisplayDialog("SafeGestures — mode XR",
                "Mode XR configuré et activé.\n\n" +
                $"Rig : {Path.GetFileNameWithoutExtension(origin)}\n" +
                $"Simulateur : {(simulator != null ? Path.GetFileNameWithoutExtension(simulator) : "aucun (importez l'échantillon XR Interaction Simulator)")}\n\n" +
                "Ouvrez S00_Boot puis Play : la mise en situation se lance en XR. " +
                "Toutes les scènes (accueil, mise en situation, débriefing, post-test) se pilotent aux manettes. " +
                "SafeGestures > 7 pour revenir au clavier / souris.",
                "OK");
        }

        [MenuItem("SafeGestures/7. Désactiver le mode XR (clavier / souris)", priority = 61)]
        public static void Disable()
        {
            PlayerPrefs.SetInt("sg_xr", 0);
            PlayerPrefs.Save();
            EditorUtility.DisplayDialog("SafeGestures — mode XR", "Mode XR désactivé : toutes les scènes reviennent au clavier / souris. SafeGestures > 6 pour le réactiver.", "OK");
        }

        private static string Prefab(string exactName) =>
            AssetDatabase.FindAssets("t:Prefab " + exactName.Split(' ')[0])
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileNameWithoutExtension(p) == exactName)
                .OrderBy(p => p.Contains("Samples") ? 0 : 1)
                .FirstOrDefault();

        private static string PrefabContaining(string part) =>
            AssetDatabase.FindAssets("t:Prefab")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.Contains("Samples") && Path.GetFileNameWithoutExtension(p).Contains(part))
                .OrderBy(p => p.Length)
                .FirstOrDefault();
    }
}
