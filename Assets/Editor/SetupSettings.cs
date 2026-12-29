using UnityEditor;
using UnityEngine;

namespace SafeGestures.Editor
{
    /// <summary>Choix persistants de l'assistant : dossier source et attribution des personnages Mixamo aux rôles.</summary>
    public sealed class SetupSettings : ScriptableObject
    {
        public string sourceRoot = SgPaths.DefaultSourceRoot;
        [Tooltip("Dossier de la main CGTrader (peut être hors du dossier source).")]
        public string handSourceRoot = SgPaths.DefaultHandRoot;
        [Tooltip("FBX Mixamo « With Skin » (chemins Assets/…) par rôle.")]
        public string victimModel;
        public string witnessModel;
        public string trainerModel;
        public string mannequinModel;
        public string handModel;

        [Header("Dimensions de l'environnement hospitalier (m)")]
        [Min(6f)] public float roomWidth = 10f;
        [Min(6f)] public float roomDepth = 9f;
        [Min(2.5f)] public float corridorDepth = 4f;

        public static SetupSettings LoadOrCreate()
        {
            var settings = AssetDatabase.LoadAssetAtPath<SetupSettings>(SgPaths.SetupSettingsAsset);
            if (settings != null) return settings;
            SgPaths.EnsureFolder(SgPaths.Settings);
            settings = CreateInstance<SetupSettings>();
            AssetDatabase.CreateAsset(settings, SgPaths.SetupSettingsAsset);
            AssetDatabase.SaveAssets();
            return settings;
        }

        public void Save()
        {
            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssetIfDirty(this);
        }
    }
}
