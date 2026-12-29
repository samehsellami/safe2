using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace SafeGestures.Editor
{
    /// <summary>Journal d'une étape d'installation, affiché dans l'assistant et écrit dans Logs/SafeGesturesSetup.md.</summary>
    public sealed class SetupReport
    {
        public enum Level { Info, Warning, Error }

        private readonly List<(Level level, string text)> lines = new List<(Level, string)>();

        public IReadOnlyList<(Level level, string text)> Lines => lines;
        public bool HasErrors { get; private set; }

        public void Info(string text) => Add(Level.Info, text);
        public void Warn(string text) => Add(Level.Warning, text);
        public void Error(string text) { HasErrors = true; Add(Level.Error, text); }

        public void Section(string title) => lines.Add((Level.Info, "## " + title));

        private void Add(Level level, string text)
        {
            lines.Add((level, text));
            switch (level)
            {
                case Level.Error: Debug.LogError("[SafeGestures Setup] " + text); break;
                case Level.Warning: Debug.LogWarning("[SafeGestures Setup] " + text); break;
                default: Debug.Log("[SafeGestures Setup] " + text); break;
            }
        }

        public string ToMarkdown()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Rapport d'installation SafeGestures").AppendLine()
              .AppendLine($"Généré le {DateTime.Now:yyyy-MM-dd HH:mm:ss}").AppendLine();
            foreach (var (level, text) in lines)
            {
                if (text.StartsWith("## ")) { sb.AppendLine().AppendLine(text); continue; }
                string tag = level == Level.Error ? "**ERREUR** " : level == Level.Warning ? "*Attention* " : string.Empty;
                sb.Append("- ").Append(tag).AppendLine(text);
            }
            return sb.ToString();
        }

        public string Save()
        {
            string dir = Path.Combine(SgPaths.ProjectRoot, "Logs");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "SafeGesturesSetup.md");
            File.WriteAllText(path, ToMarkdown(), new UTF8Encoding(false));
            return path;
        }
    }
}
