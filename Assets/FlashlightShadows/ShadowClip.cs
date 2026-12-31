using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace TRINL.Lighting
{
    /// From when to when the shadows on this track may be there. Each one still waits until the flashlight is off it,
    /// unless it is set to change in the light. Ease In and Ease Out let a Shadow Spawner's shadows come and go one after the other.
    public sealed class ShadowClip : PlayableAsset, ITimelineClipAsset
    {
        public ClipCaps clipCaps => ClipCaps.Blending; // also allows easing
        public override double duration => 10;
        // The track's mixer does the work; the clip only marks the time
        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => Playable.Create(graph);
    }
}
