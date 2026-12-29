using System.Collections.Generic;
using System.IO;
using SafeGestures.Voice;
using UnityEngine;

namespace SafeGestures.Core
{
    /// <summary>
    /// Vérification au démarrage (S00_Boot) : données et services référencés, fichiers StreamingAssets,
    /// scènes présentes dans le build. Les voix off manquantes ne sont que des avertissements (sous-titres).
    /// </summary>
    public static class RuntimeAssetVerifier
    {
        [System.Serializable]
        private sealed class AudioManifest
        {
            public List<AudioEntry> entries = new List<AudioEntry>();
        }

        [System.Serializable]
        private sealed class AudioEntry
        {
            public string id;
            public string text;
        }

        public static List<string> Verify(GameManager gm, List<string> warnings)
        {
            var errors = new List<string>();
            if (gm.ScoreConfig == null || gm.ScoreConfig.competencies.Count != 4) errors.Add("SharedScoreConfig absent ou incomplet (4 compétences attendues).");
            else
            {
                float total = gm.ScoreConfig.MaxTotal;
                if (Mathf.Abs(total - 100f) > 0.01f) errors.Add($"Le barème totalise {total} points au lieu de 100.");
            }
            if (gm.ChokeScenario == null) errors.Add("ChokeScenarioDefinition absent.");
            else if (gm.ChokeScenario.messageItems.Count == 0) errors.Add("ChokeScenarioDefinition : message au régulateur vide.");
            if (gm.PostTest == null || gm.PostTest.questions.Count != 5) errors.Add("PostTestDefinition absent ou différent de 5 questions.");
            if (gm.Kpis.Count != 6) warnings.Add($"{gm.Kpis.Count} KPI référencés (6 attendus).");
            if (gm.InputActionsAsset == null) errors.Add("SafeGesturesInputActions.inputactions non référencé.");
            if (gm.Haptics == null || !gm.Haptics.HasAllProfiles) errors.Add("Profils haptiques (Settings/HapticProfiles) incomplets.");

            string sa = Application.streamingAssetsPath;
            foreach (var file in new[] { VoiceCommandRecognizer.DictionaryFileName, "lms_config.json", "Schemas/result.schema.json", "Schemas/xapi_statement.schema.json", "Audio/audio_manifest.json" })
                if (!File.Exists(Path.Combine(sa, file))) errors.Add($"StreamingAssets/{file} manquant.");

            if (gm.Voice != null && gm.Voice.Keywords.commands.Count == 0) errors.Add("Dictionnaire vocal vide ou illisible.");
            if (gm.Voice != null && !gm.Voice.IsAvailable) warnings.Add("Reconnaissance vocale indisponible : menu de repli actif. " + gm.Voice.UnavailableReason);

            string manifestPath = Path.Combine(sa, "Audio", "audio_manifest.json");
            if (File.Exists(manifestPath))
            {
                var manifest = JsonUtility.FromJson<AudioManifest>(File.ReadAllText(manifestPath));
                int missing = 0;
                foreach (var e in manifest.entries)
                    if (!File.Exists(Path.Combine(sa, "Audio", e.id + ".wav"))) missing++;
                if (missing > 0) warnings.Add($"{missing} voix off absentes (sous-titres seuls) : exécutez Tools/GenerateVoiceOver.ps1.");
            }

            foreach (var scene in SceneNames.All)
                if (!Application.CanStreamedLevelBeLoaded(scene)) errors.Add($"Scène {scene} absente des Build Settings.");

            return errors;
        }
    }
}
