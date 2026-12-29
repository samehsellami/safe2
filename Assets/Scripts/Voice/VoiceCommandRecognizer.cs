using System;
using System.Collections.Generic;
using System.IO;
using SafeGestures.Input;
using UnityEngine;

namespace SafeGestures.Voice
{
    [Serializable]
    public sealed class KeywordCommand
    {
        public string id;
        public string label;
        public List<string> phrases = new List<string>();
    }

    /// <summary>Contenu de StreamingAssets/keywords.json.</summary>
    [Serializable]
    public sealed class KeywordDictionary
    {
        public int version = 1;
        public string language = "fr-FR";
        public string minimumConfidence = "Medium";
        public float pushToTalkReleaseDelay = 0.8f;
        public List<KeywordCommand> commands = new List<KeywordCommand>();
    }

    /// <summary>
    /// Commandes vocales en « appuyer pour parler » (V / LB) sur dictionnaire local de mots-clés.
    /// Repli obligatoire : si la reconnaissance est indisponible (ou désactivée), maintenir V ouvre un menu
    /// de commandes contextuelles sélectionnables au clavier (1–4) ou à la manette (VoiceCommandHUD).
    /// </summary>
    public sealed class VoiceCommandRecognizer : MonoBehaviour
    {
        public const string DictionaryFileName = "keywords.json";
        public const string ForceFallbackKey = "sg_voice_force_fallback";

        private KeywordDictionary dictionary = new KeywordDictionary();
        private readonly Dictionary<string, string> phraseToCommand = new Dictionary<string, string>();
        private readonly Dictionary<string, KeywordCommand> commandsById = new Dictionary<string, KeywordCommand>();
        private readonly List<KeywordCommand> contextCommands = new List<KeywordCommand>();
        private KeywordSpotter spotter;
        private SafeGesturesInputActions controls;
        private float minimumScore;
        private float releaseAt = -1f;

        /// <summary>Identifiant de commande, confiance (0–1), vrai si choisie dans le menu de repli.</summary>
        public event Action<string, float, bool> CommandRecognized;
        public event Action<bool> ListeningChanged;
        public event Action ContextChanged;

        public bool IsListening { get; private set; }
        public bool IsAvailable => spotter != null && spotter.IsAvailable;
        public string UnavailableReason => spotter?.UnavailableReason ?? "Non initialisé.";
        public string LastHeard { get; private set; } = string.Empty;
        public IReadOnlyList<KeywordCommand> ContextCommands => contextCommands;
        public KeywordDictionary Keywords => dictionary;

        public bool ForceFallback
        {
            get => PlayerPrefs.GetInt(ForceFallbackKey, 0) == 1;
            set { PlayerPrefs.SetInt(ForceFallbackKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public bool UsesFallback => !IsAvailable || ForceFallback;

        public void Initialize(SafeGesturesInputActions inputActions)
        {
            controls = inputActions;
            dictionary = LoadDictionary(Path.Combine(Application.streamingAssetsPath, DictionaryFileName));
            BuildMaps(dictionary, phraseToCommand, commandsById);
            minimumScore = KeywordSpotter.ToScore(KeywordSpotter.ParseConfidence(dictionary.minimumConfidence));

            spotter?.Dispose();
            spotter = new KeywordSpotter(phraseToCommand.Keys, KeywordSpotter.ParseConfidence(dictionary.minimumConfidence));
            spotter.PhraseRecognized += OnPhrase;
            if (!spotter.IsAvailable) Debug.Log("[Voice] Mode repli : " + spotter.UnavailableReason);
            SetContext(null);
        }

        public static KeywordDictionary LoadDictionary(string path)
        {
            try
            {
                if (File.Exists(path)) return JsonUtility.FromJson<KeywordDictionary>(File.ReadAllText(path)) ?? new KeywordDictionary();
                Debug.LogError($"[Voice] Dictionnaire introuvable : {path}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Voice] Dictionnaire illisible ({ex.Message}).");
            }
            return new KeywordDictionary();
        }

        /// <summary>Construit les tables phrase > commande (phrases normalisées en minuscules).</summary>
        public static void BuildMaps(KeywordDictionary source, Dictionary<string, string> phraseMap, Dictionary<string, KeywordCommand> byId)
        {
            phraseMap.Clear();
            byId.Clear();
            foreach (var command in source.commands)
            {
                if (command == null || string.IsNullOrEmpty(command.id)) continue;
                byId[command.id] = command;
                foreach (var phrase in command.phrases)
                {
                    string key = Normalize(phrase);
                    if (key.Length > 0 && !phraseMap.ContainsKey(key)) phraseMap.Add(key, command.id);
                }
            }
        }

        public static string Normalize(string phrase) => (phrase ?? string.Empty).Trim().ToLowerInvariant();

        /// <summary>Restreint les commandes acceptées à celles de la phase (null = toutes).</summary>
        public void SetContext(string[] commandIds)
        {
            contextCommands.Clear();
            if (commandIds == null || commandIds.Length == 0)
            {
                contextCommands.AddRange(commandsById.Values);
            }
            else
            {
                foreach (var id in commandIds)
                    if (commandsById.TryGetValue(id, out var c)) contextCommands.Add(c);
            }
            ContextChanged?.Invoke();
        }

        /// <summary>Validation d'une commande depuis le menu de repli.</summary>
        public void SubmitFallback(string commandId)
        {
            if (!commandsById.ContainsKey(commandId)) return;
            LastHeard = commandsById[commandId].label + " (menu)";
            CommandRecognized?.Invoke(commandId, 1f, true);
            StopListening();
        }

        /// <summary>Bouton « parler » maintenu sur une manette XR (remplace la touche V).</summary>
        public void SetExternalPushToTalk(bool held)
        {
            if (held && !externalHeld) StartListening();
            externalHeld = held;
        }

        private bool externalHeld;

        private void Update()
        {
            if (controls == null) return;
            bool xr = SafeGestures.UI.GuidePrefs.XrActive; // XR : seul le bouton X de la manette déclenche la voix
            if (!xr && controls.WasPressedThisFrame(InputActionId.VoiceActivation))
            {
                StartListening();
            }
            else if (IsListening && releaseAt < 0f && !externalHeld && (xr || !controls.IsPressed(InputActionId.VoiceActivation)))
            {
                // Le menu de repli reste ouvert jusqu'au choix ; la voix continue d'écouter un court instant après relâchement.
                if (!UsesFallback) releaseAt = Time.unscaledTime + dictionary.pushToTalkReleaseDelay;
            }

            if (releaseAt > 0f && Time.unscaledTime >= releaseAt) StopListening();
            if (IsListening && UsesFallback && controls.WasPressedThisFrame(UIActionId.Cancel)) StopListening();
        }

        private void StartListening()
        {
            releaseAt = -1f;
            if (IsListening) return;
            IsListening = true;
            if (!UsesFallback) spotter.StartListening();
            ListeningChanged?.Invoke(true);
        }

        public void StopListening()
        {
            releaseAt = -1f;
            if (!IsListening) return;
            IsListening = false;
            spotter?.StopListening();
            ListeningChanged?.Invoke(false);
        }

        private void OnPhrase(string text, float confidence)
        {
            LastHeard = text;
            if (confidence < minimumScore) return;
            if (!phraseToCommand.TryGetValue(Normalize(text), out var id)) return;
            bool inContext = false;
            foreach (var c in contextCommands) if (c.id == id) { inContext = true; break; }
            if (!inContext) return;
            CommandRecognized?.Invoke(id, confidence, false);
        }

        private void OnDestroy()
        {
            spotter?.Dispose();
            spotter = null;
        }
    }
}
