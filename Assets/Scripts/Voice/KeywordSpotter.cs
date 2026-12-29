using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine.Windows.Speech;
#endif

namespace SafeGestures.Voice
{
    public enum SpotterConfidence { Low = 0, Medium = 1, High = 2 }

    /// <summary>
    /// Détection locale de mots-clés (aucun service cloud) : s'appuie sur le moteur de reconnaissance vocale de Windows
    /// (UnityEngine.Windows.Speech.KeywordRecognizer) restreint aux phrases du dictionnaire. La langue reconnue est celle
    /// de la reconnaissance vocale Windows du poste (le pack « Français (France) » doit être installé).
    /// Indisponible hors Windows : IsAvailable = false et le menu de repli clavier/manette prend le relais.
    /// </summary>
    public sealed class KeywordSpotter : IDisposable
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private KeywordRecognizer recognizer;
#endif

        /// <summary>Phrase reconnue et confiance normalisée (0–1).</summary>
        public event Action<string, float> PhraseRecognized;

        public bool IsAvailable { get; private set; }
        public string UnavailableReason { get; private set; } = string.Empty;
        public bool IsListening { get; private set; }

        public KeywordSpotter(IEnumerable<string> phrases, SpotterConfidence minimum)
        {
            var list = phrases?.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct().ToArray() ?? Array.Empty<string>();
            if (list.Length == 0)
            {
                UnavailableReason = "Dictionnaire vide.";
                return;
            }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                if (!PhraseRecognitionSystem.isSupported)
                {
                    UnavailableReason = "Reconnaissance vocale Windows non prise en charge sur ce poste.";
                    return;
                }
                recognizer = new KeywordRecognizer(list, ToWindows(minimum));
                recognizer.OnPhraseRecognized += OnPhraseRecognized;
                IsAvailable = true;
            }
            catch (Exception ex)
            {
                UnavailableReason = "Reconnaissance vocale indisponible : " + ex.Message;
                Debug.LogWarning("[KeywordSpotter] " + UnavailableReason);
            }
#else
            UnavailableReason = "Reconnaissance vocale locale disponible uniquement sous Windows.";
#endif
        }

        public void StartListening()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (!IsAvailable || recognizer.IsRunning) return;
            try
            {
                recognizer.Start();
                IsListening = true;
            }
            catch (Exception ex)
            {
                IsAvailable = false;
                UnavailableReason = "Micro indisponible : " + ex.Message;
                Debug.LogWarning("[KeywordSpotter] " + UnavailableReason);
            }
#endif
        }

        public void StopListening()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (recognizer != null && recognizer.IsRunning) recognizer.Stop();
#endif
            IsListening = false;
        }

        public void Dispose()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (recognizer == null) return;
            StopListening();
            recognizer.OnPhraseRecognized -= OnPhraseRecognized;
            recognizer.Dispose();
            recognizer = null;
#endif
        }

        /// <summary>Confiance normalisée associée à chaque niveau.</summary>
        public static float ToScore(SpotterConfidence level)
        {
            switch (level)
            {
                case SpotterConfidence.High: return 0.9f;
                case SpotterConfidence.Medium: return 0.7f;
                default: return 0.4f;
            }
        }

        public static SpotterConfidence ParseConfidence(string value)
        {
            return Enum.TryParse(value, true, out SpotterConfidence parsed) ? parsed : SpotterConfidence.Medium;
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private void OnPhraseRecognized(PhraseRecognizedEventArgs args)
        {
            float score;
            switch (args.confidence)
            {
                case ConfidenceLevel.High: score = ToScore(SpotterConfidence.High); break;
                case ConfidenceLevel.Medium: score = ToScore(SpotterConfidence.Medium); break;
                case ConfidenceLevel.Low: score = ToScore(SpotterConfidence.Low); break;
                default: score = 0f; break;
            }
            PhraseRecognized?.Invoke(args.text, score);
        }

        private static ConfidenceLevel ToWindows(SpotterConfidence level)
        {
            switch (level)
            {
                case SpotterConfidence.High: return ConfidenceLevel.High;
                case SpotterConfidence.Medium: return ConfidenceLevel.Medium;
                default: return ConfidenceLevel.Low;
            }
        }
#endif
    }
}
