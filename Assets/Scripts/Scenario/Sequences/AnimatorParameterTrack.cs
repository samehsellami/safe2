using UnityEngine;
using UnityEngine.Timeline;

namespace SafeGestures.Scenario.Sequences
{
    /// <summary>
    /// Piste Timeline qui pilote les paramètres d'un Animator Controller (isHoldingThroat, isCoughing…)
    /// plutôt que de jouer des clips directement : la machine à états Mixamo reste la seule source d'animation.
    /// </summary>
    [TrackColor(0.25f, 0.6f, 0.95f)]
    [TrackClipType(typeof(AnimatorParameterClip))]
    [TrackBindingType(typeof(Animator))]
    public sealed class AnimatorParameterTrack : TrackAsset
    {
    }
}
