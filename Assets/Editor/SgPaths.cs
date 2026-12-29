using System.IO;
using UnityEditor;
using UnityEngine;

namespace SafeGestures.Editor
{
    /// <summary>Chemins du projet utilisés par les outils d'installation.</summary>
    public static class SgPaths
    {
        public const string DefaultSourceRoot = @"C:\Users\sameh\Downloads\Nouveau dossier (39)";
        public const string DefaultHandRoot = @"C:\Users\sameh\Downloads\Nouveau dossier (36)\hand";

        public const string ThirdParty = "Assets/ThirdParty";
        public const string Hospital = ThirdParty + "/HospitalAssets";
        public const string HospitalFbx = Hospital + "/FBX";
        public const string HospitalTextures = Hospital + "/Textures";
        public const string HospitalPacked = HospitalTextures + "/Packed";
        public const string HospitalMaterials = Hospital + "/Materials";
        public const string Mixamo = ThirdParty + "/Mixamo";
        public const string MixamoTextures = Mixamo + "/Textures";
        public const string Hand = ThirdParty + "/Hand";
        public const string HandMaterials = Hand + "/Materials";

        public const string Animations = "Assets/Animations";
        public const string Controllers = Animations + "/Controllers";
        public const string HandClips = Animations + "/Apprenant";
        public const string Timelines = Animations + "/Timelines";

        public const string Prefabs = "Assets/Prefabs";
        public const string ResourcesFolder = "Assets/Resources/SafeGestures";
        public const string Data = "Assets/Data";
        public const string Settings = "Assets/Settings";
        public const string HapticProfiles = Settings + "/HapticProfiles";
        public const string UI = "Assets/UI";
        public const string Panels = UI + "/Panels";
        public const string Scenes = "Assets/Scenes";
        public const string InputActions = "Assets/Scripts/Input/SafeGesturesInputActions.inputactions";
        public const string SetupSettingsAsset = Settings + "/SafeGesturesSetup.asset";

        public static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        public static string ToFull(string assetPath) => Path.GetFullPath(Path.Combine(ProjectRoot, assetPath));

        public static string ToAssetPath(string fullPath)
        {
            string root = ProjectRoot.Replace('\\', '/').TrimEnd('/') + "/";
            return fullPath.Replace('\\', '/').Replace(root, string.Empty);
        }

        /// <summary>Crée récursivement un dossier d'assets (ex. Assets/ThirdParty/Hand).</summary>
        public static void EnsureFolder(string assetPath)
        {
            assetPath = assetPath.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(assetPath));
        }

        public static string Scene(string sceneName) => $"{Scenes}/{sceneName}.unity";
    }
}
