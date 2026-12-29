using SafeGestures.UI;
using UnityEngine.Timeline;

namespace SafeGestures.Scenario.Sequences
{
    /// <summary>Piste Timeline de sous-titres / voix off, liée au FeedbackController de la scène.</summary>
    [TrackColor(0.95f, 0.75f, 0.2f)]
    [TrackClipType(typeof(SubtitleClip))]
    [TrackBindingType(typeof(FeedbackController))]
    public sealed class SubtitleTrack : TrackAsset
    {
    }
}
