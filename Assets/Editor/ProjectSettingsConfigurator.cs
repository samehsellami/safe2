using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Réglages du projet : layers (Interactable, FirstPersonArms), matrice physique, Input System seul,
    /// Player (Windows x64, 1920×1080 fenêtré, espace linéaire), URP (HDR, MSAA, SSAO) et profil de post-process
    /// (bloom léger, tonemapping neutre, color grading neutre).
    /// </summary>
    public static class ProjectSettingsConfigurator
    {
        public const string InteractableLayer = "Interactable";
        public const string ArmsLayer = "FirstPersonArms";
        public const string VolumeProfilePath = SgPaths.Settings + "/SG_PostProcess.asset";

        public static void Run(SetupReport report)
        {
            report.Section("Réglages du projet");
            EnsureLayer(InteractableLayer, report);
            EnsureLayer(ArmsLayer, report);
            int arms = LayerMask.NameToLayer(ArmsLayer);
            for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(arms, i, true);
            report.Info("Layer FirstPersonArms exclu de toutes les collisions physiques.");

            SetNewInputSystemOnly(report);
            ApplyPlayerSettings();
            report.Info("Player : SafeGestures, Windows x64, 1920×1080 fenêtré redimensionnable, espace couleur linéaire.");
            ConfigureUrp(report);
            CreateVolumeProfile(report);
            AssetDatabase.SaveAssets();
        }

        public static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "SafeGestures";
            PlayerSettings.productName = "SafeGestures";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        }

        private static void EnsureLayer(string name, SetupReport report)
        {
            if (LayerMask.NameToLayer(name) >= 0) return;
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            for (int i = 8; i < layers.arraySize; i++)
            {
                var layer = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(layer.stringValue)) continue;
                layer.stringValue = name;
                tagManager.ApplyModifiedProperties();
                report.Info($"Layer « {name} » créé (index {i}).");
                return;
            }
            report.Error($"Aucun emplacement libre pour le layer « {name} ».");
        }

        private static void SetNewInputSystemOnly(SetupReport report)
        {
            var playerSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            if (playerSettings == null) return;
            var so = new SerializedObject(playerSettings);
            var handler = so.FindProperty("activeInputHandler");
            if (handler == null)
            {
                report.Warn("Réglage « Active Input Handling » introuvable : vérifiez Project Settings > Player > Other Settings.");
                return;
            }
            if (handler.intValue == 1) return;
            handler.intValue = 1; // 0 = ancien, 1 = Input System, 2 = les deux
            so.ApplyModifiedProperties();
            report.Warn("Active Input Handling = Input System Package (New) : redémarrez l'éditeur quand Unity le propose.");
        }

        private static void ConfigureUrp(SetupReport report)
        {
            var urp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null)
            {
                var guid = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset").FirstOrDefault();
                urp = guid != null ? AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid)) : null;
            }
            if (urp == null)
            {
                SgPaths.EnsureFolder(SgPaths.Settings);
                var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, SgPaths.Settings + "/SG_UniversalRenderer.asset");
                urp = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urp, SgPaths.Settings + "/SG_URP.asset");
                report.Info("Asset URP créé : Assets/Settings/SG_URP.asset.");
            }

            GraphicsSettings.defaultRenderPipeline = urp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.SetQualityLevel(current, false);

            urp.supportsHDR = true;
            urp.msaaSampleCount = 4;
            urp.shadowDistance = 25f;
            EditorUtility.SetDirty(urp);

            var dataList = new SerializedObject(urp).FindProperty("m_RendererDataList");
            var renderer = dataList != null && dataList.arraySize > 0 ? dataList.GetArrayElementAtIndex(0).objectReferenceValue as ScriptableRendererData : null;
            if (renderer == null)
            {
                report.Error("Renderer URP introuvable.");
                return;
            }
            EnsureRendererFeature(renderer, "UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion", "SSAO", report);
            report.Info($"URP : {AssetDatabase.GetAssetPath(urp)} (HDR, MSAA 4×, SSAO sur {renderer.name}).");
        }

        private static void EnsureRendererFeature(ScriptableRendererData renderer, string typeName, string displayName, SetupReport report)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(typeName)).FirstOrDefault(t => t != null);
            if (type == null)
            {
                report.Warn($"Renderer feature {typeName} introuvable dans cette version d'URP : ajoutez l'AO manuellement.");
                return;
            }
            if (renderer.rendererFeatures.Any(f => f != null && f.GetType() == type)) return;

            var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
            feature.name = displayName;
            AssetDatabase.AddObjectToAsset(feature, renderer);
            AssetDatabase.SaveAssets();

            var so = new SerializedObject(renderer);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
            if (map != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId))
            {
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            }
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(renderer);
            report.Info($"Renderer feature « {displayName} » ajoutée.");
        }

        private static void CreateVolumeProfile(SetupReport report)
        {
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath) != null) return;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.25f);
            bloom.threshold.Override(1.1f);
            bloom.scatter.Override(0.6f);

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0f);
            color.contrast.Override(0f);
            color.saturation.Override(0f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.12f);

            foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            report.Info("Profil de post-process : bloom léger, tonemapping Neutral, color grading neutre, vignette légère.");
        }
    }
}
