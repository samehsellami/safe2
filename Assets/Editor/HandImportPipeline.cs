using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Import de la main réaliste CGTrader (Assets/ThirdParty/Hand) : choix du modèle (FBX de préférence, sinon OBJ),
    /// matériaux URP à partir des textures du dossier, échelle ramenée à une main adulte (~19 cm),
    /// détection d'un rig (os de doigts) ; sans rig, la main est animée par transforms (HandRoot / HandTremble).
    /// </summary>
    public static class HandImportPipeline
    {
        public const float TargetHandLength = 0.19f;

        public static string Run(SetupSettings settings, SetupReport report)
        {
            report.Section("Main CGTrader (vue FPS)");
            var models = AssetDatabase.IsValidFolder(SgPaths.Hand)
                ? AssetDatabase.FindAssets("t:Model", new[] { SgPaths.Hand }).Select(AssetDatabase.GUIDToAssetPath).ToList()
                : new System.Collections.Generic.List<string>();
            if (models.Count == 0)
            {
                report.Error("Aucun modèle de main dans Assets/ThirdParty/Hand (FBX ou OBJ attendu).");
                return null;
            }

            string path = !string.IsNullOrEmpty(settings.handModel) && models.Contains(settings.handModel)
                ? settings.handModel
                : models.OrderBy(p => p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) ? 0 : 1).ThenBy(p => p.Length).First();
            settings.handModel = path;
            settings.Save();

            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.globalScale = 1f;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.addCollider = false;
            importer.importAnimation = false;
            importer.SaveAndReimport();

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            bool rigged = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s => s.bones != null && s.bones.Length > 3);
            importer.animationType = rigged ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;

            var bounds = HospitalLayoutBuilder.MeasurePrefab(prefab);
            float longest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            if (longest > 0.0001f && (longest > 0.4f || longest < 0.1f)) importer.globalScale = TargetHandLength / longest;
            report.Info($"{Path.GetFileName(path)} : taille d'origine {longest:0.###} m → échelle {importer.globalScale:0.####}.");

            var textures = AssetDatabase.FindAssets("t:Texture2D", new[] { SgPaths.Hand }).Select(AssetDatabase.GUIDToAssetPath).ToList();
            foreach (var t in textures) UrpMaterialFactory.ConfigureTextureImporter(t, TextureSetMatcher.Classify(t).kind);

            var names = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m => m.name)
                .Concat(importer.GetExternalObjectMap().Keys.Where(k => k.type == typeof(Material)).Select(k => k.name))
                .Distinct().ToList();
            foreach (var name in names)
            {
                var mat = UrpMaterialFactory.GetOrCreate($"{SgPaths.HandMaterials}/{Regex.Replace(name, "[^A-Za-z0-9_-]", "_")}.mat", UrpMaterialFactory.LitShader);
                var set = TextureSetMatcher.FindSet(name, textures);
                if (set.Count == 0)
                {
                    // Un seul jeu de textures dans le dossier (cas usuel) : il s'applique à tous les matériaux de la main.
                    var stems = textures.Select(t => TextureSetMatcher.Classify(t)).Where(c => c.kind != MapKind.Unknown).Select(c => c.stem).Distinct().ToList();
                    if (stems.Count == 1) set = TextureSetMatcher.FindSet(stems[0], textures);
                }
                if (set.Count > 0) UrpMaterialFactory.ApplyPbr(mat, set, SgPaths.Hand + "/Packed");
                else
                {
                    mat.SetColor("_BaseColor", new Color(0.86f, 0.68f, 0.58f));
                    mat.SetFloat("_Smoothness", 0.4f);
                    report.Warn($"Main : aucune texture pour « {name} », teinte peau unie appliquée.");
                }
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), mat);
            }
            importer.SaveAndReimport();

            int fingerBones = prefab.GetComponentsInChildren<Transform>(true)
                .Count(t => Regex.IsMatch(t.name.ToLowerInvariant(), "thumb|index|middle|ring|pinky|little|finger") && t.GetComponent<Renderer>() == null);
            report.Info(rigged
                ? $"Main riggée : {fingerBones} os de doigts détectés (flexion procédurale par HandController)."
                : "Main sans rig : animation par transforms (HandRoot / HandTremble) — aucune flexion des doigts.");
            return path;
        }
    }
}
