using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace SafeGestures.Editor
{
    public enum MapKind { BaseColor, Normal, Roughness, Metallic, Occlusion, Emission, Height, Opacity, Unknown }

    /// <summary>
    /// Associe des textures PBR à un matériau par le nom : « Wall_BaseColor.png », « wall-normal.png »… → matériau « Wall ».
    /// Les modèles Blender du pack hôpital ont des matériaux nommés mais aucune texture appliquée : c'est cette
    /// correspondance qui choisit les textures à assigner.
    /// </summary>
    public static class TextureSetMatcher
    {
        private static readonly (MapKind kind, string[] suffixes)[] Suffixes =
        {
            (MapKind.BaseColor, new[] { "basecolor", "base_color", "albedo", "diffuse", "diff", "color", "col" }),
            (MapKind.Normal, new[] { "normal_opengl", "normalgl", "normal", "nrm", "nor" }),
            (MapKind.Roughness, new[] { "roughness", "rough", "rgh" }),
            (MapKind.Metallic, new[] { "metallic", "metalness", "metal" }),
            (MapKind.Occlusion, new[] { "ambientocclusion", "ambient_occlusion", "occlusion", "ao" }),
            (MapKind.Emission, new[] { "emissive", "emission" }),
            (MapKind.Height, new[] { "displacement", "height", "disp" }),
            (MapKind.Opacity, new[] { "opacity", "alpha" })
        };

        private static readonly HashSet<string> Noise = new HashSet<string> { "mat", "material", "mtl", "tex", "texture", "png", "jpg", "4k", "2k", "1k", "8k" };

        public static List<string> Tokenize(string name) =>
            Regex.Split(name.ToLowerInvariant(), "[^a-z0-9]+")
                .Where(t => t.Length > 0 && !Noise.Contains(t) && !Regex.IsMatch(t, "^[0-9]+$"))
                .ToList();

        /// <summary>Type de carte et « tronc » commun (nom sans suffixe de carte) d'un fichier de texture.</summary>
        public static (MapKind kind, string stem) Classify(string textureFileName)
        {
            string lower = Path.GetFileNameWithoutExtension(textureFileName).ToLowerInvariant();
            string compact = Regex.Replace(lower, "[^a-z0-9]+", "_").Trim('_');
            foreach (var (kind, suffixes) in Suffixes)
            {
                foreach (var suffix in suffixes)
                {
                    string s = suffix.Replace("_", "");
                    string flat = compact.Replace("_", "");
                    if (!flat.EndsWith(s)) continue;
                    // Retire le suffixe en conservant les séparateurs du tronc.
                    int cut = compact.Length;
                    int matched = 0;
                    while (cut > 0 && matched < s.Length)
                    {
                        cut--;
                        if (compact[cut] != '_') matched++;
                    }
                    return (kind, compact.Substring(0, cut).Trim('_'));
                }
            }
            return (MapKind.Unknown, compact);
        }

        /// <summary>Meilleur jeu de textures pour un matériau (score de recouvrement des mots du nom ≥ 0,5).</summary>
        public static Dictionary<MapKind, string> FindSet(string materialName, IEnumerable<string> texturePaths)
        {
            var materialTokens = Tokenize(materialName);
            var result = new Dictionary<MapKind, string>();
            if (materialTokens.Count == 0) return result;

            var groups = new Dictionary<string, Dictionary<MapKind, string>>();
            foreach (var path in texturePaths)
            {
                var (kind, stem) = Classify(path);
                if (kind == MapKind.Unknown) continue;
                if (!groups.TryGetValue(stem, out var set)) groups[stem] = set = new Dictionary<MapKind, string>();
                if (!set.ContainsKey(kind)) set[kind] = path;
            }

            float bestScore = 0f;
            foreach (var kv in groups)
            {
                var stemTokens = Tokenize(kv.Key);
                if (stemTokens.Count == 0) continue;
                int common = stemTokens.Count(t => materialTokens.Contains(t));
                float score = (float)common / System.Math.Max(stemTokens.Count, materialTokens.Count);
                if (string.Join("", stemTokens) == string.Join("", materialTokens)) score = 1f;
                if (score > bestScore)
                {
                    bestScore = score;
                    result = kv.Value;
                }
            }
            return bestScore >= 0.5f ? result : new Dictionary<MapKind, string>();
        }
    }
}
