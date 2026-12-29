using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SafeGestures.Editor
{
    /// <summary>Création de matériaux URP (Lit opaque à partir de textures PBR, vitre translucide, Unlit transparent).</summary>
    public static class UrpMaterialFactory
    {
        public const string LitShader = "Universal Render Pipeline/Lit";
        public const string UnlitShader = "Universal Render Pipeline/Unlit";

        public static Material GetOrCreate(string assetPath, string shaderName)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat != null) return mat;
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException($"Shader « {shaderName} » introuvable : le projet utilise-t-il URP ?");
            SgPaths.EnsureFolder(Path.GetDirectoryName(assetPath)?.Replace('\\', '/'));
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
            return mat;
        }

        /// <summary>Configure les textures importées (normal map, linéaires, lisibles pour le packing).</summary>
        public static void ConfigureTextureImporter(string texturePath, MapKind kind)
        {
            if (!(AssetImporter.GetAtPath(texturePath) is TextureImporter importer)) return;
            var wantType = kind == MapKind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool wantSrgb = kind == MapKind.BaseColor || kind == MapKind.Emission || kind == MapKind.Unknown;
            bool wantReadable = kind == MapKind.Roughness || kind == MapKind.Metallic;
            if (importer.textureType == wantType && importer.sRGBTexture == wantSrgb && importer.isReadable == wantReadable) return;
            importer.textureType = wantType;
            importer.sRGBTexture = wantSrgb;
            importer.isReadable = wantReadable;
            importer.SaveAndReimport();
        }

        /// <summary>Applique un jeu PBR sur un matériau URP Lit (rugosité convertie en lissé dans l'alpha de la carte métal).</summary>
        public static void ApplyPbr(Material mat, Dictionary<MapKind, string> set, string packedFolder)
        {
            if (set.TryGetValue(MapKind.BaseColor, out var baseColor))
            {
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(baseColor));
                mat.SetColor("_BaseColor", Color.white);
            }
            if (set.TryGetValue(MapKind.Normal, out var normal))
            {
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
                mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (set.TryGetValue(MapKind.Occlusion, out var ao))
            {
                mat.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ao));
                mat.SetFloat("_OcclusionStrength", 1f);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
            if (set.TryGetValue(MapKind.Emission, out var emission))
            {
                mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(emission));
                mat.SetColor("_EmissionColor", Color.white);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            set.TryGetValue(MapKind.Metallic, out var metallic);
            set.TryGetValue(MapKind.Roughness, out var roughness);
            if (metallic != null || roughness != null)
            {
                string packed = PackMetallicSmoothness(mat.name, metallic, roughness, packedFolder);
                mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(packed));
                mat.SetFloat("_SmoothnessTextureChannel", 0f); // lissé dans l'alpha de la carte métal
                mat.SetFloat("_Smoothness", 1f);
                mat.SetFloat("_Metallic", 1f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                mat.SetFloat("_Smoothness", 0.35f);
                mat.SetFloat("_Metallic", 0f);
            }
            EditorUtility.SetDirty(mat);
        }

        /// <summary>
        /// Vitre translucide (le matériau « Window » du pack n'a pas de texture) : URP Lit en surface Transparent,
        /// mélange alpha, sans écriture de profondeur ni ombre portée, très lisse.
        /// </summary>
        public static void ConfigureGlass(Material mat)
        {
            mat.shader = Shader.Find(LitShader);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetColor("_BaseColor", new Color(0.78f, 0.88f, 0.95f, 0.22f));
            mat.SetFloat("_Smoothness", 0.95f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetShaderPassEnabled("ShadowCaster", false);
            mat.renderQueue = (int)RenderQueue.Transparent;
            ApplyUrpGuiValidation(mat);
            EditorUtility.SetDirty(mat);
        }

        /// <summary>Unlit transparent affichant une RenderTexture (consignes 3D, écran du téléphone).</summary>
        public static Material CreateRenderTextureMaterial(string assetPath, Texture texture)
        {
            var mat = GetOrCreate(assetPath, UnlitShader);
            mat.SetTexture("_BaseMap", texture);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            ApplyUrpGuiValidation(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Couleur unie (matériau sans texture trouvée, accessoires).</summary>
        public static Material Solid(string assetPath, Color color, float smoothness)
        {
            var mat = GetOrCreate(assetPath, LitShader);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Recalcule mots-clés et états de rendu comme l'inspecteur URP (BaseShaderGUI), par réflexion.</summary>
        private static void ApplyUrpGuiValidation(Material mat)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = asm.GetType("UnityEditor.BaseShaderGUI");
                var method = type?.GetMethod("SetupMaterialBlendMode", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                    null, new[] { typeof(Material) }, null);
                if (method == null) continue;
                method.Invoke(null, new object[] { mat });
                return;
            }
        }

        private static string PackMetallicSmoothness(string materialName, string metallicPath, string roughnessPath, string folder)
        {
            SgPaths.EnsureFolder(folder);
            var metal = metallicPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(metallicPath) : null;
            var rough = roughnessPath != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(roughnessPath) : null;
            int w = rough ? rough.width : metal.width;
            int h = rough ? rough.height : metal.height;

            var output = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                    float m = metal ? metal.GetPixelBilinear(u, v).r : 0f;
                    float r = rough ? rough.GetPixelBilinear(u, v).r : 0.65f;
                    pixels[y * w + x] = new Color(m, 0f, 0f, 1f - r);
                }
            }
            output.SetPixels(pixels);
            output.Apply();

            string safe = System.Text.RegularExpressions.Regex.Replace(materialName, "[^A-Za-z0-9_-]", "_");
            string path = $"{folder}/{safe}_MetallicSmoothness.png";
            File.WriteAllBytes(SgPaths.ToFull(path), output.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(output);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.sRGBTexture = false;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.SaveAndReimport();
            }
            return path;
        }
    }
}
