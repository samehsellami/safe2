using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Pipeline Mixamo : FBX « With Skin » (personnages) en Rig Humanoid, Avatar créé depuis le modèle ;
    /// FBX « Without Skin » (animations) en Humanoid, Avatar copié depuis la victime (retargeting), racine figée.
    /// </summary>
    public static class MixamoImportPipeline
    {
        public sealed class Inventory
        {
            public readonly List<string> Characters = new List<string>();
            public readonly List<string> Animations = new List<string>();
        }

        public sealed class Result
        {
            public readonly Dictionary<string, Avatar> Avatars = new Dictionary<string, Avatar>();
            public Dictionary<ClipSlot, string> ClipFiles = new Dictionary<ClipSlot, string>();
            public readonly Dictionary<ClipSlot, AnimationClip> Clips = new Dictionary<ClipSlot, AnimationClip>();
        }

        /// <summary>Un FBX est un personnage s'il contient un SkinnedMeshRenderer avec un maillage.</summary>
        public static Inventory Classify(SetupReport report)
        {
            var inv = new Inventory();
            foreach (var path in AssetDatabase.FindAssets("t:Model", new[] { SgPaths.Mixamo }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                bool skinned = go != null && go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s => s.sharedMesh != null && s.sharedMesh.vertexCount > 0);
                (skinned ? inv.Characters : inv.Animations).Add(path);
            }
            report.Info($"Mixamo : {inv.Characters.Count} personnage(s) « With Skin », {inv.Animations.Count} animation(s) « Without Skin ».");
            return inv;
        }

        /// <summary>Propose une attribution des rôles par mots-clés du nom de fichier, sinon dans l'ordre.</summary>
        public static void SuggestRoles(Inventory inv, SetupSettings settings)
        {
            // Les fichiers nommés comme une animation (idle, coughing…) sont des animations téléchargées « With Skin » :
            // ils ne servent de personnage qu'en dernier recours.
            var remaining = inv.Characters.OrderBy(p => LooksLikeAnimation(p) ? 1 : 0).ToList();
            string Pick(string current, params string[] keywords)
            {
                bool currentOk = !string.IsNullOrEmpty(current) && inv.Characters.Contains(current) &&
                                 (!LooksLikeAnimation(current) || inv.Characters.All(LooksLikeAnimation));
                if (currentOk) { remaining.Remove(current); return current; }
                var match = remaining.FirstOrDefault(p => keywords.Any(k => Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Contains(k)));
                if (match != null) { remaining.Remove(match); return match; }
                return null;
            }

            settings.victimModel = Pick(settings.victimModel, "victim", "victime", "patient");
            settings.witnessModel = Pick(settings.witnessModel, "witness", "temoin");
            settings.trainerModel = Pick(settings.trainerModel, "trainer", "formateur", "doctor", "nurse", "medic");
            settings.mannequinModel = Pick(settings.mannequinModel, "mannequin", "ybot", "xbot", "dummy");

            string Next() => remaining.Count > 0 ? remaining.Shift() : inv.Characters.FirstOrDefault();
            if (settings.victimModel == null) settings.victimModel = Next();
            if (settings.witnessModel == null) settings.witnessModel = Next();
            if (settings.trainerModel == null) settings.trainerModel = Next();
            if (settings.mannequinModel == null) settings.mannequinModel = Next();
            settings.Save();
        }

        /// <summary>Vrai si le nom du fichier correspond à une animation du catalogue (idle, cough, talking…).</summary>
        public static bool LooksLikeAnimation(string path)
        {
            string n = MixamoClipCatalog.Normalize(path);
            return MixamoClipCatalog.AllKeywords.Any(k => n.Contains(k));
        }

        public static Result Run(Inventory inv, SetupSettings settings, SetupReport report)
        {
            report.Section("Mixamo : rigs Humanoid, avatars, retargeting");
            var result = new Result();
            if (inv.Characters.Count == 0)
            {
                report.Error("Aucun FBX Mixamo « With Skin » : les personnages sont indispensables.");
                return result;
            }

            var roles = new[] { settings.victimModel, settings.witnessModel, settings.trainerModel, settings.mannequinModel };
            if (roles.Distinct().Count() < roles.Length) report.Warn("Plusieurs rôles partagent le même personnage Mixamo : téléchargez-en d'autres pour les distinguer visuellement.");

            foreach (var path in roles.Where(p => !string.IsNullOrEmpty(p)).Distinct())
            {
                var avatar = ConfigureCharacter(path, report);
                if (avatar != null) result.Avatars[path] = avatar;
            }

            // Un personnage dont l'avatar Humanoid échoue est remplacé par un autre personnage valide (le scénario reste jouable).
            string Valid(string current, string role)
            {
                if (current != null && result.Avatars.ContainsKey(current)) return current;
                var other = result.Avatars.Keys.OrderBy(p => LooksLikeAnimation(p) ? 1 : 0).FirstOrDefault();
                if (other == null) return current;
                report.Warn($"{role} : {System.IO.Path.GetFileName(current)} inutilisable (squelette non reconnu), {System.IO.Path.GetFileName(other)} est utilisé à la place. " +
                            "Retéléchargez ce personnage sur Mixamo (FBX for Unity, T-pose) pour le récupérer.");
                return other;
            }
            settings.victimModel = Valid(settings.victimModel, "Victime");
            settings.witnessModel = Valid(settings.witnessModel, "Témoin");
            settings.trainerModel = Valid(settings.trainerModel, "Formateur");
            settings.mannequinModel = Valid(settings.mannequinModel, "Mannequin");
            settings.Save();
            roles = new[] { settings.victimModel, settings.witnessModel, settings.trainerModel, settings.mannequinModel };

            if (!result.Avatars.TryGetValue(settings.victimModel ?? string.Empty, out var reference))
            {
                report.Error("Aucun personnage avec un avatar Humanoid valide : retargeting impossible.");
                return result;
            }

            // Sources d'animation : FBX sans peau + personnages non attribués à un rôle.
            var sources = inv.Animations.Concat(inv.Characters.Where(c => !roles.Contains(c) || LooksLikeAnimation(c))).ToList();
            if (roles.All(r => r != null && LooksLikeAnimation(r)))
                report.Warn("Aucun vrai personnage trouvé : les animations téléchargées « With Skin » (Y Bot) servent de personnages. " +
                            "Téléchargez 4 personnages (onglet Characters) nommés victime.fbx, temoin.fbx, formateur.fbx, mannequin.fbx.");
            result.ClipFiles = MixamoClipCatalog.Resolve(sources, report);

            var loopByFile = new Dictionary<string, bool>();
            foreach (var kv in result.ClipFiles)
            {
                bool loop = MixamoClipCatalog.Get(kv.Key).Loop;
                loopByFile[kv.Value] = loopByFile.TryGetValue(kv.Value, out var l) ? l || loop : loop;
            }
            foreach (var kv in loopByFile) ConfigureAnimation(kv.Key, reference, kv.Value, report);

            foreach (var kv in result.ClipFiles)
            {
                var clip = LoadClip(kv.Value);
                if (clip != null) result.Clips[kv.Key] = clip;
                else report.Error($"{kv.Key} : aucun clip dans {kv.Value}.");
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        public static Avatar ConfigureCharacter(string path, SetupReport report)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.importAnimation = false;
            importer.SaveAndReimport();

            string textureDir = $"{SgPaths.MixamoTextures}/{Path.GetFileNameWithoutExtension(path)}";
            SgPaths.EnsureFolder(textureDir);
            if (importer.ExtractTextures(textureDir)) AssetDatabase.Refresh();
            importer.SaveAndReimport();
            RemapCharacterMaterials(path, importer, textureDir, report);

            var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                // Seconde tentative : on efface un mapping d'os resté d'un import précédent et on laisse Unity le recalculer.
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.SaveAndReimport();
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.humanDescription = new HumanDescription();
                importer.autoGenerateAvatarMappingIfUnspecified = true;
                importer.SaveAndReimport();
                avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            }
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                report.Warn($"{Path.GetFileName(path)} : Avatar Humanoid invalide (vérifiez le mapping dans Rig > Configure).");
                return null;
            }
            report.Info($"{Path.GetFileName(path)} : Rig Humanoid, Avatar « {avatar.name} » valide.");
            return avatar;
        }

        /// <summary>
        /// Les matériaux intégrés aux FBX Mixamo restent souvent gris en URP : on crée des matériaux URP Lit avec les
        /// textures extraites (couleur, normale, transparence des cheveux) et on les substitue aux matériaux intégrés.
        /// </summary>
        private static void RemapCharacterMaterials(string path, ModelImporter importer, string textureDir, SetupReport report)
        {
            var textures = AssetDatabase.FindAssets("t:Texture2D", new[] { textureDir }).Select(AssetDatabase.GUIDToAssetPath).ToList();
            var embedded = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().ToList();
            var names = embedded.Select(m => m.name)
                .Concat(importer.GetExternalObjectMap().Keys.Where(k => k.type == typeof(Material)).Select(k => k.name))
                .Distinct().ToList();
            if (names.Count == 0) return;

            var colorMaps = textures.Where(t => { var k = TextureSetMatcher.Classify(Path.GetFileName(t)).kind; return k == MapKind.BaseColor || k == MapKind.Unknown; }).ToList();
            var normalMaps = textures.Where(t => TextureSetMatcher.Classify(Path.GetFileName(t)).kind == MapKind.Normal).ToList();
            string model = Path.GetFileNameWithoutExtension(path);
            int textured = 0;
            foreach (var name in names)
            {
                string safe = System.Text.RegularExpressions.Regex.Replace(name, "[^A-Za-z0-9_-]", "_");
                var mat = UrpMaterialFactory.GetOrCreate($"{textureDir}/M_{model}_{safe}.mat", UrpMaterialFactory.LitShader);
                var source = embedded.FirstOrDefault(m => m.name == name);
                var set = TextureSetMatcher.FindSet(name, textures);
                string baseMap = set.TryGetValue(MapKind.BaseColor, out var b) ? b : BestMatch(name, colorMaps);
                string normal = set.TryGetValue(MapKind.Normal, out var n) ? n : BestMatch(name, normalMaps);
                if (baseMap != null)
                {
                    mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(baseMap));
                    mat.SetColor("_BaseColor", Color.white);
                    textured++;
                }
                else if (source != null)
                {
                    var c = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
                    mat.SetColor("_BaseColor", c);
                }
                if (normal != null)
                {
                    UrpMaterialFactory.ConfigureTextureImporter(normal, MapKind.Normal);
                    mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
                    mat.EnableKeyword("_NORMALMAP");
                }
                mat.SetFloat("_Smoothness", 0.25f);
                string lower = name.ToLowerInvariant();
                if (lower.Contains("hair") || lower.Contains("lash") || lower.Contains("brow"))
                {
                    // Cheveux / cils : découpe alpha et double face.
                    mat.SetFloat("_AlphaClip", 1f);
                    mat.SetFloat("_Cutoff", 0.4f);
                    mat.EnableKeyword("_ALPHATEST_ON");
                    mat.SetFloat("_Cull", 0f);
                }
                EditorUtility.SetDirty(mat);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), mat);
            }
            importer.SaveAndReimport();
            report.Info($"{Path.GetFileName(path)} : {names.Count} matériau(x) URP, {textured} texturé(s).");
            if (textured == 0) report.Warn($"{Path.GetFileName(path)} : aucune texture trouvée dans le FBX (téléchargez-le en « FBX for Unity » pour avoir les couleurs).");
        }

        /// <summary>Texture dont le nom partage le plus long préfixe avec le matériau (Mixamo : « Ch09_Body » ↔ « Ch09_1001_Diffuse »).</summary>
        private static string BestMatch(string materialName, List<string> candidates)
        {
            if (candidates.Count == 0) return null;
            if (candidates.Count == 1) return candidates[0];
            string m = MixamoClipCatalog.Normalize(materialName);
            int Score(string t)
            {
                string n = MixamoClipCatalog.Normalize(t);
                if (n.Contains(m) || m.Contains(n)) return 1000;
                int i = 0;
                while (i < m.Length && i < n.Length && m[i] == n[i]) i++;
                return i;
            }
            var best = candidates.OrderByDescending(Score).First();
            return Score(best) >= 3 ? best : null;
        }

        public static void ConfigureAnimation(string path, Avatar source, bool loop, SetupReport report)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = source;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            ApplyClipSettings(importer, path, loop);
            importer.SaveAndReimport();

            var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if (avatar != null && avatar.isValid) return;

            // Squelette différent de la victime : avatar propre au fichier, le retargeting Humanoid reste assuré.
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.sourceAvatar = null;
            ApplyClipSettings(importer, path, loop);
            importer.SaveAndReimport();
            report.Warn($"{Path.GetFileName(path)} : avatar copié invalide, avatar créé depuis le fichier.");
        }

        private static void ApplyClipSettings(ModelImporter importer, string path, bool loop)
        {
            var clips = importer.defaultClipAnimations;
            string name = Path.GetFileNameWithoutExtension(path);
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i].name = clips.Length == 1 ? name : $"{name}_{i}";
                clips[i].loopTime = loop;
                clips[i].loopPose = loop;
                // Animations jouées sur place : rotation et position de la racine figées (pas de dérive du personnage).
                clips[i].lockRootRotation = true;
                clips[i].keepOriginalOrientation = true;
                clips[i].lockRootHeightY = true;
                clips[i].keepOriginalPositionY = true;
                clips[i].lockRootPositionXZ = true;
                clips[i].keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
        }

        public static AnimationClip LoadClip(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));

        private static string Shift(this List<string> list)
        {
            var first = list[0];
            list.RemoveAt(0);
            return first;
        }
    }
}
