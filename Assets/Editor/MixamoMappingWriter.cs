using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Écrit Assets/Animations/MIXAMO_MAPPING.md : la table réelle « FBX → Avatar → Animator / état → moment du scénario »
    /// issue de l'installation (complète README_MIXAMO.md, qui décrit la table attendue).
    /// </summary>
    public static class MixamoMappingWriter
    {
        private static readonly Dictionary<string, string> ControllerOf = new Dictionary<string, string>
        {
            { "Victim", "VictimeEtouffement" }, { "Witness", "Temoin" }, { "Trainer", "Formateur" }, { "Mannequin", "MannequinEtouffement" }
        };

        public static void Write(SetupSettings settings, MixamoImportPipeline.Result result)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Correspondance Mixamo générée par l'assistant").AppendLine();
            sb.AppendLine("## Personnages (With Skin, Rig Humanoid, Avatar créé depuis le modèle)").AppendLine();
            sb.AppendLine("| Rôle | FBX | Avatar | Animator Controller |").AppendLine("|---|---|---|---|");
            Row(sb, "Victime", settings.victimModel, result, "VictimeEtouffement");
            Row(sb, "Témoin", settings.witnessModel, result, "Temoin");
            Row(sb, "Formateur / équipe de secours", settings.trainerModel, result, "Formateur");
            Row(sb, "Mannequin d'étouffement", settings.mannequinModel, result, "MannequinEtouffement");

            string reference = result.Avatars.TryGetValue(settings.victimModel ?? string.Empty, out var a) ? a.name : "—";
            sb.AppendLine().AppendLine($"## Animations (Without Skin, Humanoid, Avatar copié depuis « {reference} »)").AppendLine();
            sb.AppendLine("| Animator / état | FBX | Clip | Boucle | Moment du scénario |").AppendLine("|---|---|---|---|---|");
            foreach (var spec in MixamoClipCatalog.All)
            {
                string[] parts = spec.Slot.ToString().Split('_');
                string controller = ControllerOf.TryGetValue(parts[0], out var c) ? c : parts[0];
                result.ClipFiles.TryGetValue(spec.Slot, out var file);
                result.Clips.TryGetValue(spec.Slot, out var clip);
                sb.AppendLine($"| {controller}.{parts[1]} | {(file != null ? Path.GetFileName(file) : "**manquant**")} | {(clip ? clip.name : "—")} | {(spec.Loop ? "oui" : "non")} | {spec.Moment} |");
            }
            sb.AppendLine().AppendLine("L'Animator « Apprenant » (main FPS) utilise les clips générés dans Assets/Animations/Apprenant.");

            SgPaths.EnsureFolder(SgPaths.Animations);
            File.WriteAllText(SgPaths.ToFull(SgPaths.Animations + "/MIXAMO_MAPPING.md"), sb.ToString(), new UTF8Encoding(false));
        }

        private static void Row(StringBuilder sb, string role, string path, MixamoImportPipeline.Result result, string controller)
        {
            string avatar = path != null && result.Avatars.TryGetValue(path, out var a) ? a.name : "**invalide**";
            sb.AppendLine($"| {role} | {(path != null ? Path.GetFileName(path) : "**non attribué**")} | {avatar} | {controller} |");
        }
    }
}
