using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Étape 1 et 2 de l'installation : vérifie le dossier source (HospitalAssets, FBX Mixamo, main CGTrader)
    /// puis copie/extrait les fichiers utiles vers Assets/ThirdParty/ et journalise chaque import (IMPORT_LOG.md).
    /// Variante UE5 (.TGA) et fichiers .blend volontairement ignorés : seuls les FBX et textures PNG sont importés.
    /// </summary>
    public static class AssetSourceLocator
    {
        private static readonly string[] TextureExtensions = { ".png", ".jpg", ".jpeg" };
        private static readonly string[] HandModelExtensions = { ".fbx", ".obj" };

        public sealed class SourceInventory
        {
            public string Root;
            public string HospitalFbxZip;
            public string HospitalTexturesZip;
            public string HospitalFbxDirectory;
            public string HospitalTexturesDirectory;
            public string MixamoDirectory;
            public readonly List<string> MixamoFiles = new List<string>();
            public string HandDirectory;
            public string HandZip;
            public readonly List<string> HandModelFiles = new List<string>();
            public readonly List<string> HandTextureFiles = new List<string>();

            public bool HasHospital => HospitalFbxZip != null || HospitalFbxDirectory != null;
            public bool HasHospitalTextures => HospitalTexturesZip != null || HospitalTexturesDirectory != null;
            public bool HasMixamo => MixamoFiles.Count > 0;
            public bool HasHand => HandModelFiles.Count > 0 || HandZip != null;
        }

        public static SourceInventory Scan(string root, string handRoot, SetupReport report)
        {
            report.Section("Vérification du dossier source");
            var inv = new SourceInventory { Root = root };
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            {
                report.Error($"Dossier source introuvable : {root}");
                return inv;
            }

            var zips = Directory.GetFiles(root, "*.zip", SearchOption.AllDirectories);
            inv.HospitalFbxZip = zips.FirstOrDefault(z => Name(z).Contains("fbx_models") || (Name(z).Contains("fbx") && Name(z).Contains("texture") == false && Name(z).Contains("hand") == false));
            inv.HospitalTexturesZip = zips.FirstOrDefault(z => Name(z).Contains("blend_file") || Name(z).Contains("textures"));
            inv.HandZip = zips.FirstOrDefault(z => Name(z).Contains("hand") || Name(z).Contains("main"));

            var dirs = Directory.GetDirectories(root, "*", SearchOption.AllDirectories);

            // Pack hôpital déjà extrait : dossier dont le nom contient « hospital » / « hopital » (ex. low-poly-hospital-free\fbx).
            string hospitalRoot = dirs.FirstOrDefault(d => Name(d).Contains("hospital") || Name(d).Contains("hopital"));
            inv.HospitalFbxDirectory = dirs.FirstOrDefault(d => Name(d).Contains("fbx_models"))
                                       ?? (hospitalRoot == null ? null
                                           : new[] { hospitalRoot }.Concat(dirs.Where(d => IsUnder(d, hospitalRoot)))
                                               .FirstOrDefault(d => Directory.GetFiles(d, "*.fbx").Length > 0));
            inv.HospitalTexturesDirectory = dirs.FirstOrDefault(d => Name(d).Contains("blend_file"))
                                            ?? (hospitalRoot != null && Directory.GetFiles(hospitalRoot, "*.png", SearchOption.AllDirectories).Length > 0 ? hospitalRoot : null);

            // Mixamo : dossier « FBX » à la racine, sinon un dossier fbx / mixamo qui n'appartient ni à l'hôpital ni à la main.
            string fbxDir = Path.Combine(root, "FBX");
            inv.MixamoDirectory = Directory.Exists(fbxDir) && !IsUnder(fbxDir, hospitalRoot)
                ? fbxDir
                : dirs.FirstOrDefault(d => (Name(d) == "fbx" || Name(d).Contains("mixamo"))
                                           && !IsUnder(d, hospitalRoot) && !Name(d).Contains("hand"));
            if (inv.MixamoDirectory != null)
                inv.MixamoFiles.AddRange(Directory.GetFiles(inv.MixamoDirectory, "*.fbx", SearchOption.AllDirectories));

            // Dossier de la main indiqué explicitement (ex. ...\Nouveau dossier (36)\hand), sinon recherché dans le dossier source.
            inv.HandDirectory = !string.IsNullOrWhiteSpace(handRoot) && Directory.Exists(handRoot) ? handRoot : dirs.FirstOrDefault(d => (Name(d).Contains("hand") || Name(d) == "main" || Name(d).StartsWith("main_"))
                                                         && !IsUnder(d, inv.MixamoDirectory) && !Name(d).Contains("fbx_models"));
            if (inv.HandDirectory != null)
            {
                inv.HandZip = null;
                foreach (var f in Directory.GetFiles(inv.HandDirectory, "*.*", SearchOption.AllDirectories))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (HandModelExtensions.Contains(ext)) inv.HandModelFiles.Add(f);
                    else if (TextureExtensions.Contains(ext)) inv.HandTextureFiles.Add(f);
                }
            }

            Log(report, inv.HasHospital, "HospitalAssets — FBX", inv.HospitalFbxZip ?? inv.HospitalFbxDirectory, "ni FBX_models_no_textures.zip, ni dossier « *hospital* » contenant des .fbx.");
            Log(report, inv.HasHospitalTextures, "HospitalAssets — textures PBR", inv.HospitalTexturesZip ?? inv.HospitalTexturesDirectory, "ni blend_file+textures.zip, ni .png dans le dossier hôpital.");
            Log(report, inv.HasMixamo, $"Mixamo — {inv.MixamoFiles.Count} FBX", inv.MixamoDirectory, "aucun dossier Mixamo (FBX ou *mixamo*) en dehors du pack hôpital.");
            Log(report, inv.HasHand, $"Main CGTrader — {inv.HandModelFiles.Count} modèle(s)", inv.HandDirectory ?? inv.HandZip, "dossier « hand » introuvable.");
            return inv;
        }

        public static void CopyToProject(SourceInventory inv, SetupReport report)
        {
            report.Section("Copie vers Assets/ThirdParty");
            var log = new StringBuilder();
            log.AppendLine("# Journal d'import des assets tiers").AppendLine()
               .AppendLine($"Date : {DateTime.Now:yyyy-MM-dd HH:mm}  ").AppendLine($"Source : `{inv.Root}`").AppendLine()
               .AppendLine("| Source | Destination | Taille |").AppendLine("|---|---|---|");

            int count = 0;
            if (inv.HospitalFbxZip != null) count += ExtractFiltered(inv.HospitalFbxZip, SgPaths.HospitalFbx, new[] { ".fbx" }, log);
            else if (inv.HospitalFbxDirectory != null) count += CopyFiltered(inv.HospitalFbxDirectory, SgPaths.HospitalFbx, new[] { ".fbx" }, false, log);

            if (inv.HospitalTexturesZip != null) count += ExtractFiltered(inv.HospitalTexturesZip, SgPaths.HospitalTextures, TextureExtensions, log);
            else if (inv.HospitalTexturesDirectory != null) count += CopyFiltered(inv.HospitalTexturesDirectory, SgPaths.HospitalTextures, TextureExtensions, false, log);

            if (inv.MixamoDirectory != null) count += CopyFiltered(inv.MixamoDirectory, SgPaths.Mixamo, new[] { ".fbx" }, true, log);

            var handExt = HandModelExtensions.Concat(TextureExtensions).ToArray();
            if (inv.HandDirectory != null) count += CopyFiltered(inv.HandDirectory, SgPaths.Hand, handExt, true, log);
            else if (inv.HandZip != null) count += ExtractFiltered(inv.HandZip, SgPaths.Hand, handExt, log);

            SgPaths.EnsureFolder(SgPaths.ThirdParty);
            File.WriteAllText(SgPaths.ToFull(SgPaths.ThirdParty + "/IMPORT_LOG.md"), log.ToString(), new UTF8Encoding(false));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            report.Info($"{count} fichier(s) copié(s) ou extrait(s). Détail : Assets/ThirdParty/IMPORT_LOG.md");
        }

        private static int ExtractFiltered(string zipPath, string destAssetFolder, string[] extensions, StringBuilder log)
        {
            string dest = SgPaths.ToFull(destAssetFolder);
            Directory.CreateDirectory(dest);
            int n = 0;
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in archive.Entries)
                {
                    string ext = Path.GetExtension(entry.Name).ToLowerInvariant();
                    if (string.IsNullOrEmpty(entry.Name) || !extensions.Contains(ext) || entry.FullName.Contains("__MACOSX")) continue;
                    string fileName = UniqueName(entry.FullName, entry.Name, used);
                    string target = Path.Combine(dest, fileName);
                    if (File.Exists(target) && new FileInfo(target).Length == entry.Length) continue;
                    entry.ExtractToFile(target, true);
                    log.AppendLine($"| `{Path.GetFileName(zipPath)}!{entry.FullName}` | `{destAssetFolder}/{fileName}` | {entry.Length / 1024} Ko |");
                    n++;
                }
            }
            return n;
        }

        private static int CopyFiltered(string sourceDir, string destAssetFolder, string[] extensions, bool keepStructure, StringBuilder log)
        {
            string dest = SgPaths.ToFull(destAssetFolder);
            int n = 0;
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in Directory.GetFiles(sourceDir, "*.*", SearchOption.AllDirectories))
            {
                if (!extensions.Contains(Path.GetExtension(file).ToLowerInvariant())) continue;
                string relative = file.Substring(sourceDir.Length).TrimStart('\\', '/');
                string targetRel = keepStructure ? relative : UniqueName(relative, Path.GetFileName(file), used);
                string target = Path.Combine(dest, targetRel);
                Directory.CreateDirectory(Path.GetDirectoryName(target) ?? dest);
                long size = new FileInfo(file).Length;
                if (File.Exists(target) && new FileInfo(target).Length == size) continue;
                File.Copy(file, target, true);
                log.AppendLine($"| `{file}` | `{destAssetFolder}/{targetRel.Replace('\\', '/')}` | {size / 1024} Ko |");
                n++;
            }
            return n;
        }

        /// <summary>Aplatit l'arborescence en évitant les collisions (préfixe du dossier parent si nécessaire).</summary>
        private static string UniqueName(string fullName, string name, HashSet<string> used)
        {
            if (used.Add(name)) return name;
            string parent = Path.GetFileName(Path.GetDirectoryName(fullName) ?? string.Empty);
            string candidate = $"{parent}_{name}";
            int i = 2;
            while (!used.Add(candidate)) candidate = $"{parent}_{i++}_{name}";
            return candidate;
        }

        private static string Name(string path) => Path.GetFileNameWithoutExtension(path.TrimEnd('\\', '/')).ToLowerInvariant();

        private static bool IsUnder(string path, string parent) =>
            parent != null && Path.GetFullPath(path).StartsWith(Path.GetFullPath(parent), StringComparison.OrdinalIgnoreCase);

        private static void Log(SetupReport report, bool ok, string what, string where, string missing)
        {
            if (ok) report.Info($"{what} : `{where}`");
            else report.Error($"{what} : {missing}");
        }
    }
}
