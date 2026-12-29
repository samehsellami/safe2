using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using SafeGestures.Scenario;
using SafeGestures.Voice;
using UnityEngine;
using UnityEngine.Networking;

namespace SafeGestures.UI
{
    /// <summary>
    /// Implémentation de IFeedbackSink pour les scènes : HUD écran, panneau World Space au-dessus de la victime
    /// (consignes, compteurs, barre de qualité, feedback coloré) et voix off.
    /// Voix off : fichier StreamingAssets/Audio/&lt;id&gt;.wav s'il existe, sinon synthèse vocale locale de Windows
    /// (WindowsSpeech) à partir du texte affiché. Sous-titres toujours affichés.
    /// </summary>
    public sealed class FeedbackController : MonoBehaviour, IFeedbackSink
    {
        [SerializeField] private HudController hud;
        [SerializeField] private WorldSpaceCanvasController worldInstructions;
        [SerializeField] private AudioSource voiceSource;

        private readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        public bool ChoicesOpen => hud.ChoicesOpen;

        /// <summary>Vrai quand aucune voix n'est en cours ni en attente (le guide contextuel ne parle qu'à ce moment-là).</summary>
        public bool IsVoiceIdle => pending.Count == 0 && !loading && (voiceSource == null || !voiceSource.isPlaying) && !WindowsSpeech.IsSpeaking;

        public void ShowMessage(FeedbackLevel level, string text, string voiceId = null)
        {
            hud.PushMessage(level, text);
            GuideOverlay.SetFeedback(text);
            if (worldInstructions) worldInstructions.ShowFeedback(level, text);
            PlayVoice(voiceId, text);
        }

        public void ShowInstruction(string title, string body, string voiceId = null)
        {
            hud.SetInstruction(title, body);
            GuideOverlay.SetInstruction(title, body);
            // Le panneau 3D au-dessus de la victime ne répète plus la consigne : il sert aux retours de geste et compteurs.
            PlayVoice(voiceId, title + ". " + body, interrupt: true);
        }

        public void SetPhase(int phaseNumber, string label)
        {
            hud.SetPhase(phaseNumber, label);
            bool gestures = phaseNumber == 3; // Désobstruction
            hud.SetCountersVisible(gestures);
            hud.SetQualityVisible(gestures);
            if (worldInstructions) worldInstructions.SetGestureFeedbackVisible(gestures);
        }

        public void SetCounters(int blows, int maxBlows, int thrusts, int maxThrusts)
        {
            hud.SetCounters(blows, maxBlows, thrusts, maxThrusts);
            if (worldInstructions) worldInstructions.SetCounters(blows, maxBlows, thrusts, maxThrusts);
        }

        public void SetQuality(float quality01)
        {
            hud.SetQuality(quality01);
            if (worldInstructions) worldInstructions.SetQuality(quality01);
        }

        public void SetProgress(string label, float value01)
        {
            hud.SetProgress(label, value01);
            if (worldInstructions) worldInstructions.SetProgress(value01);
        }

        public void HideProgress()
        {
            hud.HideProgress();
            if (worldInstructions) worldInstructions.HideProgress();
        }

        public void ShowChoices(string prompt, IReadOnlyList<string> options, Action<int> onChosen) => hud.ShowChoices(prompt, options, onChosen);

        /// <summary>Sous-titre (Timeline, régulateur) avec voix off éventuelle.</summary>
        public void ShowSubtitle(string text, float duration, string voiceId)
        {
            hud.SetSubtitle(text, duration);
            PlayVoice(voiceId, text);
        }

        /// <summary>
        /// Met une réplique dans la file de lecture : les voix sont lues l'une après l'autre (une consigne n'est plus coupée par
        /// le sous-titre ou le feedback qui la suit). <paramref name="interrupt"/> : nouvelle consigne de phase, on vide la file.
        /// </summary>
        /// <param name="spokenText">Texte lu par la synthèse Windows si le WAV n'existe pas.</param>
        /// <summary>Réécrit les phrases lues (mode XR : « cliquez » -> « appuyez sur la gâchette »…).</summary>
        public static System.Func<string, string> SpokenTextFilter;

        public void PlayVoice(string voiceId, string spokenText, bool interrupt = false)
        {
            if (!GuidePrefs.Voice) return;
            if (SpokenTextFilter != null && !string.IsNullOrEmpty(spokenText))
            {
                // Les WAV pré-enregistrés parlent du clavier : en XR on lit le texte réécrit.
                spokenText = SpokenTextFilter(spokenText);
                voiceId = null;
            }
            if (string.IsNullOrEmpty(voiceId) && string.IsNullOrWhiteSpace(spokenText)) return;
            if (interrupt)
            {
                pending.Clear();
                StopVoice();
            }
            pending.Enqueue((voiceId, spokenText));
            while (pending.Count > MaxPending) pending.Dequeue();
        }

        private const int MaxPending = 4;
        private readonly Queue<(string id, string text)> pending = new Queue<(string id, string text)>();
        private bool loading;

        private void Start()
        {
            string dir = Path.Combine(Application.streamingAssetsPath, "Audio");
            int wavs = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.wav").Length : 0;
            if (voiceSource == null) Debug.LogError("[Feedback] Aucune AudioSource : relancez l'étape 3 de l'assistant.");
            else if (wavs > 0) Debug.Log($"[Feedback] Voix off : {wavs} fichier(s) WAV trouvé(s).");
            else if (WindowsSpeech.IsSupported) Debug.Log("[Feedback] Voix off : aucun WAV, lecture par la synthèse vocale Windows.");
            else hud.PushMessage(FeedbackLevel.Warning, "Voix off indisponibles : générez-les (SafeGestures > 5. Générer les voix off).");
        }

        private void Update()
        {
            if (pending.Count == 0 || loading || voiceSource == null) return;
            if (voiceSource.isPlaying || WindowsSpeech.IsSpeaking) return;
            var (id, text) = pending.Dequeue();
            if (!string.IsNullOrEmpty(id) && cache.TryGetValue(id, out var clip)) Play(clip);
            else if (!string.IsNullOrEmpty(id) && File.Exists(VoicePath(id))) StartCoroutine(LoadAndPlay(id, text));
            else Synthesize(text);
        }

        public static string VoicePath(string voiceId) => Path.Combine(Application.streamingAssetsPath, "Audio", voiceId + ".wav");

        private IEnumerator LoadAndPlay(string voiceId, string spokenText)
        {
            loading = true;
            using (var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(VoicePath(voiceId)).AbsoluteUri, AudioType.WAV))
            {
                yield return request.SendWebRequest();
                loading = false;
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[Feedback] Lecture impossible de {voiceId}.wav : {request.error}");
                    Synthesize(spokenText);
                    yield break;
                }
                var clip = DownloadHandlerAudioClip.GetContent(request);
                clip.name = voiceId;
                cache[voiceId] = clip;
                Play(clip);
            }
        }

        private void Synthesize(string text) => WindowsSpeech.Speak(StripMarkup(text));

        private void Play(AudioClip clip)
        {
            voiceSource.clip = clip;
            voiceSource.Play();
        }

        private void StopVoice()
        {
            WindowsSpeech.Stop();
            if (voiceSource) voiceSource.Stop();
        }

        private static string StripMarkup(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            // Les indications de commandes entre parenthèses ne sont pas lues.
            var sb = new System.Text.StringBuilder(text.Length);
            int depth = 0;
            foreach (char c in text)
            {
                if (c == '(') { depth++; continue; }
                if (c == ')') { depth = Mathf.Max(0, depth - 1); continue; }
                if (depth == 0) sb.Append(c);
            }
            return sb.ToString();
        }

        private void OnDestroy() => WindowsSpeech.Stop();
    }
}
