using System;
using SafeGestures.UI;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace SafeGestures.Scenario.Sequences
{
    [Serializable]
    public sealed class SubtitleBehaviour : PlayableBehaviour
    {
        [TextArea] public string text;
        [Tooltip("Identifiant de la voix off (StreamingAssets/Audio/<id>.wav). Vide = sous-titre seul.")]
        public string voiceId;

        private bool shown;

        public override void OnBehaviourPlay(Playable playable, FrameData info) => shown = false;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (shown) return;
            var feedback = playerData as FeedbackController;
            if (feedback == null) return;
            shown = true;
            feedback.ShowSubtitle(text, (float)playable.GetDuration(), voiceId);
        }
    }

    public sealed class SubtitleClip : PlayableAsset, ITimelineClipAsset
    {
        public SubtitleBehaviour template = new SubtitleBehaviour();

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) =>
            ScriptPlayable<SubtitleBehaviour>.Create(graph, template);
    }
}
