using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Import du pack « Free Modular 3D hospital environment » (MadDuck) : FBX sans textures + textures PBR PNG.
    /// Pour chaque matériau des FBX, crée un matériau URP Lit et lui assigne le jeu de textures correspondant ;
    /// le matériau « Window » (sans texture) devient une vitre translucide. Colliders générés, échelle normalisée.
    /// </summary>
    public static class HospitalImportPipeline
    {
        private static readonly string[] GlassKeywords = { "window", "glass", "vitre", "verre", "fenetre" };

        public static List<string> ModelPaths() =>
            AssetDatabase.FindAssets("t:Model", new[] { SgPaths.HospitalFbx }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToList();

        public static void Run(SetupReport report)
        {
            report.Section("HospitalAssets : matériaux URP et textures PBR");
            if (!AssetDatabase.IsValidFolder(SgPaths.HospitalFbx))
            {
                report.Error("Assets/ThirdParty/HospitalAssets/FBX absent : lancez d'abord l'étape « Importer ».");
                return;
            }

            var textures = AssetDatabase.IsValidFolder(SgPaths.HospitalTextures)
                ? AssetDatabase.FindAssets("t:Texture2D", new[] { SgPaths.HospitalTextures }).Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => !p.StartsWith(SgPaths.HospitalPacked)).ToList()
                : new List<string>();
            foreach (var t in textures) UrpMaterialFactory.ConfigureTextureImporter(t, TextureSetMatcher.Classify(t).kind);
            report.Info($"{textures.Count} texture(s) PBR configurée(s).");

            var models = ModelPaths();
            if (models.Count == 0)
            {
                report.Error("Aucun FBX dans HospitalAssets/FBX.");
                return;
            }

            float scale = DetectScale(models, report);
            int materials = 0, glass = 0, untextured = 0;
            foreach (var path in models)
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                importer.addCollider = true;
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.globalScale = scale;
                importer.SaveAndReimport();

                // Matériaux intégrés (premier import) + matériaux déjà remappés (relance de l'étape).
                var names = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m => m.name)
                    .Concat(importer.GetExternalObjectMap().Keys.Where(k => k.type == typeof(Material)).Select(k => k.name))
                    .Distinct().ToList();
                foreach (var name in names)
                {
                    string lower = name.ToLowerInvariant();
                    string file = System.IO.Path.GetFileNameWithoutExtension(path);
                    var textureSet = GlassKeywords.Any(k => lower.Contains(k)) ? null : TextureSetMatcher.FindSet(name, textures);
                    // Matériau sans texture partagé par plusieurs meubles (ex. « props ») : un matériau par fichier,
                    // pour que chaque meuble garde sa propre couleur.
                    string safe = Regex.Replace(textureSet != null && textureSet.Count == 0 ? $"{name}_{file}" : name, "[^A-Za-z0-9_-]", "_");
                    var mat = UrpMaterialFactory.GetOrCreate($"{SgPaths.HospitalMaterials}/{safe}.mat", UrpMaterialFactory.LitShader);
                    if (GlassKeywords.Any(k => lower.Contains(k)))
                    {
                        UrpMaterialFactory.ConfigureGlass(mat);
                        glass++;
                    }
                    else
                    {
                        var set = textureSet;
                        if (set.Count > 0) UrpMaterialFactory.ApplyPbr(mat, set, SgPaths.HospitalPacked);
                        else
                        {
                            mat.SetColor("_BaseColor", FallbackColor(lower + " " + System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant()));
                            mat.SetFloat("_Smoothness", 0.3f);
                            untextured++;
                            report.Warn($"Matériau « {name} » ({System.IO.Path.GetFileName(path)}) : aucune texture correspondante, couleur unie appliquée.");
                        }
                    }
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), mat);
                    materials++;
                }
                importer.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
            report.Info($"{models.Count} FBX, {materials} matériau(x) remappé(s), {glass} vitre(s) translucide(s), {untextured} sans texture.");
        }

        /// <summary>
        /// Les exports Blender sont normalement en mètres. Si les murs mesurent plus de 30 m (export en cm),
        /// l'échelle globale passe à 0,01 ; s'ils mesurent moins de 30 cm, à 100.
        /// </summary>
        private static float DetectScale(List<string> models, SetupReport report)
        {
            var wall = models.FirstOrDefault(p => p.ToLowerInvariant().Contains("wall")) ?? models[0];
            var importer = (ModelImporter)AssetImporter.GetAtPath(wall);
            importer.globalScale = 1f;
            importer.SaveAndReimport();
            var bounds = HospitalLayoutBuilder.MeasurePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(wall));
            float height = bounds.size.y;
            float scale = height > 30f ? 0.01f : height < 0.3f && height > 0f ? 100f : 1f;
            report.Info($"Échelle : {System.IO.Path.GetFileName(wall)} mesure {height:0.00} m → globalScale = {scale}.");
            return scale;
        }

        /// <summary>Couleur réaliste d'un meuble sans texture, d'après le nom du matériau et du fichier.</summary>
        private static Color FallbackColor(string lowerName)
        {
            bool Has(params string[] keys) => keys.Any(lowerName.Contains);
            if (Has("curtain", "rideau")) return new Color(0.42f, 0.6f, 0.78f);
            if (Has("wheelchair", "fauteuil")) return new Color(0.22f, 0.24f, 0.28f);
            if (Has("chair", "seat", "bench", "sofa", "chaise")) return new Color(0.16f, 0.42f, 0.6f);
            if (Has("mattress", "pillow", "sheet", "blanket", "matelas")) return new Color(0.86f, 0.91f, 0.95f);
            if (Has("cabinet", "drawer", "locker", "shelf", "wardrobe", "table", "desk", "door", "wood", "armoire")) return new Color(0.74f, 0.6f, 0.45f);
            if (Has("plant", "leaf", "pot")) return new Color(0.25f, 0.5f, 0.28f);
            if (Has("monitor", "screen", "tv", "computer", "ecran")) return new Color(0.12f, 0.13f, 0.15f);
            if (Has("bin", "trash", "poubelle")) return new Color(0.2f, 0.45f, 0.3f);
            if (Has("bed")) return new Color(0.78f, 0.8f, 0.84f);
            if (Has("radiator", "sink", "lavabo", "toilet")) return new Color(0.94f, 0.94f, 0.95f);
            if (Has("metal", "steel", "drip", "stand", "pole", "rail", "frame")) return new Color(0.68f, 0.7f, 0.74f);
            if (Has("floor", "sol")) return new Color(0.55f, 0.57f, 0.6f);
            if (Has("props")) return new Color(0.6f, 0.68f, 0.76f);
            return new Color(0.9f, 0.9f, 0.88f);
        }
    }
}
