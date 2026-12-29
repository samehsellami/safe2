using System;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace SafeGestures.Voice
{
    /// <summary>
    /// Voix off de secours, 100 % locale : si le fichier WAV d'une consigne est absent, le texte est lu par la synthèse
    /// vocale de Windows (System.Speech, voix française installée) dans un processus PowerShell caché.
    /// Les WAV pré-générés (menu SafeGestures > 5. Générer les voix off) restent préférables : pas de délai de démarrage.
    /// </summary>
    public static class WindowsSpeech
    {
        private static Process current;

        public static bool IsSupported =>
            Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;

        /// <summary>Vrai tant que la phrase précédente est en cours de lecture.</summary>
        public static bool IsSpeaking
        {
            get
            {
                try { return current != null && !current.HasExited; }
                catch (InvalidOperationException) { return false; }
            }
        }

        public static void Speak(string text)
        {
            if (!IsSupported || string.IsNullOrWhiteSpace(text)) return;
            Stop();

            // Texte placé dans une chaîne PowerShell entre apostrophes : on double les apostrophes et on retire guillemets et retours.
            string safe = text.Replace("'", "''").Replace("\"", " ").Replace("\r", " ").Replace("\n", " ")
                .Replace("«", " ").Replace("»", " ");
            string script =
                "Add-Type -AssemblyName System.Speech; " +
                "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer; " +
                "$v = $s.GetInstalledVoices() | Where-Object { $_.Enabled -and $_.VoiceInfo.Culture.Name -like 'fr-*' } | Select-Object -First 1; " +
                "if ($v) { $s.SelectVoice($v.VoiceInfo.Name) }; " +
                "$s.Speak('" + safe + "')";

            var info = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -WindowStyle Hidden -Command \"" + script + "\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false
            };
            try
            {
                current = Process.Start(info);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WindowsSpeech] Synthèse vocale indisponible : " + ex.Message);
            }
        }

        public static void Stop()
        {
            var process = current;
            current = null;
            if (process == null) return;
            try
            {
                if (!process.HasExited) process.Kill();
            }
            catch (InvalidOperationException)
            {
                // Le processus vient de se terminer de lui-même : rien à arrêter.
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                Debug.LogWarning("[WindowsSpeech] Arrêt impossible : " + ex.Message);
            }
            finally
            {
                process.Dispose();
            }
        }
    }
}
