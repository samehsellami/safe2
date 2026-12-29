using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace SafeGestures.Editor
{
    /// <summary>
    /// Génère les voix off françaises (WAV 22 kHz mono) listées dans StreamingAssets/Audio/audio_manifest.json avec la
    /// synthèse vocale locale de Windows. Lancé automatiquement à la fin de l'étape 3 et depuis l'assistant (bouton 5).
    /// Les fichiers existants sont conservés : supprimez un WAV pour le régénérer.
    /// </summary>
    public static class VoiceOverGenerator
    {
        private const string Script = @"
param([string]$Manifest)
Add-Type -AssemblyName System.Speech
$m = Get-Content $Manifest -Raw -Encoding UTF8 | ConvertFrom-Json
$s = New-Object System.Speech.Synthesis.SpeechSynthesizer
$fr = @($s.GetInstalledVoices() | Where-Object { $_.Enabled -and $_.VoiceInfo.Culture.Name -like 'fr-*' } | ForEach-Object { $_.VoiceInfo.Name })
if ($fr.Count -eq 0) { Write-Output 'NOVOICE'; exit 2 }
$second = $fr[[Math]::Min(1, $fr.Count - 1)]
$voices = @{ narrateur = $fr[0]; temoin = $fr[0]; victime = $second; regulateur = $second; secouriste = $second }
$fmt = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(22050, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
$dir = Split-Path $Manifest
$n = 0
foreach ($e in $m.entries) {
  $out = Join-Path $dir ($e.id + '.wav')
  if (Test-Path $out) { continue }
  $v = $voices[$e.speaker]; if (-not $v) { $v = $fr[0] }
  $s.SelectVoice($v); $s.SetOutputToWaveFile($out, $fmt); $s.Speak($e.text); $s.SetOutputToNull(); $n++
}
$s.Dispose()
Write-Output ('GENERATED ' + $n)
";

        [MenuItem("SafeGestures/5. Générer les voix off (Windows)", priority = 50)]
        public static void GenerateMenu()
        {
            var report = Generate();
            var text = new StringBuilder();
            foreach (var (_, line) in report.Lines) text.AppendLine(line.TrimStart('#', ' '));
            EditorUtility.DisplayDialog("SafeGestures — voix off", text.ToString(), "OK");
        }

        public static SetupReport Generate()
        {
            var report = new SetupReport();
            report.Section("Voix off");
            if (Application.platform != RuntimePlatform.WindowsEditor)
            {
                report.Warn("Génération possible uniquement sous Windows (synthèse vocale System.Speech).");
                return report;
            }

            string manifest = Path.Combine(Application.streamingAssetsPath, "Audio", "audio_manifest.json");
            if (!File.Exists(manifest))
            {
                report.Error("audio_manifest.json introuvable dans StreamingAssets/Audio.");
                return report;
            }

            string scriptPath = Path.Combine(SgPaths.ProjectRoot, "Temp", "sg_voiceover.ps1");
            Directory.CreateDirectory(Path.GetDirectoryName(scriptPath) ?? ".");
            File.WriteAllText(scriptPath, Script, new UTF8Encoding(true));

            var info = new ProcessStartInfo("powershell.exe",
                $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{scriptPath}\" -Manifest \"{manifest}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            try
            {
                EditorUtility.DisplayProgressBar("SafeGestures", "Génération des voix off françaises…", 0.5f);
                using (var process = Process.Start(info))
                {
                    string output = process.StandardOutput.ReadToEnd();
                    string error = process.StandardError.ReadToEnd();
                    if (!process.WaitForExit(600000))
                    {
                        process.Kill();
                        report.Error("Génération interrompue (délai dépassé).");
                    }
                    else if (output.Contains("NOVOICE"))
                    {
                        report.Warn("Aucune voix française Windows installée : Paramètres > Heure et langue > Voix > Ajouter des voix (Français). " +
                                    "En attendant, le simulateur lit les consignes avec la voix Windows par défaut.");
                    }
                    else if (process.ExitCode != 0)
                    {
                        report.Error("PowerShell a échoué : " + error.Trim());
                    }
                    else
                    {
                        report.Info(output.Trim().Replace("GENERATED", "Voix off générées :") + " fichier(s) dans StreamingAssets/Audio.");
                    }
                }
            }
            catch (Exception ex)
            {
                report.Error("Lancement de PowerShell impossible : " + ex.Message);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.Refresh();
            }
            return report;
        }
    }
}
