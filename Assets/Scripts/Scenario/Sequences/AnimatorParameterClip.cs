using System;
using SafeGestures.Animations;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace SafeGestures.Scenario.Sequences
{
    public enum AnimatorParameterKind { Bool, Trigger, Float, Int }

    /// <summary>Applique une valeur de paramètre une fois, au début du clip.</summary>
    [Serializable]
    public sealed class AnimatorParameterBehaviour : PlayableBehaviour
    {
        public string parameter = AnimParams.IsCoughing;
        public AnimatorParameterKind kind = AnimatorParameterKind.Trigger;
        public bool boolValue = true;
        public float floatValue;
        public int intValue;

        private bool applied;

        public override void OnBehaviourPlay(Playable playable, FrameData info) => applied = false;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (applied) return;
            var animator = playerData as Animator;
            if (animator == null || animator.runtimeAnimatorController == null) return;
            applied = true;

            var bridge = new AnimatorParameterBridge(animator);
            switch (kind)
            {
                case AnimatorParameterKind.Bool: bridge.SetBool(parameter, boolValue); break;
                case AnimatorParameterKind.Trigger: bridge.SetTrigger(parameter); break;
                case AnimatorParameterKind.Float: bridge.SetFloat(parameter, floatValue); break;
                case AnimatorParameterKind.Int: bridge.SetInteger(parameter, intValue); break;
            }
        }
    }

    public sealed class AnimatorParameterClip : PlayableAsset, ITimelineClipAsset
    {
        public AnimatorParameterBehaviour template = new AnimatorParameterBehaviour();

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) =>
            ScriptPlayable<AnimatorParameterBehaviour>.Create(graph, template);
    }
}
